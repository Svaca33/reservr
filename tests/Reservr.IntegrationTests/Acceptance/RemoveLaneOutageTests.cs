using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0007, R8: Remove lane outage. Now is 2026-12-05 17:30 Europe/Prague; times are at
/// UTC+01:00 and every reservation is for "Jan Novák".
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class RemoveLaneOutageTests(ReservationAppFixture fixture)
{
    [Fact]
    public async Task R8_E1()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "2026-12-12", "10:00", "14:00");

        using var response = await fixture.Api.DeleteAsync($"/lanes/{lane1}/outages/{x}");

        await AssertStatusAsync(response, HttpStatusCode.NoContent);
        using var booked = await BookAsync(lane1, "2026-12-12", "10:00", "14:00");
        await AssertStatusAsync(booked, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R8_E2()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "2026-12-05", "17:30", "22:00");

        using var response = await fixture.Api.DeleteAsync($"/lanes/{lane1}/outages/{x}");

        await AssertStatusAsync(response, HttpStatusCode.NoContent);
        using var booked = await BookAsync(lane1, "2026-12-05", "18:00", "20:00");
        await AssertStatusAsync(booked, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R8_E3()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "2026-12-12", "10:00", "14:00");
        using var first = await fixture.Api.DeleteAsync($"/lanes/{lane1}/outages/{x}");
        await AssertStatusAsync(first, HttpStatusCode.NoContent);

        using var again = await fixture.Api.DeleteAsync($"/lanes/{lane1}/outages/{x}");

        await AssertStatusAsync(again, HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task R8_E4()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane2, "2026-12-12", "10:00", "14:00");

        using var response = await fixture.Api.DeleteAsync($"/lanes/{lane1}/outages/{x}");

        await AssertStatusAsync(response, HttpStatusCode.NoContent);
        using var booked = await BookAsync(lane2, "2026-12-12", "10:00", "14:00");
        await AssertStatusAsync(booked, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task R8_E5()
    {
        using var unknown = await fixture.Api.DeleteAsync(
            "/lanes/00000000-0000-7000-8000-000000000001/outages/00000000-0000-7000-8000-000000000002");
        await AssertStatusAsync(unknown, HttpStatusCode.NotFound);

        using var notGuid = await fixture.Api.DeleteAsync("/lanes/abc/outages/abc");
        await AssertStatusAsync(notGuid, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task R8_E7()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "2026-12-12", "10:00", "14:00");

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => fixture.Api.DeleteAsync($"/lanes/{lane1}/outages/{x}")));

        foreach (var response in responses)
        {
            using (response)
            {
                await AssertStatusAsync(response, HttpStatusCode.NoContent);
            }
        }

        using var booked = await BookAsync(lane1, "2026-12-12", "10:00", "14:00");
        await AssertStatusAsync(booked, HttpStatusCode.Created);
    }

    [Fact]
    public async Task R8_E8()
    {
        var lane1 = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane1, "2026-12-12", "10:00", "12:00");
        var change = $$"""{ "start": "{{At("2026-12-12", "14:00")}}", "end": "{{At("2026-12-12", "16:00")}}" }""";

        var removal = fixture.Api.DeleteAsync($"/lanes/{lane1}/outages/{x}");
        var changes = Enumerable.Range(0, 9).Select(_ => fixture.Api.PatchAsync(
            $"/lanes/{lane1}/outages/{x}", new StringContent(change, Encoding.UTF8, "application/json"))).ToArray();
        var responses = await Task.WhenAll(changes.Prepend(removal));

        foreach (var response in responses[..1])
        {
            using (response)
            {
                await AssertStatusAsync(response, HttpStatusCode.NoContent);
            }
        }

        foreach (var response in responses[1..])
        {
            using (response)
            {
                Assert.True(
                    response.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound,
                    $"Expected 200 or 404, got {(int)response.StatusCode}.");
            }
        }

        using var first = await BookAsync(lane1, "2026-12-12", "10:00", "12:00");
        await AssertStatusAsync(first, HttpStatusCode.Created);
        using var second = await BookAsync(lane1, "2026-12-12", "14:00", "16:00");
        await AssertStatusAsync(second, HttpStatusCode.Created);
    }

    // ---- Helpers ----

    private static string At(string date, string hhmm) => $"{date}T{hhmm}:00+01:00";

    private async Task<Guid> CreateLaneAsync()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = fixture.NextLaneNumber() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var lane = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return lane.RootElement.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> BookAsync(Guid laneId, string date, string start, string end) =>
        fixture.Api.PostAsJsonAsync("/reservations", new
        {
            customer = new { name = "Jan Novák" },
            laneBookings = new[] { new { laneId, start = At(date, start), end = At(date, end) } },
        });

    private async Task<Guid> EnterOutageAsync(Guid laneId, string date, string start, string end)
    {
        using var response = await fixture.Api.PostAsJsonAsync(
            $"/lanes/{laneId}/outages", new { start = At(date, start), end = At(date, end) });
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
}
