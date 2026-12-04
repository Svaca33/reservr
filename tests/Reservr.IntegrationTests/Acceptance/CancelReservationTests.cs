using System.Net.Http.Json;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0003: Cancel reservation. Now is 2026-12-05 17:30 Europe/Prague; unless a
/// test says otherwise, times are on 2026-12-05 at UTC+01:00 and every reservation
/// is for "Jan Novák".
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class CancelReservationTests(ReservationAppFixture fixture)
{
    // ---- R1 ----

    [Fact]
    public async Task R1_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00", day: 6));

        using var response = await CancelAsync(a);

        AssertNoContent(response);
        await AssertFreeAsync(Booking(lane1, "18:00", "20:00", day: 6));
    }

    [Fact]
    public async Task R1_E2()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:30", "20:00"));

        using var response = await CancelAsync(a);

        AssertNoContent(response);
        await AssertFreeAsync(Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:30", "20:00"));
    }

    [Fact]
    public async Task R1_E3()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        await CreateReservationAsync(Booking(lane2, "18:00", "20:00"));

        using var response = await CancelAsync(a);

        AssertNoContent(response);
        await AssertOccupiedAsync(Booking(lane2, "18:00", "20:00"));
    }

    // ---- R2 ----

    [Fact]
    public async Task R2_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var response = await CancelAsync(a);

        AssertNoContent(response);
    }

    [Fact]
    public async Task R2_E2()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "17:30", "19:00"));

        using var response = await CancelAsync(a);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        await AssertOccupiedAsync(Booking(lane1, "17:30", "19:00"));
    }

    [Fact]
    public async Task R2_E3()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"), Booking(lane2, "17:30", "19:00"));

        using var response = await CancelAsync(a);

        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        await AssertOccupiedAsync(Booking(lane1, "18:00", "20:00"));
    }

    // ---- R3 ----

    [Fact]
    public async Task R3_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        using (var first = await CancelAsync(a))
        {
            AssertNoContent(first);
        }

        await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var response = await CancelAsync(a);

        AssertNoContent(response);
        await AssertOccupiedAsync(Booking(lane1, "18:00", "20:00"));
    }

    [Fact]
    public async Task R3_E2()
    {
        var lane3 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane3, "18:00", "20:00"));

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => CancelAsync(a)));

        try
        {
            Assert.All(responses, AssertNoContent);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        await AssertFreeAsync(Booking(lane3, "18:00", "20:00"));
    }

    // ---- R4 ----

    [Fact]
    public async Task R4_E1()
    {
        using var response = await CancelAsync("00000000-0000-7000-8000-000000000001");

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task R4_E2()
    {
        using var response = await CancelAsync("abc");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- Helpers ----

    /// <summary>An ISO 8601 time on 2026-12-<paramref name="day"/> at UTC+01:00.</summary>
    private static string At(string hhmm, int day = 5) => $"2026-12-{day:00}T{hhmm}:00+01:00";

    private static object Booking(Guid laneId, string start, string end, int day = 5) =>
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
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201, got {(int)response.StatusCode}: {body}");
        using var reservation = JsonDocument.Parse(body);
        return reservation.RootElement.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> CancelAsync(Guid reservationId) => CancelAsync(reservationId.ToString());

    private Task<HttpResponseMessage> CancelAsync(string reservationId) =>
        fixture.Api.PostAsync($"/reservations/{reservationId}/cancellation", content: null);

    private static void AssertNoContent(HttpResponseMessage response) =>
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    /// <summary>A follow-up reservation of <paramref name="laneBookings"/> returns 201: the lanes are free.</summary>
    private Task AssertFreeAsync(params object[] laneBookings) =>
        AssertFollowUpAsync(HttpStatusCode.Created, laneBookings);

    /// <summary>A follow-up reservation of <paramref name="laneBookings"/> returns 409: the lanes are still occupied.</summary>
    private Task AssertOccupiedAsync(params object[] laneBookings) =>
        AssertFollowUpAsync(HttpStatusCode.Conflict, laneBookings);

    private async Task AssertFollowUpAsync(HttpStatusCode expected, object[] laneBookings)
    {
        using var response = await fixture.Api.PostAsJsonAsync("/reservations", Request(laneBookings));
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected,
            $"Afterwards expected {(int)expected}, got {(int)response.StatusCode}: {body}");
    }
}
