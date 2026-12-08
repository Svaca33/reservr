using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0007, R7: Change lane outage. Now is 2026-12-05 17:30 Europe/Prague; unless a test
/// says otherwise, times are on Saturday 2026-12-12 at UTC+01:00 and every reservation is
/// for "Jan Novák".
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class ChangeLaneOutageTests(ReservationAppFixture fixture)
{
    [Fact]
    public async Task R7_E1()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "10:00", "14:00");

        using var response = await PatchAsync(lane1.ToString(), x.ToString(), $$"""{ "start": "{{At("12:00")}}", "end": "{{At("16:00")}}" }""");

        var body = await AssertStatusAsync(response, HttpStatusCode.OK);
        using var json = JsonDocument.Parse(body);
        Assert.Equal(x, json.RootElement.GetProperty("id").GetGuid());
        Assert.Equal(lane1, json.RootElement.GetProperty("laneId").GetGuid());
        Assert.Equal("2026-12-12T11:00:00Z", json.RootElement.GetProperty("start").GetString());
        Assert.Equal("2026-12-12T15:00:00Z", json.RootElement.GetProperty("end").GetString());
        using var free = await BookAsync(lane1, "10:00", "11:00");
        await AssertStatusAsync(free, HttpStatusCode.Created);
        using var blocked = await BookAsync(lane1, "15:00", "16:00");
        await AssertStatusAsync(blocked, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task R7_E2()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "10:00", "14:00");

        using var response = await PatchAsync(lane1.ToString(), x.ToString(), $$"""{ "end": "{{At("18:00")}}" }""");

        var body = await AssertStatusAsync(response, HttpStatusCode.OK);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("2026-12-12T09:00:00Z", json.RootElement.GetProperty("start").GetString());
        Assert.Equal("2026-12-12T17:00:00Z", json.RootElement.GetProperty("end").GetString());
    }

    [Fact]
    public async Task R7_E3()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "10:00", "14:00");

        using var response = await PatchAsync(lane1.ToString(), x.ToString(), "{}");

        var body = await AssertStatusAsync(response, HttpStatusCode.OK);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("2026-12-12T09:00:00Z", json.RootElement.GetProperty("start").GetString());
        Assert.Equal("2026-12-12T13:00:00Z", json.RootElement.GetProperty("end").GetString());
    }

    [Fact]
    public async Task R7_E4()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(lane1, "18:00", "20:00");
        var x = await EnterOutageAsync(lane1, "10:00", "14:00");

        using var response = await PatchAsync(lane1.ToString(), x.ToString(), $$"""{ "end": "{{At("19:00")}}" }""");

        var body = await AssertStatusAsync(response, HttpStatusCode.Conflict);
        using var json = JsonDocument.Parse(body);
        var booking = Assert.Single(json.RootElement.GetProperty("laneBookings").EnumerateArray());
        Assert.Equal(a, booking.GetProperty("reservationId").GetGuid());
        using var free = await BookAsync(lane1, "15:00", "16:00");
        await AssertStatusAsync(free, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R7_E5()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "10:00", "14:00");
        var y = await EnterOutageAsync(lane1, "16:00", "18:00");

        using var response = await PatchAsync(lane1.ToString(), x.ToString(), $$"""{ "end": "{{At("17:00")}}" }""");

        var body = await AssertStatusAsync(response, HttpStatusCode.Conflict);
        using var json = JsonDocument.Parse(body);
        var outage = Assert.Single(json.RootElement.GetProperty("laneOutages").EnumerateArray());
        Assert.Equal(y, outage.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task R7_E6()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "10:00", "14:00");

        using var offGrid = await PatchAsync(lane1.ToString(), x.ToString(), $$"""{ "start": "{{At("10:15")}}" }""");
        using var nullStart = await PatchAsync(lane1.ToString(), x.ToString(), """{ "start": null }""");
        using var beforeStart = await PatchAsync(lane1.ToString(), x.ToString(), $$"""{ "end": "{{At("09:00")}}" }""");

        await AssertInvalidAsync(offGrid, "start");
        await AssertInvalidAsync(nullStart, "start");
        await AssertInvalidAsync(beforeStart, "end");
        using var free = await BookAsync(lane1, "15:00", "16:00");
        await AssertStatusAsync(free, HttpStatusCode.Created);
        using var blocked = await BookAsync(lane1, "13:00", "14:00");
        await AssertStatusAsync(blocked, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task R7_E7()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "10:00", "14:00");

        using var response = await PatchAsync(lane1.ToString(), x.ToString(), $$"""{ "until": "{{At("16:00")}}" }""");

        await AssertInvalidAsync(response, "until");
        using var blocked = await BookAsync(lane1, "13:00", "14:00");
        await AssertStatusAsync(blocked, HttpStatusCode.Conflict);
        using var free = await BookAsync(lane1, "15:00", "16:00");
        await AssertStatusAsync(free, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R7_E8()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane2, "10:00", "14:00");

        using var response = await PatchAsync(lane1.ToString(), x.ToString(), $$"""{ "end": "{{At("16:00")}}" }""");

        await AssertStatusAsync(response, HttpStatusCode.NotFound);
        using var free = await BookAsync(lane2, "15:00", "16:00");
        await AssertStatusAsync(free, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R7_E9()
    {
        var lane3 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane3, "10:00", "12:00");

        var change = PatchAsync(lane3.ToString(), x.ToString(), $$"""{ "start": "{{At("18:00")}}", "end": "{{At("20:00")}}" }""");
        var bookings = Enumerable.Range(0, 9).Select(_ => BookAsync(lane3, "18:00", "20:00")).ToArray();
        var responses = await Task.WhenAll(bookings.Append(change));

        try
        {
            var changed = responses[^1].StatusCode == HttpStatusCode.OK;
            var created = responses[..^1].Count(r => r.StatusCode == HttpStatusCode.Created);
            var conflicts = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);
            Assert.True(
                changed ? created == 0 && conflicts == 9 : created == 1 && conflicts == 9,
                $"Expected the change or exactly one booking to win, got changed={changed}, created={created}, conflicts={conflicts}.");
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
    public async Task R7_E10()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "17:30", "22:00", day: 5);

        using var response = await PatchAsync(lane1.ToString(), x.ToString(), $$"""{ "start": "{{At("15:00", 5)}}" }""");

        await AssertStatusAsync(response, HttpStatusCode.OK);
    }

    // ---- Helpers ----

    private static string At(string hhmm, int day = 12) => $"2026-12-{day:00}T{hhmm}:00+01:00";

    private async Task<Guid> CreateLaneAsync()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = fixture.NextLaneNumber() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var lane = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return lane.RootElement.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> BookAsync(Guid laneId, string start, string end, int day = 12) =>
        fixture.Api.PostAsJsonAsync("/reservations", new
        {
            customer = new { name = "Jan Novák" },
            laneBookings = new[] { new { laneId, start = At(start, day), end = At(end, day) } },
        });

    private async Task<Guid> CreateReservationAsync(Guid laneId, string start, string end)
    {
        using var response = await BookAsync(laneId, start, end);
        var body = await AssertStatusAsync(response, HttpStatusCode.Created);
        using var reservation = JsonDocument.Parse(body);
        return reservation.RootElement.GetProperty("id").GetGuid();
    }

    private async Task<Guid> EnterOutageAsync(Guid laneId, string start, string end, int day = 12)
    {
        using var response = await fixture.Api.PostAsJsonAsync(
            $"/lanes/{laneId}/outages", new { start = At(start, day), end = At(end, day) });
        var body = await AssertStatusAsync(response, HttpStatusCode.Created);
        using var outage = JsonDocument.Parse(body);
        return outage.RootElement.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> PatchAsync(string laneId, string id, string json) =>
        fixture.Api.PatchAsync(
            $"/lanes/{laneId}/outages/{id}",
            new StringContent(json, Encoding.UTF8, "application/json"));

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
