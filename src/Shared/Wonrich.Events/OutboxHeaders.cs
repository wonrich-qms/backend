using System.Text.Json;

namespace Wonrich.Events;

/// <summary>An outbox row's HeadersJson: a JSON object of strings.</summary>
internal static class OutboxHeaders
{
    public static IReadOnlyDictionary<string, string> Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();
        }
        catch (JsonException)
        {
            // The subscribers fall back to the payload for the event ID and type.
            return new Dictionary<string, string>();
        }
    }
}
