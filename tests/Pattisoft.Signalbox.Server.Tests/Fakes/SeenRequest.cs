namespace Pattisoft.Signalbox.Server.Tests.Fakes;

/// <summary>A request as the fake API saw it.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The path, such as <c>/sdk/v1/snapshot</c>.</param>
/// <param name="ServerKey">The <c>X-Server-Key</c> header, if any.</param>
/// <param name="IfNoneMatch">The <c>If-None-Match</c> header, if any.</param>
/// <param name="HasOrigin">Whether an <c>Origin</c> header was sent.</param>
internal sealed record SeenRequest(string Method, string Path, string? ServerKey, string? IfNoneMatch, bool HasOrigin)
{
    public static SeenRequest From(HttpRequestMessage request) => new(
        request.Method.Method,
        request.RequestUri!.AbsolutePath,
        request.Headers.TryGetValues("X-Server-Key", out var keys) ? keys.Single() : null,
        request.Headers.IfNoneMatch.Count > 0 ? request.Headers.IfNoneMatch.ToString() : null,
        request.Headers.Contains("Origin"));
}
