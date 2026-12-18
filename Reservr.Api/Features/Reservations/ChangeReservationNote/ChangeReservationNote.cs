using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Reservr.Api.Infrastructure;
using Reservr.Domain;

namespace Reservr.Api.Features.Reservations.ChangeReservationNote;

/// <summary>
/// PATCH /reservations/{id}/note: a staff member sets, replaces or clears the note of a
/// reservation with JSON Merge Patch semantics (ADR 0007): a missing <c>note</c> is unchanged,
/// <c>null</c> or blank clears it, text sets it. Works on any reservation, also a cancelled or
/// started one.
/// </summary>
public sealed class ChangeReservationNote : IEndpoint
{
    public sealed record NoteResponse(string? Note);

    // The route accepts only a GUID, so any other id finds no endpoint and gets 404.
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch("/reservations/{id:guid}/note", Handle)
            .WithName(nameof(ChangeReservationNote))
            .WithTags("Reservations");

    public static async Task<Results<Ok<NoteResponse>, ValidationProblem, ProblemHttpResult>> Handle(
        Guid id, HttpRequest request, ReservrDbContext db, CancellationToken cancellationToken)
    {
        Dictionary<string, JsonElement> fields;
        try
        {
            fields = await JsonObjectBody.ReadFieldsAsync(request, cancellationToken);
            if (fields.TryGetValue("note", out var sent) && sent.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            {
                throw new InvalidOperationException("The note is not a string or null.");
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "The request is malformed: send a JSON object whose note is a string or null.");
        }

        var reservation = await db.Reservations.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (reservation is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "No reservation has this id.");
        }

        var note = reservation.Note;
        var errors = new Dictionary<string, string[]>();
        foreach (var (key, value) in fields)
        {
            if (key == "note")
            {
                note = value.GetString();
                if (!Reservation.IsValidNote(Reservation.Normalize(note)))
                {
                    errors[key] = [$"A note is at most {Reservation.MaxNoteLength} characters."];
                }
            }
            else
            {
                errors[key] = ["Only note can be changed."];
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        reservation.ChangeNote(note);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(new NoteResponse(reservation.Note));
    }
}
