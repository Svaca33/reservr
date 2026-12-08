using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0007: Enter lane outage (R3, R4, R5). Now is 2026-12-05 17:30 Europe/Prague; unless a
/// test says otherwise, times are on Saturday 2026-12-12 at UTC+01:00 and every reservation
/// is for "Jan Novák".
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class EnterLaneOutageTests(ReservationAppFixture fixture)
{
    // ---- R3 ----

    [Fact]
    public async Task R3_E1()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await EnterAsync(lane1, Outage("10:00", "14:00"));

        var body = await AssertStatusAsync(response, HttpStatusCode.Created);
        using var json = JsonDocument.Parse(body);
        var id = json.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(lane1, json.RootElement.GetProperty("laneId").GetGuid());
        Assert.Equal("2026-12-12T09:00:00Z", json.RootElement.GetProperty("start").GetString());
        Assert.Equal("2026-12-12T13:00:00Z", json.RootElement.GetProperty("end").GetString());
        Assert.Equal($"/lanes/{lane1}/outages/{id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task R3_E2()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await EnterAsync(lane1, Outage("08:00", "20:00", endDay: 15));

        await AssertStatusAsync(response, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R3_E3()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await EnterAsync(lane1, Outage("10:00", "10:30"));

        await AssertStatusAsync(response, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R3_E4()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await EnterAsync(lane1, Outage("15:00", "19:00", day: 5));

        await AssertStatusAsync(response, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R3_E5()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await EnterAsync(lane1, Outage("10:15", "14:00"));

        await AssertInvalidAsync(response, "start");
    }

    [Fact]
    public async Task R3_E6()
    {
        var lane1 = await CreateLaneAsync();

        using var empty = await EnterAsync(lane1, Outage("10:00", "10:00"));
        using var reversed = await EnterAsync(lane1, Outage("14:00", "10:00"));

        await AssertInvalidAsync(empty, "end");
        await AssertInvalidAsync(reversed, "end");
    }

    [Fact]
    public async Task R3_E7()
    {
        var lane1 = await CreateLaneAsync();

        using var noOffset = await EnterAsync(lane1, new { start = "2026-12-12T10:00:00", end = At("14:00") });
        using var noEnd = await EnterAsync(lane1, new { start = At("10:00") });

        await AssertInvalidAsync(noOffset, "start");
        await AssertInvalidAsync(noEnd, "end");
    }

    [Fact]
    public async Task R3_E8()
    {
        var lane1 = await CreateLaneAsync();

        using var response = await EnterAsync(lane1, new { start = At("10:00"), end = At("14:00"), reason = "x" });

        await AssertStatusAsync(response, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R3_E9()
    {
        using var response = await EnterAsync("00000000-0000-7000-8000-000000000001", Outage("10:00", "14:00"));

        await AssertStatusAsync(response, HttpStatusCode.NotFound);
    }

    // ---- R4 ----

    [Fact]
    public async Task R4_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var response = await EnterAsync(lane1, Outage("16:00", "19:00"));

        var body = await AssertStatusAsync(response, HttpStatusCode.Conflict);
        using var json = JsonDocument.Parse(body);
        var booking = Assert.Single(json.RootElement.GetProperty("laneBookings").EnumerateArray());
        Assert.Equal(a, booking.GetProperty("reservationId").GetGuid());
        Assert.Equal("2026-12-12T17:00:00Z", booking.GetProperty("start").GetString());
        Assert.Equal("2026-12-12T19:00:00Z", booking.GetProperty("end").GetString());
        Assert.Empty(json.RootElement.GetProperty("laneOutages").EnumerateArray());

        await CreateReservationAsync(Booking(lane1, "16:00", "17:00"));
    }

    [Fact]
    public async Task R4_E2()
    {
        var lane1 = await CreateLaneAsync();
        await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var before = await EnterAsync(lane1, Outage("16:00", "18:00"));
        using var after = await EnterAsync(lane1, Outage("20:00", "22:00"));

        await AssertStatusAsync(before, HttpStatusCode.Created);
        await AssertStatusAsync(after, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R4_E3()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        await CancelAsync(a);

        using var response = await EnterAsync(lane1, Outage("18:00", "20:00"));

        await AssertStatusAsync(response, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R4_E4()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        await CreateReservationAsync(Booking(lane2, "18:00", "20:00"));

        using var response = await EnterAsync(lane1, Outage("18:00", "20:00"));

        await AssertStatusAsync(response, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R4_E5()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00", day: 14));

        using var response = await EnterAsync(lane1, Outage("08:00", "08:00", endDay: 15));

        var body = await AssertStatusAsync(response, HttpStatusCode.Conflict);
        using var json = JsonDocument.Parse(body);
        var booking = Assert.Single(json.RootElement.GetProperty("laneBookings").EnumerateArray());
        Assert.Equal(a, booking.GetProperty("reservationId").GetGuid());
    }

    // R4.E6 (with reservations) belongs to the ticket that makes lane outages block
    // reservations; this is its half that this ticket must already hold.
    [Fact]
    public async Task Concurrent_lane_outages_on_one_lane_enter_exactly_one()
    {
        var lane3 = await CreateLaneAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => EnterAsync(lane3, Outage("18:00", "20:00"))));

        try
        {
            var created = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
            var conflicts = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);
            Assert.True(created == 1 && conflicts == 9,
                $"Expected 1 created and 9 conflicts, got {created} and {conflicts}.");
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
    public async Task R4_E7()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "17:30", "19:00", day: 5));

        using var response = await EnterAsync(lane1, Outage("16:00", "18:00", day: 5));

        var body = await AssertStatusAsync(response, HttpStatusCode.Conflict);
        using var json = JsonDocument.Parse(body);
        var booking = Assert.Single(json.RootElement.GetProperty("laneBookings").EnumerateArray());
        Assert.Equal(a, booking.GetProperty("reservationId").GetGuid());
    }

    // ---- R5 ----

    [Fact]
    public async Task R5_E1()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "10:00", "14:00");

        using var response = await EnterAsync(lane1, Outage("13:00", "16:00"));

        var body = await AssertStatusAsync(response, HttpStatusCode.Conflict);
        using var json = JsonDocument.Parse(body);
        var outage = Assert.Single(json.RootElement.GetProperty("laneOutages").EnumerateArray());
        Assert.Equal(x, outage.GetProperty("id").GetGuid());
        Assert.Equal("2026-12-12T09:00:00Z", outage.GetProperty("start").GetString());
        Assert.Equal("2026-12-12T13:00:00Z", outage.GetProperty("end").GetString());
        Assert.Empty(json.RootElement.GetProperty("laneBookings").EnumerateArray());
    }

    [Fact]
    public async Task R5_E2()
    {
        var lane1 = await CreateLaneAsync();
        await EnterOutageAsync(lane1, "10:00", "14:00");

        using var response = await EnterAsync(lane1, Outage("14:00", "16:00"));

        await AssertStatusAsync(response, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R5_E3()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        await EnterOutageAsync(lane1, "10:00", "14:00");

        using var response = await EnterAsync(lane2, Outage("10:00", "14:00"));

        await AssertStatusAsync(response, HttpStatusCode.Created);
    }

    // ---- Helpers ----

    /// <summary>An ISO 8601 time on 2026-12-<paramref name="day"/> at UTC+01:00.</summary>
    private static string At(string hhmm, int day = 12) => $"2026-12-{day:00}T{hhmm}:00+01:00";

    private static object Outage(string start, string end, int day = 12, int? endDay = null) =>
        new { start = At(start, day), end = At(end, endDay ?? day) };

    private static object Booking(Guid laneId, string start, string end, int day = 12) =>
        new { laneId, start = At(start, day), end = At(end, day) };

    private static object Request(params object[] laneBookings) =>
        new { customer = new { name = "Jan Novák" }, laneBookings };

    private async Task<Guid> CreateLaneAsync()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = fixture.NextLaneNumber() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var lane = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return lane.RootElement.GetProperty("id").GetGuid();
    }

    private async Task<Guid> CreateReservationAsync(params object[] laneBookings)
    {
        using var response = await fixture.Api.PostAsJsonAsync("/reservations", Request(laneBookings));
        var body = await AssertStatusAsync(response, HttpStatusCode.Created);
        using var reservation = JsonDocument.Parse(body);
        return reservation.RootElement.GetProperty("id").GetGuid();
    }

    private async Task CancelAsync(Guid reservationId)
    {
        using var response = await fixture.Api.PostAsync($"/reservations/{reservationId}/cancellation", content: null);
        await AssertStatusAsync(response, HttpStatusCode.NoContent);
    }

    private async Task<Guid> EnterOutageAsync(Guid laneId, string start, string end)
    {
        using var response = await EnterAsync(laneId, Outage(start, end));
        var body = await AssertStatusAsync(response, HttpStatusCode.Created);
        using var outage = JsonDocument.Parse(body);
        return outage.RootElement.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> EnterAsync(Guid laneId, object body) => EnterAsync(laneId.ToString(), body);

    private Task<HttpResponseMessage> EnterAsync(string laneId, object body) =>
        fixture.Api.PostAsync(
            $"/lanes/{laneId}/outages",
            new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));

    private static async Task<string> AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {body}");
        return body;
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string expectedKey)
    {
        var body = await AssertStatusAsync(response, HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(body);
        var keys = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Equal([expectedKey], keys);
    }
}
