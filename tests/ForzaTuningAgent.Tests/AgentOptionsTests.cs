namespace ForzaTuningAgent.Tests;

public class AgentOptionsTests
{
    private static string DirectoryWith(string? config)
    {
        var directory = Directory.CreateTempSubdirectory("agent-tests-").FullName;
        if (config is not null)
        {
            File.WriteAllText(Path.Combine(directory, AgentOptions.ConfigFileName), config);
        }
        return directory;
    }

    [Fact]
    public void Defaults_are_the_production_ones()
    {
        var options = AgentOptions.Load([], DirectoryWith(null));

        Assert.Equal(9999, options.UdpPort);
        Assert.Equal(9998, options.WebSocketPort);
        Assert.Equal(["https://forza-tuning.vercel.app"], options.AllowedOrigins);
        Assert.True(options.CheckForUpdates);
    }

    [Fact]
    public void The_dev_flag_adds_the_local_site()
    {
        var options = AgentOptions.Load(["--dev"], DirectoryWith(null));

        Assert.Equal(["https://forza-tuning.vercel.app", "http://localhost:5173"], options.AllowedOrigins);
    }

    [Fact]
    public void The_origin_list_comes_from_the_config_file()
    {
        var options = AgentOptions.Load(
            [],
            DirectoryWith("""{ "allowedOrigins": ["https://example.com", "http://localhost:4173"], "udpPort": 9997, "checkForUpdates": false }"""));

        Assert.Equal(["https://example.com", "http://localhost:4173"], options.AllowedOrigins);
        Assert.Equal(9997, options.UdpPort);
        Assert.False(options.CheckForUpdates);
    }

    [Fact]
    public void The_WebSocket_port_can_be_changed_for_development()
    {
        var options = AgentOptions.Load([], DirectoryWith("""{ "udpPort": 9997, "webSocketPort": 9996 }"""));

        Assert.Equal(9997, options.UdpPort);
        Assert.Equal(9996, options.WebSocketPort);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{ "allowedOrigins": "https://example.com" }""")]
    [InlineData("""{ "allowedOrigins": ["*"] }""")]
    [InlineData("""{ "allowedOrigins": ["https://*.vercel.app"] }""")]
    [InlineData("""{ "allowedOrigins": ["https://example.com/"] }""")]
    [InlineData("""{ "allowedOrigins": ["https://example.com/path"] }""")]
    [InlineData("""{ "allowedOrigins": ["example.com"] }""")]
    [InlineData("""{ "allowedOrigins": ["ftp://example.com"] }""")]
    [InlineData("""{ "allowedOrigins": [42] }""")]
    [InlineData("""{ "udpPort": 0 }""")]
    [InlineData("""{ "udpPort": 70000 }""")]
    [InlineData("""{ "udpPort": "9999" }""")]
    [InlineData("""{ "udpPort": 5200 }""")]
    [InlineData("""{ "udpPort": 5250 }""")]
    [InlineData("""{ "udpPort": 5300 }""")]
    [InlineData("""{ "udpPort": 9998 }""")]
    [InlineData("""{ "webSocketPort": 0 }""")]
    [InlineData("""{ "webSocketPort": 70000 }""")]
    [InlineData("""{ "webSocketPort": "9998" }""")]
    [InlineData("""{ "webSocketPort": 5250 }""")]
    [InlineData("""{ "webSocketPort": 9999 }""")]
    [InlineData("""{ "webSocketPort": 9997, "udpPort": 9997 }""")]
    [InlineData("""{ "udpPort": 9997, "webSocketPort": 9997 }""")]
    [InlineData("""{ "checkForUpdates": "no" }""")]
    [InlineData("""{ "bindAddress": "0.0.0.0" }""")]
    public void Rejects_an_invalid_config_file(string config)
    {
        Assert.Throws<AgentConfigException>(() => AgentOptions.Load([], DirectoryWith(config)));
    }
}
