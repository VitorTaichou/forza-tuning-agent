using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using ForzaTuningAgent.Telemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace ForzaTuningAgent.Tests;

/// <summary>The real agent, started on free loopback ports.</summary>
internal sealed class RunningAgent : IAsyncDisposable
{
    public const string AllowedOrigin = AgentOptions.ProductionOrigin;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly WebApplication _app;

    private RunningAgent(WebApplication app, int webSocketPort)
    {
        _app = app;
        WebSocketPort = webSocketPort;
    }

    public int WebSocketPort { get; }

    public IServiceProvider Services => _app.Services;

    public TelemetryHub Hub => _app.Services.GetRequiredService<TelemetryHub>();

    /// <summary>The version check is off unless a fake GitHub is given: the tests never touch the network.</summary>
    public static async Task<RunningAgent> StartAsync(AgentOptions? options = null, HttpMessageHandler? gitHub = null)
    {
        options ??= new AgentOptions();
        options = options with { UdpPort = 0, WebSocketPort = 0, CheckForUpdates = gitHub is not null && options.CheckForUpdates };
        var app = AgentHost.Build(options, updateHandler: gitHub);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new RunningAgent(app, new Uri(address).Port);
    }

    public async Task<ClientWebSocket> ConnectAsync(string? origin = AllowedOrigin, string host = "127.0.0.1")
    {
        var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        if (origin is not null)
        {
            socket.Options.SetRequestHeader("Origin", origin);
        }
        using var timeout = new CancellationTokenSource(Timeout);
        try
        {
            await socket.ConnectAsync(new Uri($"ws://{host}:{WebSocketPort}/"), timeout.Token);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
        return socket;
    }

    /// <summary>Sends a handshake by hand, to control every header, and returns the HTTP status code.</summary>
    public async Task<int> HandshakeStatusAsync(string? origin, string? host, string path = "/", bool upgrade = true)
    {
        using var client = new TcpClient();
        using var timeout = new CancellationTokenSource(Timeout);
        await client.ConnectAsync("127.0.0.1", WebSocketPort, timeout.Token);
        var request = new StringBuilder($"GET {path} HTTP/1.1\r\n");
        if (host is not null)
        {
            request.Append($"Host: {host}\r\n");
        }
        if (origin is not null)
        {
            request.Append($"Origin: {origin}\r\n");
        }
        if (upgrade)
        {
            request.Append("Upgrade: websocket\r\nConnection: Upgrade\r\n");
            request.Append("Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\nSec-WebSocket-Version: 13\r\n");
        }
        request.Append("\r\n");
        var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(request.ToString()), timeout.Token);

        using var reader = new StreamReader(stream, Encoding.ASCII);
        var statusLine = await reader.ReadLineAsync(timeout.Token);
        Assert.NotNull(statusLine);
        return int.Parse(statusLine.Split(' ')[1]);
    }

    public static async Task<JsonElement> ReceiveAsync(WebSocket socket)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var buffer = new byte[4096];
        using var message = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer.AsMemory(), timeout.Token);
            Assert.Equal(WebSocketMessageType.Text, result.MessageType);
            message.Write(buffer, 0, result.Count);
            if (result.EndOfMessage)
            {
                return JsonDocument.Parse(message.ToArray()).RootElement;
            }
        }
    }

    /// <summary>Reads messages until one of the given type arrives.</summary>
    public static async Task<JsonElement> ReceiveAsync(WebSocket socket, string type)
    {
        while (true)
        {
            var message = await ReceiveAsync(socket);
            if (message.GetProperty("type").GetString() == type)
            {
                return message;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
