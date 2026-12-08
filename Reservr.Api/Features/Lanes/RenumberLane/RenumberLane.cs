using System.Buffers;
using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Reservr.Api.Infrastructure;
using Reservr.Domain;

namespace Reservr.Api.Features.Lanes.RenumberLane;

/// <summary>
/// PATCH /lanes/{id}: a staff member changes a lane's number under the rules of creating a lane,
/// with JSON Merge Patch semantics (ADR 0007): a missing number leaves the lane unchanged.
/// Reservations refer to the lane by id, so they show the new number at once.
/// </summary>
public sealed class RenumberLane : IEndpoint
{
    public sealed record LaneResponse(Guid Id, int Number);

    // The route accepts only a GUID, so any other id finds no endpoint and gets 404.
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch("/lanes/{id:guid}", Handle)
            .WithName(nameof(RenumberLane))
            .WithTags("Lanes");

    public static async Task<Results<Ok<LaneResponse>, ValidationProblem, ProblemHttpResult>> Handle(
        Guid id, HttpRequest request, ReservrDbContext db, CancellationToken cancellationToken)
    {
        Dictionary<string, JsonElement> fields;
        try
        {
            fields = await ReadFieldsAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "The request is malformed: send a JSON object.");
        }

        var lane = await db.Lanes.SingleOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (lane is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "No lane has this id.");
        }

        var number = lane.Number;
        var errors = new Dictionary<string, string[]>();
        foreach (var (key, value) in fields)
        {
            if (key != "number")
            {
                errors[key] = ["Only the number of a lane can be changed."];
            }
            else if (!TryReadNumber(value, out number) || !Lane.IsValidNumber(number))
            {
                errors[key] = [$"The lane number must be a whole number from {Lane.MinNumber} to {Lane.MaxNumber}."];
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        lane.Renumber(number);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsNumberAlreadyUsed(ex))
        {
            // The unique index, not a lookup before the update, decides: only the
            // database can refuse a duplicate number sent by concurrent requests.
            var existingLaneId = await db.Lanes
                .AsNoTracking()
                .Where(l => l.Number == number && l.Id != id)
                .Select(l => l.Id)
                .SingleAsync(cancellationToken);
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The lane number is already used.",
                extensions: new Dictionary<string, object?> { ["laneId"] = existingLaneId });
        }

        return TypedResults.Ok(new LaneResponse(lane.Id, lane.Number));
    }

    private static async Task<Dictionary<string, JsonElement>> ReadFieldsAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("The body is not a JSON object.");
        }

        var fields = new Dictionary<string, JsonElement>();
        foreach (var property in document.RootElement.EnumerateObject())
        {
            fields[property.Name] = property.Value.Clone();
        }

        return fields;
    }

    /// <summary>
    /// Reads a whole-number JSON literal: digits with an optional minus sign. A string, null,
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
}
