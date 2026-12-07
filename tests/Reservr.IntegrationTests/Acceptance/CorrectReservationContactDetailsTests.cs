using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0005: Correct reservation contact details. Now is 2026-12-05 17:30 Europe/Prague;
/// unless a test says otherwise, times are Europe/Prague local times on 2026-12-06 (UTC+01:00)
/// and reservation A is for "Jan Novák", "+420 777 123 456", "jan@example.cz" on lane 1 18:00-20:00.
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class CorrectReservationContactDetailsTests(ReservationAppFixture fixture)
{
    private const string Name = "Jan Novák";
    private const string Phone = "+420 777 123 456";
    private const string Email = "jan@example.cz";
    private const string NewPhone = "+420 777 654 321";

    // ---- R1 ----

    [Fact]
    public async Task R1_E1()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { phone = NewPhone });

        await AssertContactAsync(response, Name, NewPhone, Email);
        await AssertScheduleShowsAsync(a, Name, NewPhone, Email);
    }

    [Fact]
    public async Task R1_E2()
    {
        var a = await CreateReservationAsync();
        var b = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { phone = NewPhone });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertScheduleShowsAsync(b, Name, Phone, Email);
    }

    [Fact]
    public async Task R1_E3()
    {
        var a = await CreateReservationAsync();

        using (var first = await CorrectAsync(a, new { email = (string?)null }))
        {
            await AssertContactAsync(first, Name, Phone, null);
        }

        using var second = await CorrectAsync(a, new { phone = "   " });

        await AssertContactAsync(second, Name, null, null);
        await AssertScheduleShowsAsync(a, Name, null, null);
    }

    [Fact]
    public async Task R1_E4()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { name = "Jana Nováková", phone = "777 000 111", email = "jana@example.cz" });

        await AssertContactAsync(response, "Jana Nováková", "777 000 111", "jana@example.cz");
        await AssertScheduleShowsAsync(a, "Jana Nováková", "777 000 111", "jana@example.cz");
    }

    // ---- R2 ----

    [Fact]
    public async Task R2_E1()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { name = "   " });

        await AssertValidationAsync(response, "name");
        await AssertScheduleShowsAsync(a, Name, Phone, Email);
    }

    [Fact]
    public async Task R2_E2()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { phone = "volat večer" });

        await AssertValidationAsync(response, "phone");
    }

    [Fact]
    public async Task R2_E3()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { email = "jan.example.cz" });

        await AssertValidationAsync(response, "email");
    }

    [Fact]
    public async Task R2_E4()
    {
        var a = await CreateReservationAsync();

        using (var name100 = await CorrectAsync(a, new { name = new string('a', 100) }))
        {
            Assert.Equal(HttpStatusCode.OK, name100.StatusCode);
        }

        using (var name101 = await CorrectAsync(a, new { name = new string('a', 101) }))
        {
            await AssertValidationAsync(name101, "name");
        }

        using (var phone30 = await CorrectAsync(a, new { phone = new string('7', 30) }))
        {
            Assert.Equal(HttpStatusCode.OK, phone30.StatusCode);
        }

        using var phone31 = await CorrectAsync(a, new { phone = new string('7', 31) });
        await AssertValidationAsync(phone31, "phone");
    }

    [Fact]
    public async Task R2_E5()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { name = "  Jana  ", email = " jana@example.cz " });

        await AssertContactAsync(response, "Jana", Phone, "jana@example.cz");
    }

    // ---- R3 ----

    [Fact]
    public async Task R3_E1()
    {
        var a = await CreateReservationAsync();
        using var stream = await OpenStreamAsync("2026-12-06");
        using var first = await stream.NextSnapshotAsync(TimeSpan.FromSeconds(5));

        using var response = await CorrectAsync(a, new { phone = NewPhone });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var snapshot = await stream.NextSnapshotMatchingAsync(
            s => Find(s, a)?.GetProperty("customer").GetProperty("phone").GetString() == NewPhone,
            TimeSpan.FromSeconds(5));
        Assert.NotNull(snapshot);
    }

    // ---- R4 ----

    [Fact]
    public async Task R4_E1()
    {
        var lane = await CreateLaneAsync();
        var a = await CreateReservationOnAsync(lane, "2026-12-06T18:00:00+01:00", "2026-12-06T20:00:00+01:00");
        await CancelAsync(a);

        using var response = await CorrectAsync(a, new { phone = NewPhone });

        await AssertContactAsync(response, Name, NewPhone, Email);
        using (var schedule = await GetScheduleAsync())
        {
            Assert.Null(Find(schedule, a));
        }

        using var followUp = await fixture.Api.PostAsJsonAsync("/reservations", new
        {
            customer = new { name = Name },
            laneBookings = new[] { new { laneId = lane, start = "2026-12-06T18:00:00+01:00", end = "2026-12-06T20:00:00+01:00" } },
        });
        Assert.Equal(HttpStatusCode.Created, followUp.StatusCode);
    }

    // ---- R5 ----

    [Fact]
    public async Task R5_E1()
    {
        var lane = await CreateLaneAsync();
        var a = await CreateReservationOnAsync(lane, "2026-12-05T17:30:00+01:00", "2026-12-05T19:00:00+01:00");

        using var response = await CorrectAsync(a, new { phone = NewPhone });

        await AssertContactAsync(response, Name, NewPhone, Email);
    }

    // ---- R6 ----

    [Fact]
    public async Task R6_E1()
    {
        using var response = await CorrectRawAsync("00000000-0000-7000-8000-000000000001", """{ "phone": "+420 777 654 321" }""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task R6_E2()
    {
        using var response = await CorrectRawAsync("abc", """{ "phone": "+420 777 654 321" }""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- R7 ----

    [Fact]
    public async Task R7_E1()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { name = "   ", phone = "volat večer", email = "jan.example.cz" });

        await AssertValidationAsync(response, "name", "phone", "email");
        await AssertScheduleShowsAsync(a, Name, Phone, Email);
    }

    [Fact]
    public async Task R7_E2()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { phone = NewPhone, email = "jan.example.cz" });

        await AssertValidationAsync(response, "email");
        await AssertScheduleShowsAsync(a, Name, Phone, Email);
    }

    // ---- R8 ----

    [Fact]
    public async Task R8_E1()
    {
        var a = await CreateReservationAsync();

        using (var nullName = await CorrectAsync(a, new { name = (string?)null }))
        {
            await AssertValidationAsync(nullName, "name");
        }

        using (var emptyName = await CorrectAsync(a, new { name = "" }))
        {
            await AssertValidationAsync(emptyName, "name");
        }

        await AssertScheduleShowsAsync(a, Name, Phone, Email);
    }

    // ---- R9 ----

    [Fact]
    public async Task R9_E1()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { phone = NewPhone, note = "Narozeniny" });

        await AssertValidationAsync(response, "note");
        await AssertScheduleShowsAsync(a, Name, Phone, Email);
    }

    [Fact]
    public async Task R9_E2()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { customer = new { phone = NewPhone } });

        await AssertValidationAsync(response, "customer");
        await AssertScheduleShowsAsync(a, Name, Phone, Email);
    }

    // ---- R10 ----

    [Fact]
    public async Task R10_E1()
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectAsync(a, new { });

        await AssertContactAsync(response, Name, Phone, Email);
        await AssertScheduleShowsAsync(a, Name, Phone, Email);
    }

    // ---- R11 ----

    [Theory]
    [InlineData("""{ "phone": 5 }""")]
    [InlineData("""{ "name": {} }""")]
    public async Task R11_E1(string body)
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectRawAsync(a.ToString(), body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertScheduleShowsAsync(a, Name, Phone, Email);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("")]
    public async Task R11_E2(string body)
    {
        var a = await CreateReservationAsync();

        using var response = await CorrectRawAsync(a.ToString(), body);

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
    private async Task<Guid> CreateReservationAsync() =>
        await CreateReservationOnAsync(await CreateLaneAsync(), "2026-12-06T18:00:00+01:00", "2026-12-06T20:00:00+01:00");

    private async Task<Guid> CreateReservationOnAsync(Guid lane, string start, string end)
    {
        using var response = await fixture.Api.PostAsJsonAsync("/reservations", new
        {
            customer = new { name = Name, phone = Phone, email = Email },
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

    private Task<HttpResponseMessage> CorrectAsync(Guid id, object body) =>
        CorrectRawAsync(id.ToString(), JsonSerializer.Serialize(body));

    private Task<HttpResponseMessage> CorrectRawAsync(string id, string body) =>
        fixture.Api.PatchAsync($"/reservations/{id}/contact-details", new StringContent(body, Encoding.UTF8, "application/json"));

    private static async Task AssertContactAsync(HttpResponseMessage response, string name, string? phone, string? email)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        Assert.Equal((name, phone, email), Contact(json.RootElement));
    }

    private static (string?, string?, string?) Contact(JsonElement element) =>
        (element.GetProperty("name").GetString(), element.GetProperty("phone").GetString(), element.GetProperty("email").GetString());

    private static async Task AssertValidationAsync(HttpResponseMessage response, params string[] keys)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected 400, got {(int)response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        var actual = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(keys.Order().ToArray(), actual);
    }

    private async Task AssertScheduleShowsAsync(Guid id, string name, string? phone, string? email)
    {
        using var schedule = await GetScheduleAsync();
        var reservation = Find(schedule, id);
        Assert.NotNull(reservation);
        Assert.Equal((name, phone, email), Contact(reservation.Value.GetProperty("customer")));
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
