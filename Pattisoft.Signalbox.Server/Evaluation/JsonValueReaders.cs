using System.Text.Json;
using OpenFeature.Model;

namespace Pattisoft.Signalbox.Server.Evaluation;

/// <summary>The readers for each OpenFeature flag type. A number must be finite; an integer must fit an <see cref="int"/>.</summary>
internal static class JsonValueReaders
{
    public static bool Boolean(JsonElement json, out bool value)
    {
        value = json.ValueKind == JsonValueKind.True;
        return json.ValueKind is JsonValueKind.True or JsonValueKind.False;
    }

    public static bool String(JsonElement json, out string value)
    {
        value = json.ValueKind == JsonValueKind.String ? json.GetString()! : string.Empty;
        return json.ValueKind == JsonValueKind.String;
    }

    public static bool Integer(JsonElement json, out int value)
    {
        value = 0;
        return json.ValueKind == JsonValueKind.Number && json.TryGetInt32(out value);
    }

    public static bool Double(JsonElement json, out double value)
    {
        value = 0;
        return json.ValueKind == JsonValueKind.Number && json.TryGetDouble(out value) && double.IsFinite(value);
    }

    public static bool Structure(JsonElement json, out Value value)
    {
        value = OpenFeatureJson.ToValue(json);
        return true;
    }
}
