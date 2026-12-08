using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0007, R1, R8.E6 and R9: lane outages in the day schedule and its stream. Now is
/// 2026-12-05 17:30 Europe/Prague; times are Europe/Prague local times at UTC+01:00.
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class DayScheduleOutagesTests(ReservationAppFixture fixture)
{
    private static readonly TimeSpan StreamTimeout = TimeSpan.FromSeconds(5);

    // ---- R1 ----

    [Fact]
    public async Task R1_E1()
    {
        var lane = await CreateLaneAsync();
        using var stream = await OpenStreamAsync("2026-12-12");
        using var first = await stream.NextSnapshotAsync(StreamTimeout);
        var renumbered = fixture.NextLaneNumber();

        using var response = await fixture.Api.PatchAsync(
            $"/lanes/{lane}", Json($$"""{ "number": {{renumbered}} }"""));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var snapshot = await stream.NextSnapshotMatchingAsync(
            s => s.RootElement.GetProperty("lanes").EnumerateArray()
                .Any(l => l.GetProperty("id").GetGuid() == lane && l.GetProperty("number").GetInt32() == renumbered),
            StreamTimeout);
        Assert.NotNull(snapshot);
    }

    [Fact]
    public async Task R1_E2()
    {
        var lane = await CreateLaneAsync();
        using var stream = await OpenStreamAsync("2026-12-12");
        using var first = await stream.NextSnapshotAsync(StreamTimeout);

        var x = await EnterOutageAsync(lane, "10:00", "14:00");

        using var snapshot = await stream.NextSnapshotMatchingAsync(s => OutageIds(s).Contains(x), StreamTimeout);
        Assert.NotNull(snapshot);
    }

    [Fact]
    public async Task R1_E3()
    {
        var lane = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane, "10:00", "14:00");
        using var stream = await OpenStreamAsync("2026-12-12");
        using var first = await stream.NextSnapshotAsync(StreamTimeout);

        using var response = await fixture.Api.PatchAsync(
            $"/lanes/{lane}/outages/{x}", Json($$"""{ "end": "{{At("2026-12-12", "16:00")}}" }"""));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var snapshot = await stream.NextSnapshotMatchingAsync(
            s => FindOutage(s, x) is { } o && o.GetProperty("end").GetString() == "2026-12-12T15:00:00Z", StreamTimeout);
        Assert.NotNull(snapshot);
    }

    [Fact]
    public async Task R1_E4()
    {
        var lane = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane, "10:00", "14:00");
        using var stream = await OpenStreamAsync("2026-12-12");
        using var first = await stream.NextSnapshotAsync(StreamTimeout);
        Assert.Contains(x, OutageIds(first));

        using var response = await fixture.Api.DeleteAsync($"/lanes/{lane}/outages/{x}");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var snapshot = await stream.NextSnapshotMatchingAsync(s => !OutageIds(s).Contains(x), StreamTimeout);
        Assert.NotNull(snapshot);
    }

    // ---- R8.E6 ----

    [Fact]
    public async Task R8_E6()
    {
        var lane = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane, "10:00", "14:00", "2026-12-01");

        using var response = await fixture.Api.DeleteAsync($"/lanes/{lane}/outages/{x}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var schedule = await GetScheduleAsync("2026-12-01");
        Assert.DoesNotContain(x, OutageIds(schedule));
    }

    // ---- R9 ----

    [Fact]
    public async Task R9_E1()
    {
        var lane = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane, "10:00", "14:00");

        using var before = await GetScheduleAsync("2026-12-11");
        using var day = await GetScheduleAsync("2026-12-12");
        using var after = await GetScheduleAsync("2026-12-13");

        Assert.DoesNotContain(x, OutageIds(before));
        Assert.DoesNotContain(x, OutageIds(after));
        var outage = FindOutage(day, x)!.Value;
        Assert.Equal(lane, outage.GetProperty("laneId").GetGuid());
        Assert.Equal("2026-12-12T09:00:00Z", outage.GetProperty("start").GetString());
        Assert.Equal("2026-12-12T13:00:00Z", outage.GetProperty("end").GetString());
    }

    [Fact]
    public async Task R9_E2()
    {
        var lane = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane, "20:00", "10:00", endDate: "2026-12-14");

        foreach (var date in new[] { "2026-12-12", "2026-12-13", "2026-12-14" })
        {
            using var schedule = await GetScheduleAsync(date);
            var outage = FindOutage(schedule, x)!.Value;
            Assert.Equal("2026-12-12T19:00:00Z", outage.GetProperty("start").GetString());
            Assert.Equal("2026-12-14T09:00:00Z", outage.GetProperty("end").GetString());
        }
    }

    [Fact]
    public async Task R9_E3()
    {
        var lane = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane, "18:00", "00:00", endDate: "2026-12-13");

        using var day = await GetScheduleAsync("2026-12-12");
        using var next = await GetScheduleAsync("2026-12-13");

        Assert.Contains(x, OutageIds(day));
        Assert.DoesNotContain(x, OutageIds(next));
    }

    [Fact]
    public async Task R9_E4()
    {
        var lane = await CreateLaneAsync();
        var x = await EnterOutageAsync(lane, "10:00", "14:00", "2026-12-01");

        using var schedule = await GetScheduleAsync("2026-12-01");

        Assert.Contains(x, OutageIds(schedule));
    }

    // ---- Helpers ----

    private static string At(string date, string hhmm) => $"{date}T{hhmm}:00+01:00";

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private static Guid[] OutageIds(JsonDocument schedule) =>
        schedule.RootElement.GetProperty("outages").EnumerateArray().Select(o => o.GetProperty("id").GetGuid()).ToArray();

    private static JsonElement? FindOutage(JsonDocument schedule, Guid id) =>
        schedule.RootElement.GetProperty("outages").EnumerateArray()
            .Where(o => o.GetProperty("id").GetGuid() == id)
            .Select(o => (JsonElement?)o)
            .SingleOrDefault();

    private async Task<Guid> CreateLaneAsync()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = fixture.NextLaneNumber() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var lane = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return lane.RootElement.GetProperty("id").GetGuid();
    }

    private async Task<Guid> EnterOutageAsync(Guid laneId, string start, string end, string date = "2026-12-12", string? endDate = null)
    {
        using var response = await fixture.Api.PostAsJsonAsync(
            $"/lanes/{laneId}/outages", new { start = At(date, start), end = At(endDate ?? date, end) });
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201, got {(int)response.StatusCode}: {body}");
        using var outage = JsonDocument.Parse(body);
        return outage.RootElement.GetProperty("id").GetGuid();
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

    private async Task<SseStream> OpenStreamAsync(string date)
    {
        using var cts = new CancellationTokenSource(StreamTimeout);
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
