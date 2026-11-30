using System.Net;
using System.Net.Sockets;
using ForzaTuningAgent.Telemetry;
using Microsoft.Extensions.DependencyInjection;

namespace ForzaTuningAgent.Tests;

/// <summary>The whole path: a datagram on the UDP port comes out as JSON on the WebSocket.</summary>
public class UdpToWebSocketTests
{
    private static UdpListener Listener(RunningAgent agent) => agent.Services.GetRequiredService<UdpListener>();

    private static async Task SendAsync(RunningAgent agent, byte[] datagram)
    {
        using var game = new UdpClient(AddressFamily.InterNetwork);
        await game.SendAsync(datagram, new IPEndPoint(IPAddress.Loopback, Listener(agent).LocalPort));
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(25);
        }
        Assert.True(condition());
    }

    [Fact]
    public async Task A_real_packet_reaches_the_page()
    {
        await using var agent = await RunningAgent.StartAsync();
        using var socket = await agent.ConnectAsync();
        Assert.False((await RunningAgent.ReceiveAsync(socket, "status")).GetProperty("receiving").GetBoolean());

        await SendAsync(agent, Fixtures.Read(Fixtures.FullThrottle));

        Assert.True((await RunningAgent.ReceiveAsync(socket, "status")).GetProperty("receiving").GetBoolean());
        var telemetry = await RunningAgent.ReceiveAsync(socket, "telemetry");
        Assert.Equal(7651.7, telemetry.GetProperty("rpm").GetDouble(), 0.05);
        Assert.Equal(35.1, telemetry.GetProperty("speedKmh").GetDouble(), 0.05);
        Assert.Equal(378, telemetry.GetProperty("carOrdinal").GetInt32());
        Assert.Equal(4, telemetry.GetProperty("carClass").GetInt32());
        Assert.Equal(889, telemetry.GetProperty("pi").GetInt32());
        Assert.Equal(2, telemetry.GetProperty("drivetrain").GetInt32());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(232)]
    [InlineData(311)]
    [InlineData(323)]
    [InlineData(325)]
    [InlineData(1500)]
    [InlineData(4000)]
    public async Task Datagrams_of_another_size_are_discarded(int size)
    {
        await using var agent = await RunningAgent.StartAsync();

        await SendAsync(agent, new byte[size]);

        await WaitForAsync(() => Listener(agent).Discarded == 1);
        Assert.False(agent.Hub.Receiving);
    }

    [Fact]
    public async Task The_listener_survives_garbage_and_keeps_receiving()
    {
        await using var agent = await RunningAgent.StartAsync();
        using var socket = await agent.ConnectAsync();

        await SendAsync(agent, new byte[4000]);
        await SendAsync(agent, [1, 2, 3]);
        await WaitForAsync(() => Listener(agent).Discarded == 2);
        await SendAsync(agent, Fixtures.Read(Fixtures.Coasting));

        var telemetry = await RunningAgent.ReceiveAsync(socket, "telemetry");
        Assert.Equal(3, telemetry.GetProperty("gear").GetInt32());
    }

    [Fact]
    public async Task The_status_turns_off_when_the_game_stops_sending()
    {
        await using var agent = await RunningAgent.StartAsync();
        using var socket = await agent.ConnectAsync();
        await RunningAgent.ReceiveAsync(socket, "status");
        await SendAsync(agent, Fixtures.Read(Fixtures.Idle));
        Assert.True((await RunningAgent.ReceiveAsync(socket, "status")).GetProperty("receiving").GetBoolean());
        await RunningAgent.ReceiveAsync(socket, "telemetry");

        var status = await RunningAgent.ReceiveAsync(socket, "status");

        Assert.False(status.GetProperty("receiving").GetBoolean());
    }

    [Fact]
    public async Task The_paused_game_counts_as_receiving_but_sends_no_telemetry()
    {
        await using var agent = await RunningAgent.StartAsync();
        using var socket = await agent.ConnectAsync();
        await RunningAgent.ReceiveAsync(socket, "status");

        // The real game keeps sending while paused, with IsRaceOn 0 and no car data.
        await SendAsync(agent, Fixtures.Read(Fixtures.Paused));
        Assert.True((await RunningAgent.ReceiveAsync(socket)).GetProperty("receiving").GetBoolean());
        await SendAsync(agent, Fixtures.Read(Fixtures.Paused));
        await SendAsync(agent, Fixtures.Read(Fixtures.Coasting));

        // The next message is the driving packet: nothing was forwarded for the paused ones.
        var next = await RunningAgent.ReceiveAsync(socket);
        Assert.Equal("telemetry", next.GetProperty("type").GetString());
        Assert.Equal(889, next.GetProperty("pi").GetInt32());
    }

    [Fact]
    public async Task Listens_only_on_the_loopback_address()
    {
        await using var agent = await RunningAgent.StartAsync();
        var port = Listener(agent).LocalPort;

        // The same port is still free on every other address of the machine.
        using var other = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        var lan = Dns.GetHostAddresses(Dns.GetHostName())
            .FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address));
        if (lan is null)
        {
            return;
        }
        other.Bind(new IPEndPoint(lan, port));
        Assert.Equal(port, ((IPEndPoint)other.LocalEndPoint!).Port);
    }
}
