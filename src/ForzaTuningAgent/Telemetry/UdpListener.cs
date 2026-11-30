using System.Net;
using System.Net.Sockets;

namespace ForzaTuningAgent.Telemetry;

/// <summary>Receives the game's Data Out datagrams on 127.0.0.1 and hands the valid ones to the hub.</summary>
public sealed class UdpListener(AgentOptions options, TelemetryHub hub, ILogger<UdpListener> logger)
    : IHostedService, IDisposable
{
    // Larger than any packet the game sends, so that an oversized datagram is seen as such and discarded.
    private const int BufferSize = 2048;

    private readonly CancellationTokenSource _stop = new();
    private Socket? _socket;
    private Task _loop = Task.CompletedTask;
    private long _discarded;
    private int _disposed;

    /// <summary>The port actually bound; differs from the configured one only when that is 0.</summary>
    public int LocalPort => ((IPEndPoint)(_socket?.LocalEndPoint ?? throw new InvalidOperationException("Not started."))).Port;

    /// <summary>Datagrams thrown away because they were not 324 bytes.</summary>
    public long Discarded => Interlocked.Read(ref _discarded);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // No other process may bind the same port and take the packets.
                socket.ExclusiveAddressUse = true;
            }
            socket.Bind(new IPEndPoint(IPAddress.Loopback, options.UdpPort));
        }
        catch
        {
            socket.Dispose();
            throw;
        }
        _socket = socket;
        logger.LogInformation("Waiting for the game's Data Out on udp://127.0.0.1:{Port}.", LocalPort);
        _loop = Task.Run(() => ReceiveLoopAsync(socket, _stop.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _stop.CancelAsync();
        await _loop.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async Task ReceiveLoopAsync(Socket socket, CancellationToken stop)
    {
        var buffer = new byte[BufferSize];
        while (!stop.IsCancellationRequested)
        {
            int received;
            try
            {
                received = await socket.ReceiveAsync(buffer.AsMemory(), SocketFlags.None, stop);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException)
            {
                // For example a datagram larger than the buffer. Nothing to do but wait for the next one.
                Interlocked.Increment(ref _discarded);
                continue;
            }

            if (PacketParser.TryParse(buffer.AsSpan(0, received), out var packet))
            {
                hub.OnPacket(packet);
            }
            else
            {
                Interlocked.Increment(ref _discarded);
            }
        }
    }

    public void Dispose()
    {
        // The container reaches this instance through two registrations.
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }
        _stop.Cancel();
        _socket?.Dispose();
        _stop.Dispose();
    }
}
