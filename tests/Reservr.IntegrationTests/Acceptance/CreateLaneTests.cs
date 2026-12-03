using System.Net.Http.Json;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>Spec 0002: Create lane.</summary>
[Collection(AcceptanceCollection.Name)]
public sealed class CreateLaneTests(AcceptanceAppFixture fixture)
{
    private sealed record LaneDto(Guid Id, int Number);

    [Fact]
    public async Task R1_E1()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = 42 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var lane = await response.Content.ReadFromJsonAsync<LaneDto>();
        Assert.NotNull(lane);
        Assert.Equal(42, lane.Number);
        Assert.Equal($"/lanes/{lane.Id}", response.Headers.Location?.OriginalString);
        Assert.Contains(lane, await GetLanesAsync());
    }

    [Fact]
    public async Task R1_E2()
    {
        var lane44 = await CreateLaneAsync(44);
        var lane43 = await CreateLaneAsync(43);

        var ours = (await GetLanesAsync()).Where(l => l.Id == lane43.Id || l.Id == lane44.Id);

        Assert.Equal([lane43, lane44], ours);
    }

    [Fact]
    public async Task R1_E3()
    {
        var lane45 = await CreateLaneAsync(45);
        var lane46 = await CreateLaneAsync(46);

        Assert.NotEqual(lane45.Id, lane46.Id);
    }

    [Fact]
    public async Task R2_E1()
    {
        var lane = await CreateLaneAsync(1);

        Assert.Equal(1, lane.Number);
    }

    [Fact]
    public async Task R2_E2()
    {
        var lane = await CreateLaneAsync(999);

        Assert.Equal(999, lane.Number);
    }

    [Fact]
    public async Task R2_E3()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = 0 });

        await AssertErrorOnNumberAsync(response);
    }

    [Fact]
    public async Task R2_E4()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = 1000 });

        await AssertErrorOnNumberAsync(response);
    }

    [Fact]
    public async Task R2_E5()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = -3 });

        await AssertErrorOnNumberAsync(response);
        Assert.DoesNotContain(await GetLanesAsync(), l => l.Number == -3);
    }

    [Fact]
    public async Task R3_E1()
    {
        using var response = await PostRawAsync("{}");

        await AssertErrorOnNumberAsync(response);
    }

    [Fact]
    public async Task R3_E2()
    {
        using var response = await PostRawAsync("""{ "number": null }""");

        await AssertErrorOnNumberAsync(response);
    }

    [Fact]
    public async Task R3_E3()
    {
        using var response = await PostRawAsync("""{ "number": "3" }""");

        await AssertErrorOnNumberAsync(response);
    }

    [Fact]
    public async Task R3_E4()
    {
        using var response = await PostRawAsync("""{ "number": 3.5 }""");

        await AssertErrorOnNumberAsync(response);
    }

    [Fact]
    public async Task R3_E5()
    {
        using var response = await PostRawAsync("""{ "number": 3.0 }""");

        await AssertErrorOnNumberAsync(response);
    }

    [Fact]
    public async Task R3_E6()
    {
        using var response = await PostRawAsync("""{ "number": 1e2 }""");

        await AssertErrorOnNumberAsync(response);
    }

    [Fact]
    public async Task R3_E7()
    {
        using var response = await PostRawAsync("""{ "number": 48, "name": "x" }""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var lane = await response.Content.ReadFromJsonAsync<LaneDto>();
        Assert.NotNull(lane);
        Assert.Equal(48, lane.Number);
    }

    [Fact]
    public async Task R4_E1()
    {
        var lane49 = await CreateLaneAsync(49);

        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = 49 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(lane49.Id, problem.RootElement.GetProperty("laneId").GetGuid());
        Assert.Single(await GetLanesAsync(), l => l.Number == 49);
    }

    [Fact]
    public async Task R4_E2()
    {
        await CreateLaneAsync(50);

        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = 51 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task R4_E3()
    {
        var requests = Enumerable.Range(0, 10)
            .Select(_ => fixture.Api.PostAsJsonAsync("/lanes", new { number = 47 }));

        var responses = await Task.WhenAll(requests);
        try
        {
            var statusCodes = responses.Select(r => r.StatusCode).ToArray();
            Assert.Single(statusCodes, HttpStatusCode.Created);
            Assert.Equal(9, statusCodes.Count(s => s == HttpStatusCode.Conflict));
            Assert.Single(await GetLanesAsync(), l => l.Number == 47);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    private Task<HttpResponseMessage> PostRawAsync(string json) =>
        fixture.Api.PostAsync("/lanes", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

    private static async Task AssertErrorOnNumberAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.TryGetProperty("errors", out var errors), "The problem details have no errors.");
        Assert.True(errors.TryGetProperty("number", out _), $"No error is keyed 'number': {errors}");
    }

    private async Task<LaneDto> CreateLaneAsync(int number)
    {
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
}
