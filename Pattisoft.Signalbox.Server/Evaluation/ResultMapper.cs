using System.Globalization;
using OpenFeature.Constant;
using OpenFeature.Model;
using Signalbox.Evaluation.Results;
using EngineReason = Signalbox.Evaluation.Results.Reason;
using OpenFeatureReason = OpenFeature.Constant.Reason;

namespace Pattisoft.Signalbox.Server.Evaluation;

/// <summary>
/// Maps an engine result to OpenFeature. Reasons use the same names as the API's evaluate endpoint; the variant is the
/// variation's index, because the snapshot carries variation values but not their display names.
/// </summary>
internal static class ResultMapper
{
    public static ResolutionDetails<T> ToDetails<T>(EvalResult result, T defaultValue, JsonValueReader<T> read)
    {
        if (result.Reason == EngineReason.Error)
        {
            return Error(result.FlagKey, defaultValue, ErrorFor(result.ErrorKind));
        }

        if (result.Value is not { } json || !read(json, out var value))
        {
            return Error(result.FlagKey, defaultValue, ErrorType.TypeMismatch);
        }

        return new ResolutionDetails<T>(result.FlagKey, value, ErrorType.None, ReasonName(result.Reason), Variant(result.VariationIndex));
    }

    /// <summary>The caller's default with an error code and reason ERROR.</summary>
    public static ResolutionDetails<T> Error<T>(string flagKey, T defaultValue, ErrorType errorType) =>
        new(flagKey, defaultValue, errorType, OpenFeatureReason.Error);

    private static ErrorType ErrorFor(EvalErrorKind kind) => kind switch
    {
        EvalErrorKind.FlagNotFound => ErrorType.FlagNotFound,
        _ => ErrorType.General,
    };

    private static string ReasonName(EngineReason reason) => reason switch
    {
        EngineReason.Off => "OFF",
        EngineReason.PrerequisiteFailed => "PREREQUISITE_FAILED",
        EngineReason.TargetMatch => "TARGET_MATCH",
        EngineReason.RuleMatch => "RULE_MATCH",
        EngineReason.Fallthrough => "FALLTHROUGH",
        _ => OpenFeatureReason.Error,
    };

    private static string? Variant(int? index) => index?.ToString(CultureInfo.InvariantCulture);
}
