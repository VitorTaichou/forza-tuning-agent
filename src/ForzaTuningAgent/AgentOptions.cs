using System.Text.Json;

namespace ForzaTuningAgent;

public sealed class AgentConfigException(string message) : Exception(message);

/// <summary>
/// Agent configuration. The built-in defaults are the production ones; an optional
/// <c>forza-tuning-agent.json</c> next to the executable and the <c>--dev</c> flag change them.
/// </summary>
public sealed record AgentOptions
{
    public const string ProductionOrigin = "https://forza-tuning.vercel.app";
    public const string DevelopmentOrigin = "http://localhost:5173";
    public const string ConfigFileName = "forza-tuning-agent.json";
    public const string DevFlag = "--dev";
    public const int DefaultUdpPort = 9999;
    public const int DefaultWebSocketPort = 9998;

    // The game itself uses ports in this range.
    private const int ReservedPortsFrom = 5200;
    private const int ReservedPortsTo = 5300;

    /// <summary>UDP port for the game's Data Out. 0 picks a free port (tests only).</summary>
    public int UdpPort { get; init; } = DefaultUdpPort;

    /// <summary>
    /// WebSocket port. The site only connects to the default; another port is for development,
    /// to run a second agent next to an installed one. 0 picks a free port (tests only).
    /// </summary>
    public int WebSocketPort { get; init; } = DefaultWebSocketPort;

    /// <summary>Exact origins allowed to open the WebSocket.</summary>
    public IReadOnlyList<string> AllowedOrigins { get; init; } = [ProductionOrigin];

    /// <summary>Ask GitHub for the latest release, to tell the site when the agent is outdated.</summary>
    public bool CheckForUpdates { get; init; } = true;

    public static AgentOptions Load(string[] args, string baseDirectory)
    {
        var options = new AgentOptions();
        var path = Path.Combine(baseDirectory, ConfigFileName);
        if (File.Exists(path))
        {
            options = FromJson(File.ReadAllText(path));
        }
        if (args.Contains(DevFlag) && !options.AllowedOrigins.Contains(DevelopmentOrigin))
        {
            options = options with { AllowedOrigins = [.. options.AllowedOrigins, DevelopmentOrigin] };
        }
        return options;
    }

    public static AgentOptions FromJson(string json)
    {
        JsonElement root;
        try
        {
            root = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip }).RootElement;
        }
        catch (JsonException error)
        {
            throw new AgentConfigException($"{ConfigFileName} is not valid JSON: {error.Message}");
        }
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new AgentConfigException($"{ConfigFileName} must contain a JSON object.");
        }

        var options = new AgentOptions();
        foreach (var property in root.EnumerateObject())
        {
            options = property.Name switch
            {
                "udpPort" => options with { UdpPort = ReadPort(property) },
                "webSocketPort" => options with { WebSocketPort = ReadPort(property) },
                "allowedOrigins" => options with { AllowedOrigins = ReadOrigins(property.Value) },
                "checkForUpdates" => options with { CheckForUpdates = ReadBoolean(property) },
                _ => throw new AgentConfigException($"{ConfigFileName}: unknown setting \"{property.Name}\"."),
            };
        }
        if (options.UdpPort == options.WebSocketPort)
        {
            throw new AgentConfigException($"udpPort must not be {options.WebSocketPort}: it is the WebSocket port.");
        }
        return options;
    }

    private static int ReadPort(JsonProperty property)
    {
        var name = property.Name;
        if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetInt32(out var port) || port is < 1 or > 65535)
        {
            throw new AgentConfigException($"{name} must be a port number between 1 and 65535.");
        }
        if (port is >= ReservedPortsFrom and <= ReservedPortsTo)
        {
            throw new AgentConfigException($"{name} must not be between {ReservedPortsFrom} and {ReservedPortsTo}: the game uses those ports.");
        }
        return port;
    }

    private static bool ReadBoolean(JsonProperty property) => property.Value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw new AgentConfigException($"{property.Name} must be true or false."),
    };

    private static IReadOnlyList<string> ReadOrigins(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new AgentConfigException("allowedOrigins must be a list of origins.");
        }
        var origins = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            var origin = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
            if (origin is null || !OriginValidator.IsWellFormedOrigin(origin))
            {
                throw new AgentConfigException(
                    $"allowedOrigins: \"{item}\" is not an origin. Use the form https://example.com, with no path and no wildcard.");
            }
            origins.Add(origin);
        }
        return origins;
    }
}
