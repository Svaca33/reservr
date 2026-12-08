using System.Net.Http.Json;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0006: Reservation detail. Now is 2026-12-05 17:30 Europe/Prague; times are on
/// 2026-12-12 at UTC+01:00.
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class ReservationDetailTests(ReservationAppFixture fixture)
{
    // ---- R1 ----

    [Fact]
    public async Task R1_E1()
    {
        var lane3 = await CreateLaneAsync();
        var lane4 = await CreateLaneAsync();
        var a = await CreateReservationAsync(
            new { name = "Jana Nováková", phone = "+420 777 123 456", email = "jana@example.cz" },
            "Narozeniny, 8 osob",
            Booking(lane3.Id, "18:00", "20:00"), Booking(lane4.Id, "18:00", "20:00"));

        using var detail = await GetDetailAsync(a);

        var root = detail.RootElement;
        Assert.Equal(a, root.GetProperty("id").GetGuid());
        var customer = root.GetProperty("customer");
        Assert.Equal("Jana Nováková", customer.GetProperty("name").GetString());
        Assert.Equal("+420 777 123 456", customer.GetProperty("phone").GetString());
        Assert.Equal("jana@example.cz", customer.GetProperty("email").GetString());
        Assert.Equal("Narozeniny, 8 osob", root.GetProperty("note").GetString());
        Assert.False(root.GetProperty("isCancelled").GetBoolean());
        var bookings = root.GetProperty("laneBookings").EnumerateArray().ToArray();
        Assert.Equal(2, bookings.Length);
        Assert.All(bookings, b =>
        {
            Assert.Equal("2026-12-12T17:00:00Z", b.GetProperty("start").GetString());
            Assert.Equal("2026-12-12T19:00:00Z", b.GetProperty("end").GetString());
        });
        Assert.Equal(
            new[] { lane3, lane4 }.OrderBy(l => l.Number).ToArray(),
            bookings.Select(b => (b.GetProperty("laneId").GetGuid(), b.GetProperty("laneNumber").GetInt32()))
                .OrderBy(l => l.Item2).ToArray());
    }

    [Fact]
    public async Task R1_E2()
    {
        var lane1 = await CreateLaneAsync();
        var b = await CreateReservationAsync(
            new { name = "Petr Svoboda" }, null, Booking(lane1.Id, "10:00", "11:00"));

        using var detail = await GetDetailAsync(b);

        var root = detail.RootElement;
        var customer = root.GetProperty("customer");
        Assert.Equal("Petr Svoboda", customer.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, customer.GetProperty("phone").ValueKind);
        Assert.Equal(JsonValueKind.Null, customer.GetProperty("email").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("note").ValueKind);
        var booking = Assert.Single(root.GetProperty("laneBookings").EnumerateArray());
        Assert.Equal(lane1.Id, booking.GetProperty("laneId").GetGuid());
        Assert.Equal(lane1.Number, booking.GetProperty("laneNumber").GetInt32());
        Assert.Equal("2026-12-12T09:00:00Z", booking.GetProperty("start").GetString());
        Assert.Equal("2026-12-12T10:00:00Z", booking.GetProperty("end").GetString());
    }

    // ---- R2 ----

    [Fact]
    public async Task R2_E1()
    {
        // Created in this order, so lane 1 < lane 2 < lane 3 by lane number.
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        var lane3 = await CreateLaneAsync();
        var a = await CreateReservationAsync(
            Booking(lane1.Id, "18:30", "20:00"), Booking(lane3.Id, "18:00", "20:00"), Booking(lane2.Id, "18:00", "20:00"));

        using var detail = await GetDetailAsync(a);

        Assert.Equal(
            [lane2.Id, lane3.Id, lane1.Id],
            detail.RootElement.GetProperty("laneBookings").EnumerateArray().Select(b => b.GetProperty("laneId").GetGuid()));
    }

    // ---- R3 ----

    [Fact]
    public async Task R3_E1()
    {
        var lane2 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane2.Id, "18:00", "20:00"));
        using (var cancellation = await fixture.Api.PostAsync($"/reservations/{a}/cancellation", content: null))
        {
            Assert.Equal(HttpStatusCode.NoContent, cancellation.StatusCode);
        }

        using var detail = await GetDetailAsync(a);

        var root = detail.RootElement;
        Assert.True(root.GetProperty("isCancelled").GetBoolean());
        var booking = Assert.Single(root.GetProperty("laneBookings").EnumerateArray());
        Assert.Equal(lane2.Id, booking.GetProperty("laneId").GetGuid());
        Assert.Equal("2026-12-12T17:00:00Z", booking.GetProperty("start").GetString());
        Assert.Equal("2026-12-12T19:00:00Z", booking.GetProperty("end").GetString());
    }

    // ---- R4 ----

    [Fact]
    public async Task R4_E1()
    {
        using var response = await GetAsync("0193a5b2-0000-7000-8000-000000000000");

        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"Expected 404, got {(int)response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task R4_E2()
    {
        using var response = await GetAsync("abc");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- Helpers ----

    /// <summary>An ISO 8601 time on 2026-12-12 at UTC+01:00.</summary>
    private static string At(string hhmm) => $"2026-12-12T{hhmm}:00+01:00";

    private static object Booking(Guid laneId, string start, string end) =>
        new { laneId, start = At(start), end = At(end) };

    private async Task<(Guid Id, int Number)> CreateLaneAsync()
    {
        var number = fixture.NextLaneNumber();
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var lane = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (lane.RootElement.GetProperty("id").GetGuid(), number);
    }

    private Task<Guid> CreateReservationAsync(params object[] laneBookings) =>
        CreateReservationAsync(new { name = "Jan Novák" }, null, laneBookings);

    private async Task<Guid> CreateReservationAsync(object customer, string? note, params object[] laneBookings)
    {
        using var response = await fixture.Api.PostAsJsonAsync("/reservations", new { customer, note, laneBookings });
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201, got {(int)response.StatusCode}: {body}");
        using var reservation = JsonDocument.Parse(body);
        return reservation.RootElement.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> GetAsync(string reservationId) =>
        fixture.Api.GetAsync($"/reservations/{reservationId}");

    /// <summary>Gets the detail of <paramref name="reservationId"/> and asserts 200.</summary>
    private async Task<JsonDocument> GetDetailAsync(Guid reservationId)
    {
        using var response = await GetAsync(reservationId.ToString());
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body);
    }
}
