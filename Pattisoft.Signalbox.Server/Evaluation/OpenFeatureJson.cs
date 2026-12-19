using System.Text.Json;
using OpenFeature.Model;

namespace Pattisoft.Signalbox.Server.Evaluation;

/// <summary>Converts OpenFeature <see cref="Value"/>s to and from JSON with OpenFeature's own converter.</summary>
internal static class OpenFeatureJson
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new ValueJsonConverter() } };

    public static JsonElement ToJson(Value value) => JsonSerializer.SerializeToElement(value, Options);

    public static Value ToValue(JsonElement element) => JsonSerializer.Deserialize<Value>(element, Options) ?? new Value();
}
