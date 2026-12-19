using System.Text.Json;
using OpenFeature.Model;
using Signalbox.Evaluation.Model;

namespace Pattisoft.Signalbox.Server.Evaluation;

/// <summary>Maps an OpenFeature evaluation context to the engine's: the targeting key becomes the key, the rest become JSON attributes.</summary>
internal static class ContextMapper
{
    private const string TargetingKeyAttribute = "targetingKey";

    /// <summary>The engine context, or null when there is no targeting key to evaluate for.</summary>
    public static EvalContext? ToEvalContext(EvaluationContext? context)
    {
        if (context is null || string.IsNullOrEmpty(context.TargetingKey))
        {
            return null;
        }

        var attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var (name, value) in context.AsDictionary())
        {
            if (name != TargetingKeyAttribute)
            {
                attributes[name] = OpenFeatureJson.ToJson(value);
            }
        }

        return new EvalContext(context.TargetingKey, attributes);
    }
}
