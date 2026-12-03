using System.Buffers;
using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Reservr.Api.Infrastructure;
using Reservr.Domain;

namespace Reservr.Api.Features.Lanes.CreateLane;

/// <summary>POST /lanes: a staff member creates a lane by its number.</summary>
public sealed class CreateLane : IEndpoint
{
    /// <summary>
    /// <see cref="Number"/> is read as raw JSON, so that a missing, null or malformed number
    /// gets validation problem details keyed <c>number</c> instead of a binding error.
    /// </summary>
    public sealed record CreateLaneRequest(JsonElement Number);

    public sealed record LaneResponse(Guid Id, int Number);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/lanes", Handle)
            .WithName(nameof(CreateLane))
            .WithTags("Lanes");

    public static async Task<Results<Created<LaneResponse>, ValidationProblem, ProblemHttpResult>> Handle(
        CreateLaneRequest request, ReservrDbContext db, CancellationToken cancellationToken)
    {
        if (!TryReadNumber(request.Number, out var number) || !Lane.IsValidNumber(number))
        {
            return InvalidNumber();
        }

        var lane = new Lane(number);
        db.Lanes.Add(lane);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsNumberAlreadyUsed(ex))
        {
            // The unique index, not a lookup before the insert, decides: only the
            // database can refuse a duplicate number sent by concurrent requests.
            var existingLaneId = await db.Lanes
                .AsNoTracking()
                .Where(l => l.Number == number)
                .Select(l => l.Id)
                .SingleAsync(cancellationToken);
            return NumberAlreadyUsed(existingLaneId);
        }

        return TypedResults.Created($"/lanes/{lane.Id}", new LaneResponse(lane.Id, lane.Number));
    }

    /// <summary>
    /// Reads a whole-number JSON literal: digits with an optional minus sign. A string,
    /// a decimal part (even <c>3.0</c>) or an exponent (<c>1e2</c>) is refused.
    /// </summary>
    private static bool TryReadNumber(JsonElement json, out int number)
    {
        number = 0;
        return json.ValueKind == JsonValueKind.Number
            && !json.GetRawText().AsSpan().TrimStart('-').ContainsAnyExcept(Digits)
            && json.TryGetInt32(out number);
    }

    private static readonly SearchValues<char> Digits = SearchValues.Create("0123456789");

    private static bool IsNumberAlreadyUsed(DbUpdateException ex) =>
        ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: LaneConfiguration.NumberUniqueIndexName,
        };

    private static ProblemHttpResult NumberAlreadyUsed(Guid existingLaneId) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "The lane number is already used.",
            extensions: new Dictionary<string, object?> { ["laneId"] = existingLaneId });

    private static ValidationProblem InvalidNumber() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["number"] = [$"The lane number must be a whole number from {Lane.MinNumber} to {Lane.MaxNumber}."],
        });
}
