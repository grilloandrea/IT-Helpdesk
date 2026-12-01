using System.Text.Json;

namespace Helpdesk.Application.Common.Audit;

/// <summary>
/// Serializes the small, non-sensitive metadata object stored with an audit event.
/// Empty values are omitted to keep the trail compact.
/// </summary>
public static class AuditMetadata
{
    public static string? Create(IReadOnlyDictionary<string, string?>? values)
    {
        if (values is null || values.Count == 0)
        {
            return null;
        }

        var filtered = values
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value))
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        return filtered.Count == 0 ? null : JsonSerializer.Serialize(filtered);
    }
}
