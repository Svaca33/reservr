using System.Text.Json;

namespace Reservr.Api.Infrastructure;

/// <summary>Reads the body of a request that must be a JSON object.</summary>
public static class JsonObjectBody
{
    /// <summary>
    /// Parses the body and returns the fields of its JSON object by name. Throws
    /// <see cref="JsonException"/> when the body is no JSON and <see cref="InvalidOperationException"/>
    /// when it is not an object; the caller answers either with 400. The values stay valid after
    /// the call.
    /// </summary>
    public static async Task<Dictionary<string, JsonElement>> ReadFieldsAsync(
        HttpRequest request, CancellationToken cancellationToken)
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
}
