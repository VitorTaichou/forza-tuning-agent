using System.Net;
using System.Net.WebSockets;
using System.Text;
using ForzaTuningAgent.Protocol;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace ForzaTuningAgent.Tests;

public class WebSocketServerTests
{
    private static string LocalHost(RunningAgent agent) => $"127.0.0.1:{agent.WebSocketPort}";

    [Fact]
    public async Task Accepts_the_allowed_origin_and_greets_the_page()
    {
        await using var agent = await RunningAgent.StartAsync();
        using var socket = await agent.ConnectAsync();

        var hello = await RunningAgent.ReceiveAsync(socket);
        var status = await RunningAgent.ReceiveAsync(socket);

        Assert.Equal("hello", hello.GetProperty("type").GetString());
        Assert.Equal(AgentInfo.Version, hello.GetProperty("agentVersion").GetString());
        Assert.Equal(AgentProtocol.Version, hello.GetProperty("protocol").GetInt32());
        Assert.Equal("status", status.GetProperty("type").GetString());
        Assert.False(status.GetProperty("receiving").GetBoolean());
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("http://localhost:5173")]
    [InlineData("http://forza-tuning.vercel.app")]
    [InlineData("https://forza-tuning.vercel.app.evil.example")]
    [InlineData("null")]
    [InlineData(null)]
    public async Task Rejects_a_disallowed_origin_with_403(string? origin)
    {
        await using var agent = await RunningAgent.StartAsync();

        var error = await Assert.ThrowsAsync<WebSocketException>(() => agent.ConnectAsync(origin));

        Assert.Contains("403", error.Message);
        Assert.Equal(403, await agent.HandshakeStatusAsync(origin, LocalHost(agent)));
        Assert.Equal(0, agent.Hub.ClientCount);
    }

    [Fact]
    public async Task Accepts_the_development_origin_only_when_it_is_configured()
    {
        var options = new AgentOptions { AllowedOrigins = [AgentOptions.ProductionOrigin, AgentOptions.DevelopmentOrigin] };
        await using var agent = await RunningAgent.StartAsync(options);

        using var socket = await agent.ConnectAsync(AgentOptions.DevelopmentOrigin);

        Assert.Equal("hello", (await RunningAgent.ReceiveAsync(socket)).GetProperty("type").GetString());
    }

    [Theory]
    [InlineData("localhost:{port}")]
    [InlineData("evil.example:{port}")]
    [InlineData("evil.example")]
    [InlineData("127.0.0.1")]
    [InlineData("127.0.0.1:1")]
    [InlineData("[::1]:{port}")]
    [InlineData("forza-tuning.vercel.app")]
    public async Task Rejects_a_disallowed_host_with_403_even_with_an_allowed_origin(string hostTemplate)
    {
        await using var agent = await RunningAgent.StartAsync();
        var host = hostTemplate.Replace("{port}", agent.WebSocketPort.ToString());

        Assert.Equal(403, await agent.HandshakeStatusAsync(RunningAgent.AllowedOrigin, host));
        Assert.Equal(0, agent.Hub.ClientCount);
    }

    [Fact]
    public async Task The_raw_handshake_succeeds_with_the_allowed_origin_and_host()
    {
        await using var agent = await RunningAgent.StartAsync();

        Assert.Equal(101, await agent.HandshakeStatusAsync(RunningAgent.AllowedOrigin, LocalHost(agent)));
    }

    [Fact]
    public async Task Serves_nothing_over_plain_http()
    {
        await using var agent = await RunningAgent.StartAsync();

        Assert.Equal(403, await agent.HandshakeStatusAsync(null, LocalHost(agent), upgrade: false));
        Assert.Equal(400, await agent.HandshakeStatusAsync(RunningAgent.AllowedOrigin, LocalHost(agent), upgrade: false));
        Assert.Equal(400, await agent.HandshakeStatusAsync(RunningAgent.AllowedOrigin, LocalHost(agent), path: "/other"));
    }

    [Fact]
    public async Task Ignores_whatever_the_page_sends()
    {
        await using var agent = await RunningAgent.StartAsync();
        using var socket = await agent.ConnectAsync();
        await RunningAgent.ReceiveAsync(socket, "status");

        await socket.SendAsync(Encoding.UTF8.GetBytes("""{"type":"command","run":"calc.exe"}"""), WebSocketMessageType.Text, true, default);
        await socket.SendAsync(new byte[5000], WebSocketMessageType.Binary, true, default);
        await socket.SendAsync(Encoding.UTF8.GetBytes("not json"), WebSocketMessageType.Text, true, default);

        // The connection is still open and the only thing that arrives is what the agent decides to send.
        agent.Hub.OnPacket(Fixtures.Parse(Fixtures.FullThrottle));
        var status = await RunningAgent.ReceiveAsync(socket);
        var telemetry = await RunningAgent.ReceiveAsync(socket);

        Assert.True(status.GetProperty("receiving").GetBoolean());
        Assert.Equal("telemetry", telemetry.GetProperty("type").GetString());
        Assert.Equal(WebSocketState.Open, socket.State);
    }

    [Fact]
    public async Task Forgets_the_page_when_it_disconnects()
    {
        await using var agent = await RunningAgent.StartAsync();
        using (var socket = await agent.ConnectAsync())
        {
            await RunningAgent.ReceiveAsync(socket, "status");
            Assert.Equal(1, agent.Hub.ClientCount);
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, default);
        }

        for (var i = 0; i < 100 && agent.Hub.ClientCount > 0; i++)
        {
            await Task.Delay(50);
        }
        Assert.Equal(0, agent.Hub.ClientCount);
    }

    [Fact]
    public async Task Listens_only_on_the_loopback_address()
    {
        await using var agent = await RunningAgent.StartAsync();
        var addresses = agent.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();

        var address = Assert.Single(addresses!.Addresses);
        Assert.Equal(IPAddress.Loopback.ToString(), new Uri(address).Host);
    }
}
