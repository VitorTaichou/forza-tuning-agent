namespace ForzaTuningAgent.Tests;

public class OriginValidatorTests
{
    private const int Port = 9998;
    private const string Host = "127.0.0.1:9998";

    private static readonly OriginValidator Production = new(new AgentOptions().AllowedOrigins);

    private static readonly OriginValidator Development =
        new(AgentOptions.Load([AgentOptions.DevFlag], NoConfigDirectory()).AllowedOrigins);

    private static string NoConfigDirectory() => Directory.CreateTempSubdirectory("agent-tests-").FullName;

    [Fact]
    public void Accepts_the_production_site()
    {
        Assert.True(Production.IsAllowed("https://forza-tuning.vercel.app", Host, Port));
    }

    [Fact]
    public void Rejects_the_development_origin_by_default()
    {
        Assert.False(Production.IsAllowed("http://localhost:5173", Host, Port));
    }

    [Fact]
    public void Accepts_the_development_origin_only_with_the_dev_flag()
    {
        Assert.True(Development.IsAllowed("http://localhost:5173", Host, Port));
        Assert.True(Development.IsAllowed("https://forza-tuning.vercel.app", Host, Port));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("*")]
    [InlineData("https://evil.example")]
    [InlineData("http://forza-tuning.vercel.app")]
    [InlineData("https://forza-tuning.vercel.app:8443")]
    [InlineData("https://forza-tuning.vercel.app/")]
    [InlineData("https://forza-tuning.vercel.app.evil.example")]
    [InlineData("https://evil.example/?https://forza-tuning.vercel.app")]
    [InlineData("https://sub.forza-tuning.vercel.app")]
    [InlineData("https://FORZA-TUNING.vercel.app")]
    [InlineData("https://forza-tuning-evil.vercel.app")]
    [InlineData("http://localhost:5173")]
    [InlineData("http://127.0.0.1:9998")]
    [InlineData("file://")]
    public void Rejects_any_other_origin(string? origin)
    {
        Assert.False(Production.IsAllowed(origin, Host, Port));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("127.0.0.1")]
    [InlineData("127.0.0.1:9999")]
    [InlineData("localhost:9998")]
    [InlineData("[::1]:9998")]
    [InlineData("0.0.0.0:9998")]
    [InlineData("192.168.0.10:9998")]
    [InlineData("evil.example:9998")]
    [InlineData("forza-tuning.vercel.app")]
    [InlineData("127.0.0.1:9998.evil.example")]
    public void Rejects_any_other_host_even_with_an_allowed_origin(string? host)
    {
        Assert.False(Production.IsAllowed("https://forza-tuning.vercel.app", host, Port));
    }

    [Fact]
    public void The_expected_host_follows_the_port_actually_bound()
    {
        Assert.True(Production.IsAllowed("https://forza-tuning.vercel.app", "127.0.0.1:50123", 50123));
        Assert.False(Production.IsAllowed("https://forza-tuning.vercel.app", Host, 50123));
    }
}
