namespace Pattisoft.Signalbox.Server.Tests.Fakes;

/// <summary>The Demo Development snapshot captured from the real API (<c>tests/fixtures/sdk-snapshot.json</c>).</summary>
internal static class DemoSnapshot
{
    /// <summary>The snapshot's version when it was captured.</summary>
    public const long Version = 57;

    /// <summary>A boolean flag served 25% true, 75% false by rollout.</summary>
    public const string CheckoutFlagKey = "new-checkout";

    /// <summary>A string flag.</summary>
    public const string BannerFlagKey = "banner-text";

    /// <summary>A demo user in new-checkout's 25% (true), as the API's evaluate endpoint serves.</summary>
    public const string BobUserKey = "user-bob";

    /// <summary>A demo user in new-checkout's 75% (false), as the API's evaluate endpoint serves.</summary>
    public const string AliceUserKey = "user-alice";

    /// <summary>The fixture's bytes, exactly as the API sent them.</summary>
    public static byte[] Bytes { get; } = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "sdk-snapshot.json"));
}
