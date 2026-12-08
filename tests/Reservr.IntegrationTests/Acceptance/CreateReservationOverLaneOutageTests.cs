using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0007: reservations and lane outages (R4.E6, R6). Now is 2026-12-05 17:30 Europe/Prague;
/// times are on Saturday 2026-12-12 at UTC+01:00 and every reservation is for "Jan Novák".
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class CreateReservationOverLaneOutageTests(ReservationAppFixture fixture)
{
    [Fact]
    public async Task R4_E6()
    {
        var lane3 = await CreateLaneAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => PostReservationAsync(Request(Booking(lane3, "18:00", "20:00"))))
                .Concat(Enumerable.Range(0, 5).Select(_ => EnterOutageRawAsync(lane3, "18:00", "20:00"))));
        try
        {
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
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
    public async Task R6_E1()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "10:00", "14:00");

        using var response = await PostReservationAsync(Request(Booking(lane1, "13:00", "15:00")));

        using var problem = await ReadConflictAsync(response);
        Assert.Empty(problem.RootElement.GetProperty("conflicts").EnumerateArray());
        AssertOutages(problem, (x, lane1, "2026-12-12T09:00:00Z", "2026-12-12T13:00:00Z"));
    }

    [Fact]
    public async Task R6_E2()
    {
        var lane1 = await CreateLaneAsync();
        await EnterOutageAsync(lane1, "10:00", "14:00");

        using var after = await PostReservationAsync(Request(Booking(lane1, "14:00", "16:00")));
        using var before = await PostReservationAsync(Request(Booking(lane1, "08:00", "10:00")));

        await AssertStatusAsync(after, HttpStatusCode.Created);
        await AssertStatusAsync(before, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R6_E3()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        await CreateReservationAsync(Booking(lane2, "18:00", "20:00"));
        var x = await EnterOutageAsync(lane1, "18:00", "22:00");

        using var response = await PostReservationAsync(Request(Booking(lane2, "19:00", "21:00"), Booking(lane1, "19:30", "21:00")));

        using var problem = await ReadConflictAsync(response);
        var conflict = Assert.Single(problem.RootElement.GetProperty("conflicts").EnumerateArray());
        Assert.Equal(lane2, conflict.GetProperty("laneId").GetGuid());
        Assert.Equal("2026-12-12T18:00:00Z", conflict.GetProperty("start").GetString());
        Assert.Equal("2026-12-12T20:00:00Z", conflict.GetProperty("end").GetString());
        AssertOutages(problem, (x, lane1, "2026-12-12T17:00:00Z", "2026-12-12T21:00:00Z"));
        using var afterwards = await PostReservationAsync(Request(Booking(lane2, "20:00", "21:00")));
        await AssertStatusAsync(afterwards, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R6_E4()
    {
        var lane1 = await CreateLaneAsync();
        await EnterOutageAsync(lane1, "10:00", "14:00");

        using var response = await PostReservationAsync(Request(Booking(lane1, "10:15", "11:15")));

        var body = await AssertStatusAsync(response, HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(body);
        var keys = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(["laneBookings[0].end", "laneBookings[0].start"], keys);
        Assert.False(json.RootElement.TryGetProperty("outages", out _));
    }

    [Fact]
    public async Task R6_E5()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "10:00", "12:00");
        var y = await EnterOutageAsync(lane1, "12:00", "14:00");

        using var response = await PostReservationAsync(Request(Booking(lane1, "11:00", "13:00")));

        using var problem = await ReadConflictAsync(response);
        AssertOutages(
            problem,
            (x, lane1, "2026-12-12T09:00:00Z", "2026-12-12T11:00:00Z"),
            (y, lane1, "2026-12-12T11:00:00Z", "2026-12-12T13:00:00Z"));
    }

    // ---- Helpers ----

    private static string At(string hhmm, int day = 12) => $"2026-12-{day:00}T{hhmm}:00+01:00";

    private static object Booking(Guid laneId, string start, string end) =>
        new { laneId, start = At(start), end = At(end) };

    private static object Request(params object[] laneBookings) =>
        new { customer = new { name = "Jan Novák" }, laneBookings };

    private async Task<Guid> CreateLaneAsync()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = fixture.NextLaneNumber() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var lane = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return lane.RootElement.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> PostReservationAsync(object body) => PostJsonAsync("/reservations", body);

    private Task<HttpResponseMessage> EnterOutageRawAsync(Guid laneId, string start, string end) =>
        PostJsonAsync($"/lanes/{laneId}/outages", new { start = At(start), end = At(end) });

    private Task<HttpResponseMessage> PostJsonAsync(string url, object body) =>
        fixture.Api.PostAsync(url, new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));

    private async Task CreateReservationAsync(params object[] laneBookings)
    {
        using var response = await PostReservationAsync(Request(laneBookings));
        await AssertStatusAsync(response, HttpStatusCode.Created);
    }

    private async Task<Guid> EnterOutageAsync(Guid laneId, string start, string end)
    {
        using var response = await EnterOutageRawAsync(laneId, start, end);
        var body = await AssertStatusAsync(response, HttpStatusCode.Created);
        using var outage = JsonDocument.Parse(body);
        return outage.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<string> AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {body}");
        return body;
    }

    private static async Task<JsonDocument> ReadConflictAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await AssertStatusAsync(response, HttpStatusCode.Conflict));

    private static void AssertOutages(JsonDocument problem, params (Guid Id, Guid LaneId, string Start, string End)[] expected)
    {
        var actual = problem.RootElement.GetProperty("outages").EnumerateArray()
            .Select(o => (o.GetProperty("id").GetGuid(), o.GetProperty("laneId").GetGuid(), o.GetProperty("start").GetString()!, o.GetProperty("end").GetString()!))
            .ToArray();
        Assert.Equal(expected, actual);
    }
}
