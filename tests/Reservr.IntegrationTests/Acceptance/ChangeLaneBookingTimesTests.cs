using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0008: Change lane booking times. Now is 2026-12-05 17:30 Europe/Prague (UTC+01:00) unless a
/// test says otherwise; times are Europe/Prague local times on 2026-12-06. Reservation A is for
/// "Jan Novák" and has lane 1 18:00-20:00 unless a test says otherwise. "Lane 1" is a new lane per test.
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class ChangeLaneBookingTimesTests(ReservationAppFixture fixture)
{
    private static readonly TimeSpan StreamTimeout = TimeSpan.FromSeconds(5);

    private sealed record Lane(Guid Id, int Number);

    private sealed record Range(Lane Lane, string Start, string End);

    // ---- R1 ----

    [Fact]
    public async Task R1_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane1, end: Local("21:00")));

        await AssertChangedAsync(response, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T20:00:00Z"));
        await AssertBookingAsync(lane1, "20:00", "21:00", HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task R1_E2()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane1, Local("20:00"), Local("22:00")), Item(lane2, Local("20:00"), Local("22:00")));

        await AssertChangedAsync(
            response,
            new Range(lane1, "2026-12-06T19:00:00Z", "2026-12-06T21:00:00Z"),
            new Range(lane2, "2026-12-06T19:00:00Z", "2026-12-06T21:00:00Z"));
        await AssertBookingAsync(lane1, "18:00", "20:00", HttpStatusCode.Created);
    }

    [Fact]
    public async Task R1_E3()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane1, start: Local("19:00")));

        await AssertChangedAsync(
            response,
            new Range(lane2, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"),
            new Range(lane1, "2026-12-06T18:00:00Z", "2026-12-06T19:00:00Z"));
    }

    [Fact]
    public async Task R1_E4()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:00", "20:00"));
        await CreateReservationAsync(Booking(lane2, "21:00", "23:00"));

        using var response = await ChangeAsync(a, Item(lane1, Local("20:00"), Local("22:00")), Item(lane2, Local("20:00"), Local("22:00")));

        await AssertObstaclesAsync(response, [new Range(lane2, "2026-12-06T19:00:00Z", "2026-12-06T21:00:00Z")], []);
        await AssertDetailAsync(
            a, isCancelled: false,
            new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"),
            new Range(lane2, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    [Fact]
    public async Task R1_E5()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        var unchanged = new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z");

        using (var empty = await ChangeRawAsync(a.ToString(), "{}"))
        {
            await AssertChangedAsync(empty, unchanged);
        }

        using (var noItems = await ChangeRawAsync(a.ToString(), """{ "laneBookings": [] }"""))
        {
            await AssertChangedAsync(noItems, unchanged);
        }

        await AssertDetailAsync(a, isCancelled: false, unchanged);
    }

    // ---- R2 ----

    [Fact]
    public async Task R2_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        var lane2 = await CreateLaneAsync();
        var b = await CreateReservationAsync(Booking(lane2, "18:00", "20:00"));

        using (var max = await ChangeAsync(a, Item(lane1, end: Local("22:00"))))
        {
            await AssertChangedAsync(max, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T21:00:00Z"));
        }

        using var tooLong = await ChangeAsync(b, Item(lane2, end: Local("22:30")));

        await AssertInvalidAsync(tooLong, "laneBookings[0].end");
        await AssertDetailAsync(b, isCancelled: false, new Range(lane2, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    [Fact]
    public async Task R2_E2()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane1, start: Local("18:15")));

        await AssertInvalidAsync(response, "laneBookings[0].start");
        await AssertDetailAsync(a, isCancelled: false, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    [Fact]
    public async Task R2_E3()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using (var onlyStart = await ChangeAsync(a, Item(lane1, start: Local("20:30"))))
        {
            await AssertInvalidAsync(onlyStart, "laneBookings[0].start");
        }

        using (var both = await ChangeAsync(a, Item(lane1, Local("20:30"), Local("20:00"))))
        {
            await AssertInvalidAsync(both, "laneBookings[0].end");
        }

        await AssertDetailAsync(a, isCancelled: false, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    [Fact]
    public async Task R2_E4()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using (var noOffset = await ChangeAsync(a, Item(lane1, start: "2026-12-06T18:30:00")))
        {
            await AssertInvalidAsync(noOffset, "laneBookings[0].start");
        }

        using (var nullStart = await ChangeRawAsync(a.ToString(), $$"""{ "laneBookings": [{ "laneId": "{{lane1.Id}}", "start": null }] }"""))
        {
            await AssertInvalidAsync(nullStart, "laneBookings[0].start");
        }

        await AssertDetailAsync(a, isCancelled: false, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    // ---- R3 ----

    [Fact]
    public async Task R3_E1()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane1, Local("19:00"), Local("21:00")));

        await AssertChangedAsync(
            response,
            new Range(lane2, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"),
            new Range(lane1, "2026-12-06T18:00:00Z", "2026-12-06T20:00:00Z"));
    }

    [Fact]
    public async Task R3_E2()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane1, Local("20:00"), Local("22:00")));

        await AssertInvalidAsync(response, "laneBookings");
        await AssertDetailAsync(
            a, isCancelled: false,
            new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"),
            new Range(lane2, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    [Fact]
    public async Task R3_reports_shared_time_together_with_other_errors()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:00", "20:00"));

        using var response = await ChangeRawAsync(
            a.ToString(),
            JsonSerializer.Serialize(new { laneBookings = new[] { Item(lane1, Local("20:00"), Local("22:00")) }, note = "x" }));

        await AssertInvalidAsync(response, "note", "laneBookings");
    }

    // ---- R4 ----

    [Fact]
    public async Task R4_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane1, Local("19:00"), Local("21:00")));

        await AssertChangedAsync(response, new Range(lane1, "2026-12-06T18:00:00Z", "2026-12-06T20:00:00Z"));
        await AssertBookingAsync(lane1, "18:00", "19:00", HttpStatusCode.Created);
    }

    [Fact]
    public async Task R4_E2()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        await CreateReservationAsync(Booking(lane1, "21:00", "23:00"));

        using var response = await ChangeAsync(a, Item(lane1, end: Local("21:00")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task R4_E3()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        await CreateReservationAsync(Booking(lane1, "20:00", "22:00"));

        using var response = await ChangeAsync(a, Item(lane1, end: Local("21:00")));

        await AssertObstaclesAsync(response, [new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T20:00:00Z")], []);
        await AssertDetailAsync(a, isCancelled: false, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    [Fact]
    public async Task R4_E4()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        var x = await EnterOutageAsync(lane1, "20:00", "22:00");

        using var response = await ChangeAsync(a, Item(lane1, end: Local("21:00")));

        await AssertObstaclesAsync(response, [], [(x, lane1, "2026-12-06T19:00:00Z", "2026-12-06T21:00:00Z")]);
        await AssertDetailAsync(a, isCancelled: false, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    [Fact]
    public async Task R4_E5()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        var c = await CreateReservationAsync(Booking(lane1, "20:00", "22:00"));
        await CancelAsync(c);

        using var response = await ChangeAsync(a, Item(lane1, end: Local("21:00")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task R4_E6()
    {
        var lane3 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane3, "10:00", "12:00"));

        var change = ChangeAsync(a, Item(lane3, Local("18:00"), Local("20:00")));
        var bookings = Enumerable.Range(0, 9).Select(_ => PostReservationAsync(Booking(lane3, "18:00", "20:00"))).ToArray();
        await Task.WhenAll(bookings.Append(change));

        using var changeResponse = await change;
        var bookingStatuses = new List<HttpStatusCode>();
        foreach (var booking in bookings)
        {
            using var response = await booking;
            bookingStatuses.Add(response.StatusCode);
        }

        if (changeResponse.StatusCode == HttpStatusCode.OK)
        {
            Assert.All(bookingStatuses, s => Assert.Equal(HttpStatusCode.Conflict, s));
        }
        else
        {
            Assert.Equal(HttpStatusCode.Conflict, changeResponse.StatusCode);
            Assert.Equal(1, bookingStatuses.Count(s => s == HttpStatusCode.Created));
            Assert.Equal(8, bookingStatuses.Count(s => s == HttpStatusCode.Conflict));
        }

        using var schedule = await GetScheduleAsync("2026-12-06");
        var onLane3 = schedule.RootElement.GetProperty("reservations").EnumerateArray()
            .Count(r => r.GetProperty("laneBookings").EnumerateArray().Any(b =>
                b.GetProperty("laneId").GetGuid() == lane3.Id && b.GetProperty("start").GetString() == "2026-12-06T17:00:00Z"));
        Assert.Equal(1, onLane3);
    }

    // ---- R5 ----

    [Fact]
    public async Task R5_E1()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00", "2026-12-05"));
        var b = await CreateReservationAsync(Booking(lane2, "18:00", "20:00", "2026-12-05"));

        using (var onlyEnd = await ChangeAsync(a, fixture.LaterApi, Item(lane1, end: Local("21:00", "2026-12-05"))))
        {
            await AssertChangedAsync(onlyEnd, new Range(lane1, "2026-12-05T17:00:00Z", "2026-12-05T20:00:00Z"));
        }

        using var sameStart = await ChangeAsync(
            b, fixture.LaterApi, Item(lane2, Local("18:00", "2026-12-05"), Local("21:00", "2026-12-05")));
        await AssertChangedAsync(sameStart, new Range(lane2, "2026-12-05T17:00:00Z", "2026-12-05T20:00:00Z"));
    }

    [Fact]
    public async Task R5_E2()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00", "2026-12-05"));
        var b = await CreateReservationAsync(Booking(lane2, "18:00", "20:00", "2026-12-05"));

        using (var later = await ChangeAsync(a, fixture.LaterApi, Item(lane1, Local("19:30", "2026-12-05"), Local("21:30", "2026-12-05"))))
        {
            await AssertChangedAsync(later, new Range(lane1, "2026-12-05T18:30:00Z", "2026-12-05T20:30:00Z"));
        }

        using var past = await ChangeAsync(b, fixture.LaterApi, Item(lane2, Local("19:00", "2026-12-05"), Local("21:00", "2026-12-05")));
        await AssertInvalidAsync(past, "laneBookings[0].start");
        await AssertDetailAsync(b, isCancelled: false, new Range(lane2, "2026-12-05T17:00:00Z", "2026-12-05T19:00:00Z"));
    }

    [Fact]
    public async Task R5_E3()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00", "2026-12-05"));

        using var response = await ChangeAsync(a, fixture.LaterApi, Item(lane1, end: Local("19:00", "2026-12-05")));

        await AssertChangedAsync(response, new Range(lane1, "2026-12-05T17:00:00Z", "2026-12-05T18:00:00Z"));
    }

    [Fact]
    public async Task R5_E4()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00", "2026-12-05"));
        var b = await CreateReservationAsync(Booking(lane2, "18:00", "20:00", "2026-12-05"));

        using (var atNow = await ChangeAsync(a, Item(lane1, start: Local("17:30", "2026-12-05"))))
        {
            await AssertChangedAsync(atNow, new Range(lane1, "2026-12-05T16:30:00Z", "2026-12-05T19:00:00Z"));
        }

        using var beforeNow = await ChangeAsync(b, Item(lane2, start: Local("17:00", "2026-12-05")));
        await AssertInvalidAsync(beforeNow, "laneBookings[0].start");
        await AssertDetailAsync(b, isCancelled: false, new Range(lane2, "2026-12-05T17:00:00Z", "2026-12-05T19:00:00Z"));
    }

    // ---- R6 ----

    [Fact]
    public async Task R6_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        await CancelAsync(a);

        using var response = await ChangeAsync(a, Item(lane1, end: Local("21:00")));

        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Conflict, $"Expected 409, got {(int)response.StatusCode}: {body}");
        using var problem = JsonDocument.Parse(body);
        Assert.False(problem.RootElement.TryGetProperty("conflicts", out _));
        Assert.False(problem.RootElement.TryGetProperty("outages", out _));
        await AssertDetailAsync(a, isCancelled: true, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    // ---- R7 ----

    [Fact]
    public async Task R7_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane1, end: Local("21:00")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertDetailAsync(a, isCancelled: false, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T20:00:00Z"));
        using var schedule = await GetScheduleAsync("2026-12-06");
        Assert.Equal(("2026-12-06T17:00:00Z", "2026-12-06T20:00:00Z"), ScheduleTimes(schedule, a, lane1));
    }

    [Fact]
    public async Task R7_E2()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        using var stream = await OpenStreamAsync("2026-12-06");
        using var first = await stream.NextSnapshotAsync(StreamTimeout);
        Assert.Contains(a, ReservationIds(first));

        using var response = await ChangeAsync(a, Item(lane1, end: Local("21:00")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var snapshot = await stream.NextSnapshotMatchingAsync(
            s => ScheduleTimes(s, a, lane1) == ("2026-12-06T17:00:00Z", "2026-12-06T20:00:00Z"), StreamTimeout);
        Assert.Contains(a, ReservationIds(snapshot));
    }

    [Fact]
    public async Task R7_E3()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        using var stream = await OpenStreamAsync("2026-12-06");
        using var first = await stream.NextSnapshotAsync(StreamTimeout);
        Assert.Contains(a, ReservationIds(first));

        using var response = await ChangeAsync(a, Item(lane1, Local("18:00", "2026-12-07"), Local("20:00", "2026-12-07")));

        await AssertChangedAsync(response, new Range(lane1, "2026-12-07T17:00:00Z", "2026-12-07T19:00:00Z"));
        using var before = await GetScheduleAsync("2026-12-06");
        Assert.DoesNotContain(a, ReservationIds(before));
        using var after = await GetScheduleAsync("2026-12-07");
        Assert.Contains(a, ReservationIds(after));
        using var snapshot = await stream.NextSnapshotMatchingAsync(s => !ReservationIds(s).Contains(a), StreamTimeout);
        Assert.DoesNotContain(a, ReservationIds(snapshot));
    }

    // ---- R8 ----

    [Fact]
    public async Task R8_E1()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane1, start: Local("18:15")), Item(lane2, end: Local("22:30")));

        await AssertInvalidAsync(response, "laneBookings[0].start", "laneBookings[1].end");
        await AssertDetailAsync(
            a, isCancelled: false,
            new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"),
            new Range(lane2, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    [Fact]
    public async Task R8_E2()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        await CreateReservationAsync(Booking(lane1, "20:00", "22:00"));

        using var response = await ChangeAsync(a, Item(lane1, end: Local("21:15")));

        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected 400, got {(int)response.StatusCode}: {body}");
        using var problem = JsonDocument.Parse(body);
        Assert.Equal(["laneBookings[0].end"], problem.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToArray());
        Assert.False(problem.RootElement.TryGetProperty("conflicts", out _));
    }

    // ---- R9 ----

    [Fact]
    public async Task R9_E1()
    {
        var lane1 = await CreateLaneAsync();
        var body = JsonSerializer.Serialize(new { laneBookings = new[] { Item(lane1, end: Local("21:00")) } });

        using var unknown = await ChangeRawAsync("00000000-0000-7000-8000-000000000001", body);
        using var notAGuid = await ChangeRawAsync("abc", body);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, notAGuid.StatusCode);
    }

    // ---- R10 ----

    [Fact]
    public async Task R10_E1()
    {
        var (lane1, lane2) = (await CreateLaneAsync(), await CreateLaneAsync());
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane2, end: Local("21:00")));

        await AssertInvalidAsync(response, "laneBookings[0].laneId");
        await AssertDetailAsync(a, isCancelled: false, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
        await AssertBookingAsync(lane2, "18:00", "21:00", HttpStatusCode.Created);
    }

    [Fact]
    public async Task R10_E2()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var response = await ChangeAsync(a, Item(lane1, end: Local("21:00")), Item(lane1, end: Local("22:00")));

        await AssertInvalidAsync(response, "laneBookings[1].laneId");
        await AssertDetailAsync(a, isCancelled: false, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    [Fact]
    public async Task R10_E3()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using (var topLevel = await ChangeRawAsync(
                   a.ToString(), $$"""{ "laneBookings": [{ "laneId": "{{lane1.Id}}", "end": "2026-12-06T21:00:00+01:00" }], "note": "x" }"""))
        {
            await AssertInvalidAsync(topLevel, "note");
        }

        using (var inItem = await ChangeRawAsync(
                   a.ToString(), $$"""{ "laneBookings": [{ "laneId": "{{lane1.Id}}", "lane": 5, "end": "2026-12-06T21:00:00+01:00" }] }"""))
        {
            await AssertInvalidAsync(inItem, "laneBookings[0].lane");
        }

        await AssertDetailAsync(a, isCancelled: false, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    // ---- R11 ----

    [Fact]
    public async Task R11_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        var end = "\"end\": \"2026-12-06T21:00:00+01:00\"";

        string[] bodies =
        [
            "[]",
            "{",
            "",
            $$"""{ "laneBookings": [{ "laneId": "abc", {{end}} }] }""",
            $$"""{ "laneBookings": [{ {{end}} }] }""",
        ];
        foreach (var body in bodies)
        {
            using var response = await ChangeRawAsync(a.ToString(), body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        await AssertDetailAsync(a, isCancelled: false, new Range(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"));
    }

    // ---- Helpers ----

    private async Task<Lane> CreateLaneAsync()
    {
        var number = fixture.NextLaneNumber();
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var lane = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return new Lane(lane.RootElement.GetProperty("id").GetGuid(), number);
    }

    private static string Local(string time, string date = "2026-12-06") => $"{date}T{time}:00+01:00";

    private static object Booking(Lane lane, string start, string end, string date = "2026-12-06") =>
        new { laneId = lane.Id, start = Local(start, date), end = Local(end, date) };

    private static object Item(Lane lane, string? start = null, string? end = null) =>
        (start, end) switch
        {
            (null, null) => new { laneId = lane.Id },
            (not null, null) => new { laneId = lane.Id, start },
            (null, not null) => new { laneId = lane.Id, end },
            _ => new { laneId = lane.Id, start, end },
        };

    private Task<HttpResponseMessage> PostReservationAsync(params object[] bookings) =>
        fixture.Api.PostAsJsonAsync("/reservations", new
        {
            customer = new { name = "Jan Novák" },
            laneBookings = bookings,
        });

    private async Task<Guid> CreateReservationAsync(params object[] bookings)
    {
        using var response = await PostReservationAsync(bookings);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201, got {(int)response.StatusCode}: {body}");
        using var reservation = JsonDocument.Parse(body);
        return reservation.RootElement.GetProperty("id").GetGuid();
    }

    private async Task CancelAsync(Guid reservationId)
    {
        using var response = await fixture.Api.PostAsync($"/reservations/{reservationId}/cancellation", content: null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<Guid> EnterOutageAsync(Lane lane, string start, string end)
    {
        using var response = await fixture.Api.PostAsJsonAsync(
            $"/lanes/{lane.Id}/outages", new { start = Local(start), end = Local(end) });
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201, got {(int)response.StatusCode}: {body}");
        using var outage = JsonDocument.Parse(body);
        return outage.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>"Afterwards": whether a follow-up booking of the lane and time is free (201) or taken (409).</summary>
    private async Task AssertBookingAsync(Lane lane, string start, string end, HttpStatusCode expected)
    {
        using var response = await PostReservationAsync(Booking(lane, start, end));
        Assert.Equal(expected, response.StatusCode);
    }

    private Task<HttpResponseMessage> ChangeAsync(Guid id, params object[] items) => ChangeAsync(id, fixture.Api, items);

    private Task<HttpResponseMessage> ChangeAsync(Guid id, HttpClient api, params object[] items) =>
        ChangeRawAsync(api, id.ToString(), JsonSerializer.Serialize(new { laneBookings = items }));

    private Task<HttpResponseMessage> ChangeRawAsync(string id, string body) => ChangeRawAsync(fixture.Api, id, body);

    private static Task<HttpResponseMessage> ChangeRawAsync(HttpClient api, string id, string body) =>
        api.PatchAsync($"/reservations/{id}/lane-bookings", new StringContent(body, Encoding.UTF8, "application/json"));

    /// <summary>Expects 200 and the lane bookings of the response, ordered by start, then lane number.</summary>
    private static async Task AssertChangedAsync(HttpResponseMessage response, params Range[] expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        AssertLaneBookings(json.RootElement.GetProperty("laneBookings"), expected);
    }

    private static void AssertLaneBookings(JsonElement laneBookings, Range[] expected) =>
        Assert.Equal(
            expected.Select(r => (r.Lane.Id, r.Lane.Number, r.Start, r.End)).ToArray(),
            laneBookings.EnumerateArray()
                .Select(b => (
                    b.GetProperty("laneId").GetGuid(),
                    b.GetProperty("laneNumber").GetInt32(),
                    b.GetProperty("start").GetString()!,
                    b.GetProperty("end").GetString()!))
                .ToArray());

    private async Task AssertDetailAsync(Guid id, bool isCancelled, params Range[] expected)
    {
        using var response = await fixture.Api.GetAsync($"/reservations/{id}");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        Assert.Equal(isCancelled, json.RootElement.GetProperty("isCancelled").GetBoolean());
        AssertLaneBookings(json.RootElement.GetProperty("laneBookings"), expected);
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response, params string[] keys)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected 400, got {(int)response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        Assert.Equal(keys.Order().ToArray(), json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order().ToArray());
        Assert.False(json.RootElement.TryGetProperty("conflicts", out _));
    }

    private static async Task AssertObstaclesAsync(
        HttpResponseMessage response, Range[] conflicts, (Guid Id, Lane Lane, string Start, string End)[] outages)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Conflict, $"Expected 409, got {(int)response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        Assert.Equal(
            conflicts.Select(c => (c.Lane.Id, c.Start, c.End)).ToArray(),
            json.RootElement.GetProperty("conflicts").EnumerateArray()
                .Select(c => (c.GetProperty("laneId").GetGuid(), c.GetProperty("start").GetString()!, c.GetProperty("end").GetString()!))
                .ToArray());
        Assert.Equal(
            outages.Select(o => (o.Id, o.Lane.Id, o.Start, o.End)).ToArray(),
            json.RootElement.GetProperty("outages").EnumerateArray()
                .Select(o => (o.GetProperty("id").GetGuid(), o.GetProperty("laneId").GetGuid(), o.GetProperty("start").GetString()!, o.GetProperty("end").GetString()!))
                .ToArray());
    }

    private async Task<JsonDocument> GetScheduleAsync(string date)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/day-schedules/{date}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await fixture.Api.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body);
    }

    private static Guid[] ReservationIds(JsonDocument schedule) =>
        schedule.RootElement.GetProperty("reservations").EnumerateArray().Select(r => r.GetProperty("id").GetGuid()).ToArray();

    /// <summary>The start and end of the lane booking of a reservation on a lane in a day schedule, or null when it is not listed.</summary>
    private static (string, string)? ScheduleTimes(JsonDocument schedule, Guid id, Lane lane)
    {
        foreach (var reservation in schedule.RootElement.GetProperty("reservations").EnumerateArray())
        {
            if (reservation.GetProperty("id").GetGuid() != id)
            {
                continue;
            }

            foreach (var booking in reservation.GetProperty("laneBookings").EnumerateArray())
            {
                if (booking.GetProperty("laneId").GetGuid() == lane.Id)
                {
                    return (booking.GetProperty("start").GetString()!, booking.GetProperty("end").GetString()!);
                }
            }
        }

        return null;
    }

    private async Task<SseStream> OpenStreamAsync(string date)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var request = new HttpRequestMessage(HttpMethod.Get, $"/day-schedules/{date}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        var response = await fixture.Api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cts.Token));
        return new SseStream(request, response, reader);
    }

    /// <summary>The server-sent events of an open stream, read one <c>snapshot</c> at a time.</summary>
    private sealed class SseStream(HttpRequestMessage request, HttpResponseMessage response, StreamReader reader) : IDisposable
    {
        public async Task<JsonDocument> NextSnapshotAsync(TimeSpan timeout)
        {
            using var cts = new CancellationTokenSource(timeout);
            string? eventName = null;
            var data = new List<string>();
            while (true)
            {
                var line = await reader.ReadLineAsync(cts.Token)
                    ?? throw new InvalidOperationException("The stream ended.");
                if (line.Length == 0)
                {
                    if (eventName == "snapshot")
                    {
                        return JsonDocument.Parse(string.Join('\n', data));
                    }

                    eventName = null;
                    data.Clear();
                }
                else if (line.StartsWith("event:", StringComparison.Ordinal))
                {
                    eventName = line["event:".Length..].Trim();
                }
                else if (line.StartsWith("data:", StringComparison.Ordinal))
                {
                    data.Add(line["data:".Length..].TrimStart());
                }
            }
        }

        public async Task<JsonDocument> NextSnapshotMatchingAsync(Func<JsonDocument, bool> predicate, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (true)
            {
                var snapshot = await NextSnapshotAsync(TimeSpan.FromTicks(Math.Max(0, (deadline - DateTime.UtcNow).Ticks)));
                if (predicate(snapshot))
                {
                    return snapshot;
                }

                snapshot.Dispose();
            }
        }

        public void Dispose()
        {
            reader.Dispose();
            response.Dispose();
            request.Dispose();
        }
    }
}
