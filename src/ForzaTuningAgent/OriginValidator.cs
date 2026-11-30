namespace ForzaTuningAgent;

/// <summary>
/// Decides whether a WebSocket handshake may proceed. Two independent checks:
/// <list type="bullet">
/// <item><c>Origin</c> must be exactly one of the configured origins, so that no other site
/// open in the browser can read the telemetry.</item>
/// <item><c>Host</c> must be the loopback address and port the agent listens on, so that a
/// DNS name pointed at 127.0.0.1 (DNS rebinding) is refused.</item>
/// </list>
/// </summary>
public sealed class OriginValidator(IEnumerable<string> allowedOrigins)
{
    private readonly HashSet<string> _allowedOrigins = new(allowedOrigins, StringComparer.Ordinal);

    public bool IsAllowed(string? origin, string? host, int localPort) =>
        IsAllowedOrigin(origin) && IsAllowedHost(host, localPort);

    /// <summary>Browsers serialize the origin in lower case with no trailing slash; anything else is refused.</summary>
    public bool IsAllowedOrigin(string? origin) => origin is not null && _allowedOrigins.Contains(origin);

    public static bool IsAllowedHost(string? host, int localPort) =>
        string.Equals(host, $"127.0.0.1:{localPort}", StringComparison.Ordinal);

    /// <summary>True for <c>scheme://host[:port]</c> with http or https, exactly as a browser would send it.</summary>
    public static bool IsWellFormedOrigin(string origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
        {
            return false;
        }
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }
        var canonical = uri.IsDefaultPort ? $"{uri.Scheme}://{uri.IdnHost}" : $"{uri.Scheme}://{uri.IdnHost}:{uri.Port}";
        return string.Equals(origin, canonical, StringComparison.Ordinal);
    }
}
