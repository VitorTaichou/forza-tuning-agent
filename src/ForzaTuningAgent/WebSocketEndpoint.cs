using System.Net.WebSockets;
using ForzaTuningAgent.Protocol;
using ForzaTuningAgent.Telemetry;

namespace ForzaTuningAgent;

/// <summary>
/// The only HTTP endpoint of the agent. It is read-only: after the handshake the agent only
/// sends, and whatever the page sends is read and thrown away.
/// </summary>
public sealed class WebSocketEndpoint(
    TelemetryHub hub,
    OriginValidator validator,
    Func<string?> latestVersion,
    IHostApplicationLifetime lifetime,
    ILogger<WebSocketEndpoint> logger)
{
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    public async Task HandleAsync(HttpContext context)
    {
        var request = context.Request;
        var origin = request.Headers.Origin;
        var host = request.Headers.Host;
        var allowed = origin.Count == 1 && host.Count == 1
            && validator.IsAllowed(origin[0], host[0], context.Connection.LocalPort);
        if (!allowed)
        {
            logger.LogWarning("Refused a connection: Origin \"{Origin}\", Host \"{Host}\".", origin.ToString(), host.ToString());
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (request.Path != "/" || !context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var hello = AgentProtocol.Encode(new HelloMessage(AgentInfo.Version, AgentProtocol.Version, latestVersion()));
        var subscription = hub.TrySubscribe(hello);
        if (subscription is null)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        try
        {
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
            logger.LogInformation("Page connected ({Count} connected).", hub.ClientCount);

            var send = SendAsync(socket, subscription, stop.Token);
            var receive = DiscardIncomingAsync(socket, stop.Token);
            await Task.WhenAny(send, receive);
            await stop.CancelAsync();
            await Task.WhenAll(Quiet(send), Quiet(receive));
            await CloseAsync(socket);
        }
        finally
        {
            hub.Unsubscribe(subscription.Id);
            logger.LogInformation("Page disconnected ({Count} connected).", hub.ClientCount);
        }
    }

    private static async Task SendAsync(WebSocket socket, Subscription subscription, CancellationToken stop)
    {
        await foreach (var message in subscription.Messages.ReadAllAsync(stop))
        {
            await socket.SendAsync(message, WebSocketMessageType.Text, endOfMessage: true, stop);
        }
    }

    /// <summary>The agent ignores every message from the page; it only watches for the close.</summary>
    private static async Task DiscardIncomingAsync(WebSocket socket, CancellationToken stop)
    {
        var buffer = new byte[512];
        while (socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(buffer.AsMemory(), stop);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return;
            }
        }
    }

    private static async Task Quiet(Task task)
    {
        try
        {
            await task;
        }
        catch (Exception error) when (error is OperationCanceledException or WebSocketException or IOException)
        {
            // The page went away or the agent is stopping.
        }
    }

    private static async Task CloseAsync(WebSocket socket)
    {
        if (socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
        {
            return;
        }
        using var timeout = new CancellationTokenSource(CloseTimeout);
        await Quiet(socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token));
    }
}
