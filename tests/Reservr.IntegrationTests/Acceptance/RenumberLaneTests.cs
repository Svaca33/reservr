using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0007, R2: Renumber lane. Now is 2026-12-05 17:30 Europe/Prague; times are on
/// 2026-12-12 at UTC+01:00. Lane numbers come from the fixture, so no test shares one.
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class RenumberLaneTests(ReservationAppFixture fixture)
{
    private sealed record LaneDto(Guid Id, int Number);

    [Fact]
    public async Task R2_E1()
    {
        var lane = await CreateLaneAsync();
        var newNumber = fixture.NextLaneNumber();

        using var response = await PatchAsync(lane.Id.ToString(), $$"""{ "number": {{newNumber}} }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new LaneDto(lane.Id, newNumber), await response.Content.ReadFromJsonAsync<LaneDto>());
        var lanes = await GetLanesAsync();
        Assert.Contains(new LaneDto(lane.Id, newNumber), lanes);
        Assert.DoesNotContain(lanes, l => l.Number == lane.Number);
    }

    [Fact]
    public async Task R2_E2()
    {
        var lane = await CreateLaneAsync();
        var newNumber = fixture.NextLaneNumber();
        var a = await CreateReservationAsync(lane.Id);

        using var response = await PatchAsync(lane.Id.ToString(), $$"""{ "number": {{newNumber}} }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var detail = JsonDocument.Parse(await fixture.Api.GetStringAsync($"/reservations/{a}"));
        var booking = Assert.Single(detail.RootElement.GetProperty("laneBookings").EnumerateArray());
        Assert.Equal(lane.Id, booking.GetProperty("laneId").GetGuid());
        Assert.Equal(newNumber, booking.GetProperty("laneNumber").GetInt32());
        using var schedule = JsonDocument.Parse(await fixture.Api.GetStringAsync("/day-schedules/2026-12-12"));
        var scheduled = schedule.RootElement.GetProperty("lanes").EnumerateArray()
            .Single(l => l.GetProperty("id").GetGuid() == lane.Id);
        Assert.Equal(newNumber, scheduled.GetProperty("number").GetInt32());
    }

    [Fact]
    public async Task R2_E3()
    {
        var lane = await CreateLaneAsync();

        using var response = await PatchAsync(lane.Id.ToString(), $$"""{ "number": {{lane.Number}} }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(lane, await response.Content.ReadFromJsonAsync<LaneDto>());
    }

    [Fact]
    public async Task R2_E4()
    {
        var lane = await CreateLaneAsync();
        var newNumber = fixture.NextLaneNumber();

        using var renumber = await PatchAsync(lane.Id.ToString(), $$"""{ "number": {{newNumber}} }""");
        using var create = await fixture.Api.PostAsJsonAsync("/lanes", new { number = lane.Number });

        Assert.Equal(HttpStatusCode.OK, renumber.StatusCode);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public async Task R2_E5(int number)
    {
        var lane = await CreateLaneAsync();

        using var response = await PatchAsync(lane.Id.ToString(), $$"""{ "number": {{number}} }""");

        await AssertValidationErrorOnAsync(response, "number");
        Assert.Contains(lane, await GetLanesAsync());
    }

    [Fact]
    public async Task R2_E6()
    {
        var lane44 = await CreateLaneAsync();
        var lane45 = await CreateLaneAsync();

        using var response = await PatchAsync(lane45.Id.ToString(), $$"""{ "number": {{lane44.Number}} }""");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(lane44.Id, problem.RootElement.GetProperty("laneId").GetGuid());
        var lanes = await GetLanesAsync();
        Assert.Contains(lane44, lanes);
        Assert.Contains(lane45, lanes);
    }

    [Fact]
    public async Task R2_E7()
    {
        var lanes = new List<LaneDto>();
        for (var i = 0; i < 10; i++)
        {
            lanes.Add(await CreateLaneAsync());
        }

        var target = fixture.NextLaneNumber();
        var responses = await Task.WhenAll(lanes.Select(l => PatchAsync(l.Id.ToString(), $$"""{ "number": {{target}} }""")));
        try
        {
            var statusCodes = responses.Select(r => r.StatusCode).ToArray();
            Assert.Single(statusCodes, HttpStatusCode.OK);
            Assert.Equal(9, statusCodes.Count(s => s == HttpStatusCode.Conflict));
            Assert.Single(await GetLanesAsync(), l => l.Number == target);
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
    public async Task R2_E8()
    {
        var lane = await CreateLaneAsync();

        using var response = await PatchAsync(lane.Id.ToString(), "{}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(lane, await response.Content.ReadFromJsonAsync<LaneDto>());
    }

    [Theory]
    [InlineData("""{ "number": null }""")]
    [InlineData("""{ "number": "3" }""")]
    [InlineData("""{ "number": 3.5 }""")]
    [InlineData("""{ "number": 3.0 }""")]
    [InlineData("""{ "number": 1e2 }""")]
    public async Task R2_E9(string body)
    {
        var lane = await CreateLaneAsync();

        using var response = await PatchAsync(lane.Id.ToString(), body);

        await AssertValidationErrorOnAsync(response, "number");
        Assert.Contains(lane, await GetLanesAsync());
    }

    [Fact]
    public async Task R2_E10()
    {
        var lane = await CreateLaneAsync();

        using var response = await PatchAsync(lane.Id.ToString(), """{ "numbr": 74 }""");

        await AssertValidationErrorOnAsync(response, "numbr");
        Assert.Contains(lane, await GetLanesAsync());
    }

    [Theory]
    [InlineData("00000000-0000-7000-8000-000000000001")]
    [InlineData("abc")]
    public async Task R2_E11(string id)
    {
        using var response = await PatchAsync(id, $$"""{ "number": {{fixture.NextLaneNumber()}} }""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- Helpers ----

    private Task<HttpResponseMessage> PatchAsync(string id, string json) =>
        fixture.Api.PatchAsync($"/lanes/{id}", new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task AssertValidationErrorOnAsync(HttpResponseMessage response, string key)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = problem.RootElement.GetProperty("errors");
        Assert.Equal([key], errors.EnumerateObject().Select(p => p.Name));
    }

    private async Task<LaneDto> CreateLaneAsync()
    {
        var number = fixture.NextLaneNumber();
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var lane = await response.Content.ReadFromJsonAsync<LaneDto>();
        Assert.NotNull(lane);
        return lane;
    }

    private async Task<LaneDto[]> GetLanesAsync()
    {
        var lanes = await fixture.Api.GetFromJsonAsync<LaneDto[]>("/lanes");
        Assert.NotNull(lanes);
        return lanes;
    }

    private async Task<Guid> CreateReservationAsync(Guid laneId)
    {
        var laneBookings = new[] { new { laneId, start = "2026-12-12T18:00:00+01:00", end = "2026-12-12T20:00:00+01:00" } };
        using var response = await fixture.Api.PostAsJsonAsync(
            "/reservations", new { customer = new { name = "Jan Novák" }, note = (string?)null, laneBookings });
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201, got {(int)response.StatusCode}: {body}");
        using var reservation = JsonDocument.Parse(body);
        return reservation.RootElement.GetProperty("id").GetGuid();
    }
}
