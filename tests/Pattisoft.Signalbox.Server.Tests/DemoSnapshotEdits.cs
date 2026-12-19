using System.Text.Json.Nodes;
using Pattisoft.Signalbox.Server.Tests.Fakes;

namespace Pattisoft.Signalbox.Server.Tests;

/// <summary>Variants of the Demo snapshot, as the API would serve them after a change.</summary>
internal static class DemoSnapshotEdits
{
    /// <summary>The snapshot version after the change.</summary>
    public const long ChangedVersion = DemoSnapshot.Version + 1;

    /// <summary>new-checkout switched off (its version bumped) and beta-dashboard deleted.</summary>
    public static byte[] CheckoutOffAndDashboardDeleted()
    {
        var root = JsonNode.Parse(DemoSnapshot.Bytes)!.AsObject();
        root["version"] = ChangedVersion;
        var flags = root["flags"]!.AsObject();
        var checkout = flags[DemoSnapshot.CheckoutFlagKey]!.AsObject();
        checkout["on"] = false;
        checkout["version"] = checkout["version"]!.GetValue<long>() + 1;
        flags.Remove("beta-dashboard");
        return System.Text.Encoding.UTF8.GetBytes(root.ToJsonString());
    }
}
