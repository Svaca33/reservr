using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0004: Day schedule. Now is 2026-12-05 17:30 Europe/Prague; unless a test says
/// otherwise, times are Europe/Prague local times on 2026-12-06 (UTC+01:00) and every
/// reservation is for "Jan Novák" with no phone, email or note. The tests share one
/// database, so a day schedule is only checked for the lanes and reservations a test created.
/// </summary>
[Collection(ReservationAcceptanceCollection.Name)]
public sealed class DayScheduleTests(ReservationAppFixture fixture)
{
    private static readonly TimeSpan StreamTimeout = TimeSpan.FromSeconds(5);

    // ---- R1 ----

    [Fact]
    public async Task R1_E1()
    {
        var number1 = fixture.NextLaneNumber();
        var number2 = fixture.NextLaneNumber();
        var number3 = fixture.NextLaneNumber();
        var lane3 = await CreateLaneAsync(number3);
        var lane1 = await CreateLaneAsync(number1);
        var lane2 = await CreateLaneAsync(number2);

        using var schedule = await GetScheduleAsync("2026-12-06");

        var lanes = schedule.RootElement.GetProperty("lanes").EnumerateArray()
            .Select(l => (Id: l.GetProperty("id").GetGuid(), Number: l.GetProperty("number").GetInt32()))
            .ToArray();
        Assert.Equal(
            [(lane1, number1), (lane2, number2), (lane3, number3)],
            lanes.Where(l => new[] { lane1, lane2, lane3 }.Contains(l.Id)).ToArray());
    }

    // ---- R2 ----

    [Fact]
    public async Task R2_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        await CancelAsync(a);

        using var schedule = await GetScheduleAsync("2026-12-06");

        Assert.DoesNotContain(a, ReservationIds(schedule));
    }

    [Fact]
    public async Task R2_E2()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        await CancelAsync(a);
        var b = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var schedule = await GetScheduleAsync("2026-12-06");

        var ids = ReservationIds(schedule);
        Assert.Contains(b, ids);
        Assert.DoesNotContain(a, ids);
    }

    // ---- R3 ----

    [Fact]
    public async Task R3_E1()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        var a = await CreateReservationWithAsync(
            new
            {
                customer = new { name = "Jan Novák", phone = "+420 777 123 456", email = "jan@example.cz" },
                note = "Narozeniny",
                laneBookings = new[] { Booking(lane1, "18:00", "20:00"), Booking(lane2, "18:00", "20:00") },
            });

        using var schedule = await GetScheduleAsync("2026-12-06");

        var reservation = FindReservation(schedule, a);
        Assert.Equal("Jan Novák", reservation.GetProperty("customer").GetProperty("name").GetString());
        Assert.Equal("+420 777 123 456", reservation.GetProperty("customer").GetProperty("phone").GetString());
        Assert.Equal("jan@example.cz", reservation.GetProperty("customer").GetProperty("email").GetString());
        Assert.Equal("Narozeniny", reservation.GetProperty("note").GetString());
        Assert.Equal(
            [(lane1, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z"), (lane2, "2026-12-06T17:00:00Z", "2026-12-06T19:00:00Z")],
            LaneBookings(reservation));
    }

    [Fact]
    public async Task R3_E2()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var schedule = await GetScheduleAsync("2026-12-06");

        var reservation = FindReservation(schedule, a);
        Assert.Equal(JsonValueKind.Null, reservation.GetProperty("customer").GetProperty("phone").ValueKind);
        Assert.Equal(JsonValueKind.Null, reservation.GetProperty("customer").GetProperty("email").ValueKind);
        Assert.Equal(JsonValueKind.Null, reservation.GetProperty("note").ValueKind);
    }

    // ---- R4 ----

    [Fact]
    public async Task R4_E1()
    {
        using var schedule = await GetScheduleAsync("2026-12-04");

        Assert.Equal(0, schedule.RootElement.GetProperty("reservations").GetArrayLength());
    }

    [Fact]
    public async Task R4_E2()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00", date: "2030-06-15", offset: "+02:00"));

        using var schedule = await GetScheduleAsync("2030-06-15");

        Assert.Contains(a, ReservationIds(schedule));
    }

    // ---- R5 ----

    [Fact]
    public async Task R5_E1()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        Assert.False(await IsOnDayAsync("2026-12-05", a));
        Assert.True(await IsOnDayAsync("2026-12-06", a));
        Assert.False(await IsOnDayAsync("2026-12-07", a));
    }

    [Fact]
    public async Task R5_E2()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "00:00", "01:00"));

        Assert.False(await IsOnDayAsync("2026-12-05", a));
        Assert.True(await IsOnDayAsync("2026-12-06", a));
    }

    [Fact]
    public async Task R5_E3()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "23:00", "00:00", endDate: "2026-12-07"));

        Assert.True(await IsOnDayAsync("2026-12-06", a));
        Assert.False(await IsOnDayAsync("2026-12-07", a));
    }

    [Fact]
    public async Task R5_E4()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "23:00", "01:00", endDate: "2026-12-07"));

        foreach (var day in new[] { "2026-12-06", "2026-12-07" })
        {
            using var schedule = await GetScheduleAsync(day);
            Assert.Equal(
                [(lane1, "2026-12-06T22:00:00Z", "2026-12-07T00:00:00Z")],
                LaneBookings(FindReservation(schedule, a)));
        }
    }

    [Fact]
    public async Task R5_E5()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "06:00", "07:30"));

        Assert.True(await IsOnDayAsync("2026-12-06", a));
    }

    [Fact]
    public async Task R5_E6()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "00:00", "01:00", date: "2027-06-15", offset: "+02:00"));

        Assert.False(await IsOnDayAsync("2027-06-14", a));
        using var schedule = await GetScheduleAsync("2027-06-15");
        Assert.Equal(
            [(lane1, "2027-06-14T22:00:00Z", "2027-06-14T23:00:00Z")],
            LaneBookings(FindReservation(schedule, a)));
    }

    [Fact]
    public async Task R5_E7()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        var a = await CreateReservationAsync(
            Booking(lane1, "22:00", "24:00"),
            Booking(lane2, "23:00", "01:00", endDate: "2026-12-07"));

        using var schedule = await GetScheduleAsync("2026-12-07");

        Assert.Equal(
            [(lane1, "2026-12-06T21:00:00Z", "2026-12-06T23:00:00Z"), (lane2, "2026-12-06T22:00:00Z", "2026-12-07T00:00:00Z")],
            LaneBookings(FindReservation(schedule, a)));
    }

    // ---- R6 ----

    [Fact]
    public async Task R6_E1()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "19:00", "21:00"));
        var b = await CreateReservationAsync(Booking(lane2, "18:00", "20:00"));
        var c = await CreateReservationAsync(Booking(lane1, "18:00", "19:00"));

        using var schedule = await GetScheduleAsync("2026-12-06");

        Assert.Equal([c, b, a], ReservationIds(schedule).Where(id => id == a || id == b || id == c).ToArray());
    }

    [Fact]
    public async Task R6_E2()
    {
        var lane1 = await CreateLaneAsync();
        var lane2 = await CreateLaneAsync();
        var lane3 = await CreateLaneAsync();
        var a = await CreateReservationAsync(
            Booking(lane1, "18:30", "20:00"),
            Booking(lane3, "18:00", "20:00"),
            Booking(lane2, "18:00", "20:00"));

        using var schedule = await GetScheduleAsync("2026-12-06");

        Assert.Equal(
            [lane2, lane3, lane1],
            LaneBookings(FindReservation(schedule, a)).Select(b => b.LaneId).ToArray());
    }

    // ---- R7 ----

    [Fact]
    public async Task R7_E1()
    {
        using var schedule = await GetScheduleAsync("2026-12-06");

        Assert.Equal("2026-12-06", schedule.RootElement.GetProperty("date").GetString());
        Assert.Equal("2026-12-06T07:00:00Z", schedule.RootElement.GetProperty("opensAt").GetString());
        Assert.Equal("2026-12-06T23:00:00Z", schedule.RootElement.GetProperty("closesAt").GetString());
    }

    [Fact]
    public async Task R7_E2()
    {
        using var schedule = await GetScheduleAsync("2027-06-15");

        Assert.Equal("2027-06-15T06:00:00Z", schedule.RootElement.GetProperty("opensAt").GetString());
        Assert.Equal("2027-06-15T22:00:00Z", schedule.RootElement.GetProperty("closesAt").GetString());
    }

    // ---- R8 ----

    [Fact]
    public async Task R8_E1()
    {
        using var stream = await OpenStreamAsync("2026-12-06");

        using var first = await stream.NextSnapshotAsync(StreamTimeout);

        using var oneOff = await GetScheduleAsync("2026-12-06");
        Assert.Equal(oneOff.RootElement.GetProperty("date").GetString(), first.RootElement.GetProperty("date").GetString());
        Assert.Equal(oneOff.RootElement.GetProperty("opensAt").GetString(), first.RootElement.GetProperty("opensAt").GetString());
        Assert.Equal(oneOff.RootElement.GetProperty("closesAt").GetString(), first.RootElement.GetProperty("closesAt").GetString());
        Assert.Equal(JsonValueKind.Array, first.RootElement.GetProperty("lanes").ValueKind);
        Assert.Equal(JsonValueKind.Array, first.RootElement.GetProperty("reservations").ValueKind);
    }

    [Fact]
    public async Task R8_E2()
    {
        var lane1 = await CreateLaneAsync();
        using var stream = await OpenStreamAsync("2026-12-06");
        using var first = await stream.NextSnapshotAsync(StreamTimeout);

        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));

        using var snapshot = await stream.NextSnapshotMatchingAsync(
            s => ReservationIds(s).Contains(a), StreamTimeout);
        Assert.NotNull(snapshot);
    }

    [Fact]
    public async Task R8_E3()
    {
        var lane1 = await CreateLaneAsync();
        var a = await CreateReservationAsync(Booking(lane1, "18:00", "20:00"));
        using var stream = await OpenStreamAsync("2026-12-06");
        using var first = await stream.NextSnapshotAsync(StreamTimeout);
        Assert.Contains(a, ReservationIds(first));

        await CancelAsync(a);

        using var snapshot = await stream.NextSnapshotMatchingAsync(
            s => !ReservationIds(s).Contains(a), StreamTimeout);
        Assert.NotNull(snapshot);
    }

    [Fact]
    public async Task R8_E4()
    {
        using var stream = await OpenStreamAsync("2026-12-06");
        using var first = await stream.NextSnapshotAsync(StreamTimeout);

        var number = fixture.NextLaneNumber();
        var lane1 = await CreateLaneAsync(number);

        using var snapshot = await stream.NextSnapshotMatchingAsync(
            s => s.RootElement.GetProperty("lanes").EnumerateArray().Any(l => l.GetProperty("id").GetGuid() == lane1),
            StreamTimeout);
        Assert.NotNull(snapshot);
    }

    // ---- R9 ----

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("abc")]
    public async Task R9(string date)
    {
        using var response = await fixture.Api.GetAsync($"/day-schedules/{date}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        using var streamRequest = new HttpRequestMessage(HttpMethod.Get, $"/day-schedules/{date}");
        streamRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var streamResponse = await fixture.Api.SendAsync(streamRequest, HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.NotFound, streamResponse.StatusCode);
    }

    // ---- Helpers ----

    private static object Booking(
        Guid laneId, string start, string end, string date = "2026-12-06", string? endDate = null, string offset = "+01:00") =>
        new
        {
            laneId,
            start = $"{date}T{start}:00{offset}",
            end = end == "24:00"
                ? $"{DateOnly.Parse(date).AddDays(1):yyyy-MM-dd}T00:00:00{offset}"
                : $"{endDate ?? date}T{end}:00{offset}",
        };

    private Task<Guid> CreateLaneAsync() => CreateLaneAsync(fixture.NextLaneNumber());

    private async Task<Guid> CreateLaneAsync(int number)
    {
        using var response = await fixture.Api.PostAsJsonAsync("/lanes", new { number });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var lane = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return lane.RootElement.GetProperty("id").GetGuid();
    }

    private Task<Guid> CreateReservationAsync(params object[] laneBookings) =>
        CreateReservationWithAsync(new { customer = new { name = "Jan Novák" }, laneBookings });

    private async Task<Guid> CreateReservationWithAsync(object request)
    {
        using var response = await fixture.Api.PostAsJsonAsync("/reservations", request);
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

    private async Task<JsonDocument> GetScheduleAsync(string date)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/day-schedules/{date}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await fixture.Api.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body);
    }

    private async Task<bool> IsOnDayAsync(string date, Guid reservationId)
    {
        using var schedule = await GetScheduleAsync(date);
        return ReservationIds(schedule).Contains(reservationId);
    }

    private static Guid[] ReservationIds(JsonDocument schedule) =>
        schedule.RootElement.GetProperty("reservations").EnumerateArray().Select(r => r.GetProperty("id").GetGuid()).ToArray();

    private static JsonElement FindReservation(JsonDocument schedule, Guid id) =>
        schedule.RootElement.GetProperty("reservations").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == id);

    private static (Guid LaneId, string Start, string End)[] LaneBookings(JsonElement reservation) =>
        reservation.GetProperty("laneBookings").EnumerateArray()
            .Select(b => (b.GetProperty("laneId").GetGuid(), b.GetProperty("start").GetString()!, b.GetProperty("end").GetString()!))
            .ToArray();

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

        /// <summary>The first snapshot that satisfies <paramref name="predicate"/>, within <paramref name="timeout"/> in all.</summary>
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
