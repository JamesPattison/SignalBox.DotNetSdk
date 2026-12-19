using System.Text.Json;

namespace Pattisoft.Signalbox.Server.Tests.Fakes;

/// <summary>A usage report as the fake API saw it: the server key and each (flag, variation, count).</summary>
internal sealed record UsageReport(string? ServerKey, IReadOnlyList<(string Key, int? Variation, long Count)> Flags)
{
    public static UsageReport From(HttpRequestMessage request, string body)
    {
        using var json = JsonDocument.Parse(body);
        var flags = json.RootElement.GetProperty("flags").EnumerateArray()
            .Select(entry => (
                entry.GetProperty("key").GetString()!,
                entry.GetProperty("variation").ValueKind == JsonValueKind.Null ? (int?)null : entry.GetProperty("variation").GetInt32(),
                entry.GetProperty("count").GetInt64()))
            .ToList();
        return new UsageReport(request.Headers.TryGetValues("X-Server-Key", out var keys) ? keys.Single() : null, flags);
    }
}
