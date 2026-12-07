using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Reservr.Api.Infrastructure;
using Reservr.Domain;

namespace Reservr.Api.Features.Reservations.CorrectReservationContactDetails;

/// <summary>
/// PATCH /reservations/{id}/contact-details: a staff member corrects the name, phone and email
/// of a reservation with JSON Merge Patch semantics (ADR 0007): a missing field is unchanged,
/// <c>null</c> clears a phone or email, a value sets it. Works on any reservation, also a
/// cancelled or started one.
/// </summary>
public sealed class CorrectReservationContactDetails : IEndpoint
{
    public sealed record ContactDetailsResponse(string Name, string? Phone, string? Email);

    // The route accepts only a GUID, so any other id finds no endpoint and gets 404.
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch("/reservations/{id:guid}/contact-details", Handle)
            .WithName(nameof(CorrectReservationContactDetails))
            .WithTags("Reservations");

    public static async Task<Results<Ok<ContactDetailsResponse>, ValidationProblem, ProblemHttpResult>> Handle(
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
                title: "The request is malformed: send a JSON object whose name, phone and email are strings or null.");
        }

        var reservation = await db.Reservations.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (reservation is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "No reservation has this id.");
        }

        var name = reservation.CustomerName;
        var phone = reservation.CustomerPhone;
        var email = reservation.CustomerEmail;
        var errors = new Dictionary<string, string[]>();
        foreach (var (key, value) in fields)
        {
            switch (key)
            {
                case "name":
                    name = value.GetString();
                    if (!Reservation.IsValidCustomerName(Reservation.Normalize(name)))
                    {
                        errors[key] = [$"The customer's name is required, at most {Reservation.MaxCustomerNameLength} characters."];
                    }

                    break;
                case "phone":
                    phone = value.GetString();
                    if (!Reservation.IsValidCustomerPhone(Reservation.Normalize(phone)))
                    {
                        errors[key] = [$"A phone is at most {Reservation.MaxCustomerPhoneLength} characters of digits, spaces and + - ( )."];
                    }

                    break;
                case "email":
                    email = value.GetString();
                    if (!Reservation.IsValidCustomerEmail(Reservation.Normalize(email)))
                    {
                        errors[key] = [$"An email is at most {Reservation.MaxCustomerEmailLength} characters with exactly one @ between two non-empty parts."];
                    }

                    break;
                default:
                    errors[key] = ["Only name, phone and email can be corrected."];
                    break;
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        reservation.CorrectContactDetails(name, phone, email);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(new ContactDetailsResponse(reservation.CustomerName, reservation.CustomerPhone, reservation.CustomerEmail));
    }

    /// <summary>The fields of the JSON object body; a known field must be a string or null.</summary>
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
            if (property.Name is "name" or "phone" or "email"
                && property.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            {
                throw new InvalidOperationException("A value is not a string or null.");
            }

            fields[property.Name] = property.Value.Clone();
        }

        return fields;
    }
}
