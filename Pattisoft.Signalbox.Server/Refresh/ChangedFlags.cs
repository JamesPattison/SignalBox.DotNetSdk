using Signalbox.Evaluation.Model;

namespace Pattisoft.Signalbox.Server.Refresh;

/// <summary>Which flags a new snapshot changed.</summary>
internal static class ChangedFlags
{
    /// <summary>The keys of flags added, removed or with a different version, in ordinal order.</summary>
    public static List<string> Between(FlagSnapshot before, FlagSnapshot after) =>
        before.Flags.Keys.Union(after.Flags.Keys)
            .Where(key => !before.Flags.TryGetValue(key, out var old) || !after.Flags.TryGetValue(key, out var current) || old.Version != current.Version)
            .Order(StringComparer.Ordinal)
            .ToList();
}
