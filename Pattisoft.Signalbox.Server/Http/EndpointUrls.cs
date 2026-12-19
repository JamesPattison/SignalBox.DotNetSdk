namespace Pattisoft.Signalbox.Server.Http;

/// <summary>Builds endpoint URLs under the API's base URL.</summary>
internal static class EndpointUrls
{
    /// <summary>The base URL with a trailing slash, so relative paths append instead of replacing its last segment.</summary>
    public static Uri WithTrailingSlash(Uri baseUrl) =>
        baseUrl.AbsoluteUri.EndsWith('/') ? baseUrl : new Uri(baseUrl.AbsoluteUri + "/");
}
