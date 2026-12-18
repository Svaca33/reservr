using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0009: Change the reservation note. Now is 2026-12-05 17:30 Europe/Prague; unless a test
/// says otherwise, times are Europe/Prague local times on 2026-12-06 (UTC+01:00) and reservation A
/// is for "Jan Novák", "+420 777 123 456" on lane 1 18:00-20:00.
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class ChangeReservationNoteTests(ReservationAppFixture fixture)
{
    private const string Name = "Jan Novák";
    private const string Phone = "+420 777 123 456";

    // ---- R1 ----

    [Fact]
    public async Task R1_E1()
    {
        var a = await CreateReservationAsync(null);

        using var response = await ChangeAsync(a, new { note = "Narozeniny, 8 osob" });

        await AssertNoteResponseAsync(response, "Narozeniny, 8 osob");
        await AssertDetailAsync(a, "Narozeniny, 8 osob");
        using var schedule = await GetScheduleAsync();
        var reservation = Find(schedule, a);
        Assert.NotNull(reservation);
        Assert.Equal("Narozeniny, 8 osob", reservation.Value.GetProperty("note").GetString());
        Assert.Equal(Name, reservation.Value.GetProperty("customer").GetProperty("name").GetString());
        Assert.Equal(Phone, reservation.Value.GetProperty("customer").GetProperty("phone").GetString());
    }

    [Fact]
    public async Task R1_E2()
    {
        var a = await CreateReservationAsync("Narozeniny");

        using var response = await ChangeAsync(a, new { note = "Narozeniny, přinesou dort" });

        await AssertNoteResponseAsync(response, "Narozeniny, přinesou dort");
        await AssertDetailAsync(a, "Narozeniny, přinesou dort");
    }

    [Theory]
    [InlineData("""{ "note": null }""")]
    [InlineData("""{ "note": "   " }""")]
    public async Task R1_E3(string body)
    {
        var a = await CreateReservationAsync("Narozeniny");

        using var response = await ChangeRawAsync(a.ToString(), body);

        await AssertNoteResponseAsync(response, null);
        await AssertDetailAsync(a, null);
    }

    [Fact]
    public async Task R1_E4()
    {
        var a = await CreateReservationAsync("Narozeniny");
        var b = await CreateReservationAsync("Narozeniny");

        using var response = await ChangeAsync(a, new { note = "Firemní akce" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertDetailAsync(b, "Narozeniny");
    }

    // ---- R2 ----

    [Fact]
    public async Task R2_E1()
    {
        var a = await CreateReservationAsync("Narozeniny");
        var note = new string('a', 500);

        using var response = await ChangeAsync(a, new { note });

        await AssertNoteResponseAsync(response, note);
        await AssertDetailAsync(a, note);
    }

    [Fact]
    public async Task R2_E2()
    {
        var a = await CreateReservationAsync("Narozeniny");

        using var response = await ChangeAsync(a, new { note = new string('a', 501) });

        await AssertValidationAsync(response, "note");
        await AssertDetailAsync(a, "Narozeniny");
    }

    [Fact]
    public async Task R2_E3()
    {
        var a = await CreateReservationAsync(null);

        using var response = await ChangeAsync(a, new { note = "  Narozeniny  " });

        await AssertNoteResponseAsync(response, "Narozeniny");
        await AssertDetailAsync(a, "Narozeniny");
    }

    [Fact]
    public async Task R2_E4()
    {
        var a = await CreateReservationAsync(null);
        var text = new string('a', 498);

        using var response = await ChangeAsync(a, new { note = "  " + text + "  " });

        await AssertNoteResponseAsync(response, text);
        await AssertDetailAsync(a, text);
    }

    // ---- R3 ----

    [Fact]
    public async Task R3_E1()
    {
        var a = await CreateReservationAsync(null);
        await CancelAsync(a);

        using var response = await ChangeAsync(a, new { note = "Zrušeno kvůli nemoci" });

        await AssertNoteResponseAsync(response, "Zrušeno kvůli nemoci");
        using var detail = await GetDetailAsync(a);
        Assert.Equal("Zrušeno kvůli nemoci", detail.RootElement.GetProperty("note").GetString());
        Assert.True(detail.RootElement.GetProperty("isCancelled").GetBoolean());
    }

    // ---- R4 ----

    [Fact]
    public async Task R4_E1()
    {
        var lane = await CreateLaneAsync();
        var a = await CreateReservationOnAsync(lane, null, "2026-12-05T17:30:00+01:00", "2026-12-05T19:00:00+01:00");

        using var response = await ChangeAsync(a, new { note = "Rozbitá koule" });

        await AssertNoteResponseAsync(response, "Rozbitá koule");
    }

    // ---- R5 ----

    [Fact]
    public async Task R5_E1()
    {
        var a = await CreateReservationAsync(null);
        using var stream = await OpenStreamAsync("2026-12-06");
        using var first = await stream.NextSnapshotAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(Find(first, a));

        using var response = await ChangeAsync(a, new { note = "Narozeniny" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var snapshot = await stream.NextSnapshotMatchingAsync(
            s => Find(s, a)?.GetProperty("note").GetString() == "Narozeniny",
            TimeSpan.FromSeconds(5));
        Assert.NotNull(snapshot);
    }

    // ---- R6 ----

    [Fact]
    public async Task R6_E1()
    {
        using var response = await ChangeRawAsync("00000000-0000-7000-8000-000000000001", """{ "note": "Narozeniny" }""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task R6_E2()
    {
        using var response = await ChangeRawAsync("abc", """{ "note": "Narozeniny" }""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- R7 ----

    [Fact]
    public async Task R7_E1()
    {
        var a = await CreateReservationAsync("Narozeniny");

        using var response = await ChangeAsync(a, new { note = "Dort", phone = "+420 777 654 321" });

        await AssertValidationAsync(response, "phone");
        using var detail = await GetDetailAsync(a);
        Assert.Equal("Narozeniny", detail.RootElement.GetProperty("note").GetString());
        Assert.Equal(Phone, detail.RootElement.GetProperty("customer").GetProperty("phone").GetString());
    }

    [Fact]
    public async Task R7_E2()
    {
        var a = await CreateReservationAsync("Narozeniny");

        using var response = await ChangeAsync(a, new { note = new string('a', 501), text = "Dort" });

        await AssertValidationAsync(response, "note", "text");
        await AssertDetailAsync(a, "Narozeniny");
    }

    // ---- R8 ----

    [Fact]
    public async Task R8_E1()
    {
        var a = await CreateReservationAsync("Narozeniny");

        using var response = await ChangeAsync(a, new { });

        await AssertNoteResponseAsync(response, "Narozeniny");
        await AssertDetailAsync(a, "Narozeniny");
    }

    // ---- R9 ----

    [Theory]
    [InlineData("""{ "note": 5 }""")]
    [InlineData("""{ "note": {} }""")]
    public async Task R9_E1(string body)
    {
        var a = await CreateReservationAsync("Narozeniny");

        using var response = await ChangeRawAsync(a.ToString(), body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertDetailAsync(a, "Narozeniny");
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("")]
    public async Task R9_E2(string body)
    {
        var a = await CreateReservationAsync(null);

        using var response = await ChangeRawAsync(a.ToString(), body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- Helpers ----

    private async Task<Guid> CreateLaneAsync()
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number = fixture.NextLaneNumber() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var lane = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return lane.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>Reservation A on a new lane, 18:00-20:00 on 2026-12-06.</summary>
    private async Task<Guid> CreateReservationAsync(string? note) =>
        await CreateReservationOnAsync(await CreateLaneAsync(), note, "2026-12-06T18:00:00+01:00", "2026-12-06T20:00:00+01:00");

    private async Task<Guid> CreateReservationOnAsync(Guid lane, string? note, string start, string end)
    {
        using var response = await fixture.Api.PostAsJsonAsync("/reservations", new
        {
            customer = new { name = Name, phone = Phone },
            note,
            laneBookings = new[] { new { laneId = lane, start, end } },
        });
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201, got {(int)response.StatusCode}: {body}");
        using var reservation = JsonDocument.Parse(body);
        return reservation.RootElement.GetProperty("id").GetGuid();
    }

    private async Task CancelAsync(Guid reservationId)
    {
        using var response = await fixture.Api.PostAsync($"/reservations/{reservationId}/cancellation", content: null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private Task<HttpResponseMessage> ChangeAsync(Guid id, object body) =>
        ChangeRawAsync(id.ToString(), JsonSerializer.Serialize(body));

    private Task<HttpResponseMessage> ChangeRawAsync(string id, string body) =>
        fixture.Api.PatchAsync($"/reservations/{id}/note", new StringContent(body, Encoding.UTF8, "application/json"));

    private static async Task AssertNoteResponseAsync(HttpResponseMessage response, string? note)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        Assert.Equal(note, json.RootElement.GetProperty("note").GetString());
    }

    private static async Task AssertValidationAsync(HttpResponseMessage response, params string[] keys)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected 400, got {(int)response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        var actual = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(keys.Order().ToArray(), actual);
    }

    private async Task AssertDetailAsync(Guid id, string? note)
    {
        using var detail = await GetDetailAsync(id);
        Assert.Equal(note, detail.RootElement.GetProperty("note").GetString());
    }

    private async Task<JsonDocument> GetDetailAsync(Guid id)
    {
        using var response = await fixture.Api.GetAsync($"/reservations/{id}");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body);
    }

    private async Task<JsonDocument> GetScheduleAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/day-schedules/2026-12-06");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await fixture.Api.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body);
    }

    private static JsonElement? Find(JsonDocument schedule, Guid id)
    {
        foreach (var reservation in schedule.RootElement.GetProperty("reservations").EnumerateArray())
        {
            if (reservation.GetProperty("id").GetGuid() == id)
            {
                return reservation.Clone();
            }
        }

        return null;
    }

    private async Task<SseStream> OpenStreamAsync(string date)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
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
