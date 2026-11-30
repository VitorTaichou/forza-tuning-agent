using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ForzaTuningAgent;

/// <summary>
/// Asks GitHub which is the latest release, so that the site can tell the user when the agent is
/// outdated. It only reads a version number: the agent never downloads or installs anything.
/// </summary>
public sealed partial class VersionChecker(HttpClient http, ILogger<VersionChecker> logger)
{
    public const string LatestReleaseUrl = "https://api.github.com/repos/VitorTaichou/forza-tuning-agent/releases/latest";

    public static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    private const int MaxResponseBytes = 1024 * 1024;

    private volatile string? _latest;

    /// <summary>The latest released version, e.g. "0.2.0"; null while unknown.</summary>
    public string? Latest => _latest;

    public static HttpClient CreateClient(HttpMessageHandler? handler = null) =>
        new(handler ?? new SocketsHttpHandler())
        {
            Timeout = RequestTimeout,
            MaxResponseContentBufferSize = MaxResponseBytes,
        };

    /// <summary>Never throws for a network or content problem: the previous answer is kept.</summary>
    public async Task CheckAsync(CancellationToken stop)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("forza-tuning-agent", AgentInfo.Version));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = await http.SendAsync(request, stop);
            if (!response.IsSuccessStatusCode)
            {
                // 404 while no release has been published yet.
                logger.LogInformation("Latest version unknown: GitHub answered {Status}.", (int)response.StatusCode);
                return;
            }
            var version = ParseLatestRelease(await response.Content.ReadAsStringAsync(stop));
            if (version is null)
            {
                logger.LogInformation("Latest version unknown: unexpected answer from GitHub.");
                return;
            }
            _latest = version;
            logger.LogInformation("Latest released version: {Version}.", version);
        }
        catch (Exception error) when (error is HttpRequestException or IOException
            || (error is OperationCanceledException && !stop.IsCancellationRequested))
        {
            logger.LogInformation("Latest version unknown: {Reason}", error.Message);
        }
    }

    /// <summary>Extracts "1.2.3" from the release JSON, whose tag is "v1.2.3". Null for anything else.</summary>
    public static string? ParseLatestRelease(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("tag_name", out var tag)
                || tag.ValueKind != JsonValueKind.String)
            {
                return null;
            }
            var match = ReleaseTag().Match(tag.GetString()!);
            return match.Success ? match.Groups[1].Value : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"^v?(\d{1,5}\.\d{1,5}\.\d{1,5})$", RegexOptions.CultureInvariant)]
    private static partial Regex ReleaseTag();
}
