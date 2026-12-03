using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0001: Create reservation. Now is 2026-12-05 17:30 Europe/Prague; unless a
/// test says otherwise, times are on 2026-12-05 at UTC+01:00 and the customer is
/// "Jan Novák" with no phone, email or note.
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class CreateReservationTests(ReservationAppFixture fixture)
{
    // ---- R1 ----

    [Fact]
    public async Task R1_E1()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "20:00")));

        var reservation = await AssertCreatedAsync(response);
        AssertLaneBookings(reservation, (lane1, "2026-12-05T17:00:00Z", "2026-12-05T19:00:00Z"));
    }

    [Fact]
    public async Task R1_E2()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:00", "20:00")));

        var reservation = await AssertCreatedAsync(response);
        AssertLaneBookings(reservation,
            (lane1, "2026-12-05T17:00:00Z", "2026-12-05T19:00:00Z"),
            (lane2, "2026-12-05T17:00:00Z", "2026-12-05T19:00:00Z"));
    }

    [Fact]
    public async Task R1_E3()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "17:30", "19:00"), Booking(lane2, "18:30", "21:00")));

        var reservation = await AssertCreatedAsync(response);
        AssertLaneBookings(reservation,
            (lane1, "2026-12-05T16:30:00Z", "2026-12-05T18:00:00Z"),
            (lane2, "2026-12-05T17:30:00Z", "2026-12-05T20:00:00Z"));
    }

    [Fact]
    public async Task R1_E4()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "19:00"), Booking(lane2, "18:30", "20:00")));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R1_E5()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "19:00"), Booking(lane2, "19:00", "20:00")));

        await AssertErrorsAsync(response, "laneBookings");
        using var afterwards = await PostAsync(Request(Booking(lane1, "18:00", "19:00"), Booking(lane2, "18:00", "20:00")));
        await AssertCreatedAsync(afterwards);
    }

    [Fact]
    public async Task R1_E6()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "19:00"), Booking(lane2, "20:00", "21:00")));

        await AssertErrorsAsync(response, "laneBookings");
        using var afterwards = await PostAsync(Request(Booking(lane1, "18:00", "19:00")));
        await AssertCreatedAsync(afterwards);
    }

    [Fact]
    public async Task R1_E7()
    {
        using var response = await PostAsync(Request());

        await AssertErrorsAsync(response, "laneBookings");
    }

    [Fact]
    public async Task R1_E8()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "19:00"), Booking(lane1, "19:00", "20:00")));

        await AssertErrorsAsync(response, "laneBookings[1].laneId", "laneBookings");
        using var afterwards = await PostAsync(Request(Booking(lane1, "18:00", "20:00")));
        await AssertCreatedAsync(afterwards);
    }

    // ---- R2 ----

    [Fact]
    public async Task R2_E1()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "19:30")));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R2_E2()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "19:00")));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R2_E3()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "22:00")));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R2_E4()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "18:30")));

        await AssertErrorsAsync(response, "laneBookings[0].end");
    }

    [Fact]
    public async Task R2_E5()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "22:30")));

        await AssertErrorsAsync(response, "laneBookings[0].end");
    }

    [Fact]
    public async Task R2_E6()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:15", "19:15")));

        await AssertErrorsAsync(response, "laneBookings[0].start", "laneBookings[0].end");
    }

    [Fact]
    public async Task R2_E7()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(RawBooking(lane1, "2026-12-05T17:00:00Z", "2026-12-05T19:00:00Z")));

        var reservation = await AssertCreatedAsync(response);
        AssertLaneBookings(reservation, (lane1, "2026-12-05T17:00:00Z", "2026-12-05T19:00:00Z"));
    }

    [Fact]
    public async Task R2_E8()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(RawBooking(lane1, "2026-12-05T23:00:00+05:45", "2026-12-06T01:00:00+05:45")));

        await AssertErrorsAsync(response, "laneBookings[0].start", "laneBookings[0].end");
    }

    [Fact]
    public async Task R2_E9()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(RawBooking(lane1, "2026-12-05T18:00:00", "2026-12-05T20:00:00+01:00")));

        await AssertErrorsAsync(response, "laneBookings[0].start");
    }

    [Fact]
    public async Task R2_E10()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "20:00", "18:00")));

        await AssertErrorsAsync(response, "laneBookings[0].end");
    }

    [Fact]
    public async Task R2_E11()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(RawBooking(lane1, "2027-03-28T01:30:00+01:00", "2027-03-28T03:30:00+02:00")));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R2_E12()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(RawBooking(lane1, "2027-03-28T01:30:00+01:00", "2027-03-28T02:30:00+02:00")));

        await AssertErrorsAsync(response, "laneBookings[0].end");
    }

    [Fact]
    public async Task R2_E13()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(RawBooking(lane1, "2027-10-31T02:00:00+02:00", "2027-10-31T02:00:00+01:00")));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R2_E14()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(RawBooking(lane1, "2027-10-31T01:00:00+02:00", "2027-10-31T04:00:00+01:00")));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R2_E15()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(RawBooking(lane1, "2027-10-31T00:30:00+02:00", "2027-10-31T04:00:00+01:00")));

        await AssertErrorsAsync(response, "laneBookings[0].end");
    }

    // ---- R3 ----

    /// <summary>Lane 1 already booked 18:00–20:00 on 2026-12-06 by another reservation.</summary>
    private async Task<Guid> LaneBookedOnSundayAsync()
    {
        var lane1 = await CreateLaneAsync();
        using var existing = await PostAsync(Request(Booking(lane1, "18:00", "20:00", day: 6)));
        await AssertCreatedAsync(existing);
        return lane1;
    }

    [Fact]
    public async Task R3_E1()
    {
        await LaneBookedOnSundayAsync();
        var lane2 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane2, "18:00", "20:00", day: 6)));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R3_E2()
    {
        var lane1 = await LaneBookedOnSundayAsync();

        using var response = await PostAsync(Request(Booking(lane1, "20:00", "21:00", day: 6)));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R3_E3()
    {
        var lane1 = await LaneBookedOnSundayAsync();

        using var response = await PostAsync(Request(Booking(lane1, "17:00", "18:00", day: 6)));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R3_E4()
    {
        var lane1 = await LaneBookedOnSundayAsync();

        using var response = await PostAsync(Request(Booking(lane1, "19:30", "21:00", day: 6)));

        await AssertConflictsAsync(response, (lane1, "2026-12-06T18:30:00Z", "2026-12-06T20:00:00Z"));
    }

    [Fact]
    public async Task R3_E5()
    {
        var lane1 = await LaneBookedOnSundayAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:30", "19:30", day: 6)));

        await AssertConflictsAsync(response, (lane1, "2026-12-06T17:30:00Z", "2026-12-06T18:30:00Z"));
    }

    [Fact]
    public async Task R3_E6()
    {
        var lane1 = await LaneBookedOnSundayAsync();

        using var response = await PostAsync(Request(Booking(lane1, "17:00", "21:00", day: 6)));

        await AssertConflictsAsync(response, (lane1, "2026-12-06T16:00:00Z", "2026-12-06T20:00:00Z"));
    }

    [Fact]
    public async Task R3_E7()
    {
        var lane1 = await LaneBookedOnSundayAsync();
        var lane2 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane2, "19:00", "21:00", day: 6), Booking(lane1, "19:30", "21:00", day: 6)));

        await AssertConflictsAsync(response, (lane1, "2026-12-06T18:30:00Z", "2026-12-06T20:00:00Z"));
        using var afterwards = await PostAsync(Request(Booking(lane2, "19:00", "21:00", day: 6)));
        await AssertCreatedAsync(afterwards);
    }

    [Fact]
    public async Task R3_E8()
    {
        var lane3 = await CreateLaneAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => PostAsync(Request(Booking(lane3, "18:00", "20:00")))));
        try
        {
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            foreach (var response in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
            {
                await AssertConflictsAsync(response, (lane3, "2026-12-05T17:00:00Z", "2026-12-05T19:00:00Z"));
            }
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task R3_E9()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        using (var existing = await PostAsync(Request(Booking(lane1, "18:00", "20:00", day: 6), Booking(lane2, "18:00", "20:00", day: 6))))
        {
            await AssertCreatedAsync(existing);
        }

        using var response = await PostAsync(Request(Booking(lane2, "19:00", "21:00", day: 6), Booking(lane1, "19:30", "21:00", day: 6)));

        await AssertConflictsAsync(response,
            (lane2, "2026-12-06T18:00:00Z", "2026-12-06T20:00:00Z"),
            (lane1, "2026-12-06T18:30:00Z", "2026-12-06T20:00:00Z"));
    }

    [Fact]
    public async Task R3_E10()
    {
        var lane4 = await CreateLaneAsync();
        var lane5 = await CreateLaneAsync();
        const string start = "2026-12-05T17:00:00Z";
        const string end = "2026-12-05T19:00:00Z";

        var requests = Enumerable.Range(0, 10)
            .Select(i => i % 2 == 0
                ? (Order: new[] { lane4, lane5 }, Response: PostAsync(Request(Booking(lane4, "18:00", "20:00"), Booking(lane5, "18:00", "20:00"))))
                : (Order: new[] { lane5, lane4 }, Response: PostAsync(Request(Booking(lane5, "18:00", "20:00"), Booking(lane4, "18:00", "20:00")))))
            .ToArray();
        await Task.WhenAll(requests.Select(r => r.Response));
        try
        {
            Assert.Single(requests, r => r.Response.Result.StatusCode == HttpStatusCode.Created);
            foreach (var (order, response) in requests.Where(r => r.Response.Result.StatusCode != HttpStatusCode.Created))
            {
                await AssertConflictsAsync(response.Result, (order[0], start, end), (order[1], start, end));
            }
        }
        finally
        {
            foreach (var request in requests)
            {
                request.Response.Result.Dispose();
            }
        }
    }

    // ---- R4 ----

    [Fact]
    public async Task R4_E1()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "19:00", "21:00")));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R4_E2()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "17:30", "19:00")));

        await AssertCreatedAsync(response);
    }

    [Fact]
    public async Task R4_E3()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "17:00", "19:00")));

        await AssertErrorsAsync(response, "laneBookings[0].start");
    }

    [Fact]
    public async Task R4_E4()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "19:00", "21:00"), Booking(lane2, "17:00", "20:00")));

        await AssertErrorsAsync(response, "laneBookings[1].start");
        using var afterwards = await PostAsync(Request(Booking(lane1, "19:00", "21:00")));
        await AssertCreatedAsync(afterwards);
    }

    [Fact]
    public async Task R4_E5()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(RawBooking(lane1, "2031-06-01T18:00:00+02:00", "2031-06-01T20:00:00+02:00")));

        await AssertCreatedAsync(response);
    }

    // ---- R5 ----

    [Fact]
    public async Task R5_E1()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(RequestWith(new { name = "Jan Novák", phone = "+420 777 123 456" }, null, Booking(lane1, "18:00", "20:00")));

        var reservation = await AssertCreatedAsync(response);
        AssertCustomer(reservation, "Jan Novák", "+420 777 123 456", null);
    }

    [Fact]
    public async Task R5_E2()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "20:00")));

        var reservation = await AssertCreatedAsync(response);
        AssertCustomer(reservation, "Jan Novák", null, null);
    }

    [Fact]
    public async Task R5_E3()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();

        using var name100 = await PostAsync(RequestWith(new { name = new string('a', 100) }, null, Booking(lane1, "18:00", "20:00")));
        using var name101 = await PostAsync(RequestWith(new { name = new string('a', 101) }, null, Booking(lane2, "18:00", "20:00")));

        await AssertCreatedAsync(name100);
        await AssertErrorsAsync(name101, "customer.name");
    }

    [Fact]
    public async Task R5_E4()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(RequestWith(new { name = "  Jan  " }, null, Booking(lane1, "18:00", "20:00")));

        var reservation = await AssertCreatedAsync(response);
        AssertCustomer(reservation, "Jan", null, null);
    }

    [Fact]
    public async Task R5_E5()
    {
        foreach (var customer in new object[] { new { phone = "777 123 456" }, new { name = "" }, new { name = "   " } })
        {
            var lane1 = await CreateLaneAsync();

            using var response = await PostAsync(RequestWith(customer, null, Booking(lane1, "18:00", "20:00")));

            await AssertErrorsAsync(response, "customer.name");
        }
    }

    [Fact]
    public async Task R5_E6()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();

        using var phone30 = await PostAsync(RequestWith(new { name = "Jan Novák", phone = new string('7', 30) }, null, Booking(lane1, "18:00", "20:00")));
        using var phone31 = await PostAsync(RequestWith(new { name = "Jan Novák", phone = new string('7', 31) }, null, Booking(lane2, "18:00", "20:00")));

        await AssertCreatedAsync(phone30);
        await AssertErrorsAsync(phone31, "customer.phone");
    }

    [Fact]
    public async Task R5_E7()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(RequestWith(new { name = "Jan Novák", phone = "volat večer" }, null, Booking(lane1, "18:00", "20:00")));

        await AssertErrorsAsync(response, "customer.phone");
    }

    [Fact]
    public async Task R5_E8()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(RequestWith(new { name = "Jan Novák", email = "jan@example.cz" }, null, Booking(lane1, "18:00", "20:00")));

        var reservation = await AssertCreatedAsync(response);
        AssertCustomer(reservation, "Jan Novák", null, "jan@example.cz");
    }

    [Fact]
    public async Task R5_E9()
    {
        foreach (var email in new[] { "jan.example.cz", "@example.cz" })
        {
            var lane1 = await CreateLaneAsync();

            using var response = await PostAsync(RequestWith(new { name = "Jan Novák", email }, null, Booking(lane1, "18:00", "20:00")));

            await AssertErrorsAsync(response, "customer.email");
        }
    }

    [Fact]
    public async Task R5_E12()
    {
        foreach (var value in new[] { "", "   ", null })
        {
            var lane1 = await CreateLaneAsync();

            using var response = await PostAsync(RequestWith(new { name = "Jan Novák", phone = value, email = value }, null, Booking(lane1, "18:00", "20:00")));

            var reservation = await AssertCreatedAsync(response);
            AssertCustomer(reservation, "Jan Novák", null, null);
        }
    }

    [Fact]
    public async Task R5_E13()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(RequestWith(new { name = "Jan Novák", phone = "  777 123 456  ", email = " jan@example.cz " }, null, Booking(lane1, "18:00", "20:00")));

        var reservation = await AssertCreatedAsync(response);
        AssertCustomer(reservation, "Jan Novák", "777 123 456", "jan@example.cz");
    }

    // ---- R6 ----

    [Fact]
    public async Task R6_E1()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "20:00")));

        var reservation = await AssertCreatedAsync(response);
        Assert.Equal(JsonValueKind.Null, reservation.GetProperty("note").ValueKind);
    }

    [Fact]
    public async Task R6_E2()
    {
        var lane1 = await CreateLaneAsync();
        var note = string.Concat(Enumerable.Repeat("Narozeniny", 50));

        using var response = await PostAsync(RequestWith(new { name = "Jan Novák" }, note, Booking(lane1, "18:00", "20:00")));

        var reservation = await AssertCreatedAsync(response);
        Assert.Equal(note, reservation.GetProperty("note").GetString());
    }

    [Fact]
    public async Task R6_E3()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(RequestWith(new { name = "Jan Novák" }, new string('n', 501), Booking(lane1, "18:00", "20:00")));

        await AssertErrorsAsync(response, "note");
    }

    [Fact]
    public async Task R6_E4()
    {
        foreach (var note in new[] { "", "   " })
        {
            var lane1 = await CreateLaneAsync();

            using var response = await PostAsync(RequestWith(new { name = "Jan Novák" }, note, Booking(lane1, "18:00", "20:00")));

            var reservation = await AssertCreatedAsync(response);
            Assert.Equal(JsonValueKind.Null, reservation.GetProperty("note").ValueKind);
        }
    }

    // ---- R7 ----

    [Fact]
    public async Task R7_E1()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:00", "20:00")));

        var reservation = await AssertCreatedAsync(response);
        Assert.Equal(lane1, reservation.GetProperty("laneBookings")[0].GetProperty("laneId").GetGuid());
    }

    [Fact]
    public async Task R7_E2()
    {
        var unknownLane = Guid.Parse("00000000-0000-7000-8000-000000000001");

        using var response = await PostAsync(Request(Booking(unknownLane, "18:00", "20:00")));

        await AssertErrorsAsync(response, "laneBookings[0].laneId");
    }

    // ---- R8 ----

    [Fact]
    public async Task R8_E1()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await PostAsync(RequestWith(new { name = "" }, null, Booking(lane1, "18:15", "19:15")));

        await AssertErrorsAsync(response, "customer.name", "laneBookings[0].start", "laneBookings[0].end");
    }

    [Fact]
    public async Task R8_E2()
    {
        var lane1 = await LaneBookedOnSundayAsync();

        using var response = await PostAsync(Request(Booking(lane1, "18:15", "19:15", day: 6)));

        await AssertErrorsAsync(response, "laneBookings[0].start", "laneBookings[0].end");
    }

    // ---- R10 ----

    [Fact]
    public async Task R10_E1()
    {
        using var response = await PostRawAsync("{}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task R10_E2()
    {
        foreach (var laneId in new[] { "\"abc\"", "5", "null" })
        {
            using var response = await PostRawAsync(
                $$"""{ "customer": { "name": "Jan Novák" }, "laneBookings": [{ "laneId": {{laneId}}, "start": "{{At("18:00")}}", "end": "{{At("20:00")}}" }] }""");

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"laneId {laneId}: got {(int)response.StatusCode}");
        }
    }

    [Fact]
    public async Task R10_E3()
    {
        foreach (var body in new[] { "{", "", "[]", "null" })
        {
            using var response = await PostRawAsync(body);

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Body '{body}': got {(int)response.StatusCode}");
        }
    }

    // ---- Helpers ----

    /// <summary>An ISO 8601 time on 2026-12-<paramref name="day"/> at UTC+01:00.</summary>
    private static string At(string hhmm, int day = 5) => $"2026-12-{day:00}T{hhmm}:00+01:00";

    private static object Booking(Guid laneId, string start, string end, int day = 5) =>
        new { laneId, start = At(start, day), end = At(end, day) };

    private static object RawBooking(Guid laneId, string start, string end) => new { laneId, start, end };

    private static object Request(params object[] laneBookings) =>
        new { customer = new { name = "Jan Novák" }, laneBookings };

    private static object RequestWith(object customer, string? note, params object[] laneBookings) =>
        new { customer, note, laneBookings };

    private async Task<Guid> CreateLaneAsync()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = fixture.NextLaneNumber() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var lane = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return lane.RootElement.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> PostAsync(object body) =>
        fixture.Api.PostAsJsonAsync("/reservations", body);

    private Task<HttpResponseMessage> PostRawAsync(string json) =>
        fixture.Api.PostAsync("/reservations", new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task<JsonElement> AssertCreatedAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201, got {(int)response.StatusCode}: {body}");
        var reservation = JsonDocument.Parse(body).RootElement.Clone();
        var id = reservation.GetProperty("id").GetGuid();
        Assert.Equal($"/reservations/{id}", response.Headers.Location?.OriginalString);
        return reservation;
    }

    /// <summary>400 with validation problem details whose <c>errors</c> has exactly <paramref name="keys"/>, and no <c>conflicts</c>.</summary>
    private static async Task AssertErrorsAsync(HttpResponseMessage response, params string[] keys)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected 400, got {(int)response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(body);
        Assert.False(problem.RootElement.TryGetProperty("conflicts", out _), $"A 400 has conflicts: {body}");
        var actual = problem.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(keys.Order().ToArray(), actual);
    }

    /// <summary>409 with problem details whose <c>conflicts</c> lists exactly <paramref name="expected"/>, in this order.</summary>
    private static async Task AssertConflictsAsync(HttpResponseMessage response, params (Guid LaneId, string Start, string End)[] expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Conflict, $"Expected 409, got {(int)response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(body);
        var actual = problem.RootElement.GetProperty("conflicts").EnumerateArray()
            .Select(c => (c.GetProperty("laneId").GetGuid(), c.GetProperty("start").GetString()!, c.GetProperty("end").GetString()!))
            .ToArray();
        Assert.Equal(expected, actual);
    }

    private static void AssertCustomer(JsonElement reservation, string name, string? phone, string? email)
    {
        var customer = reservation.GetProperty("customer");
        Assert.Equal(name, customer.GetProperty("name").GetString());
        Assert.Equal(phone, customer.GetProperty("phone").GetString());
        Assert.Equal(email, customer.GetProperty("email").GetString());
    }

    private static void AssertLaneBookings(JsonElement reservation, params (Guid LaneId, string Start, string End)[] expected)
    {
        var actual = reservation.GetProperty("laneBookings").EnumerateArray()
            .Select(b => (b.GetProperty("laneId").GetGuid(), b.GetProperty("start").GetString()!, b.GetProperty("end").GetString()!))
            .ToArray();
        Assert.Equal(expected, actual);
    }
}
