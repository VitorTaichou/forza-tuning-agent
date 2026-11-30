using System.Threading.Channels;
using ForzaTuningAgent.Protocol;

namespace ForzaTuningAgent.Telemetry;

/// <summary>A connected page: the messages queued for it, in order.</summary>
public sealed record Subscription(Guid Id, ChannelReader<byte[]> Messages);

/// <summary>
/// Receives the packets decoded from UDP and fans them out to the connected pages.
/// The game sends about 60 packets per second; the pages get at most 30.
/// </summary>
public sealed class TelemetryHub(TimeProvider time)
{
    public const int MaxClients = 8;
    public const int MaxMessagesPerSecond = 30;

    /// <summary>With no valid packet for this long, the agent reports that it is not receiving.</summary>
    public static readonly TimeSpan ReceivingTimeout = TimeSpan.FromSeconds(1);

    // A little under 1/30 s, so that every second packet of a 60 Hz stream goes out despite jitter.
    private static readonly TimeSpan MinSendInterval = TimeSpan.FromMilliseconds(1000.0 / MaxMessagesPerSecond - 4);

    // A page that cannot keep up is disconnected; it reconnects and gets a fresh state.
    private const int ClientQueueCapacity = 64;

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Channel<byte[]>> _clients = [];
    private bool _receiving;
    private long _lastPacketAt;
    private long _lastSentAt;
    private bool _everSent;

    public bool Receiving
    {
        get { lock (_lock) { return _receiving; } }
    }

    public int ClientCount
    {
        get { lock (_lock) { return _clients.Count; } }
    }

    /// <summary>Registers a page. It gets <paramref name="hello"/> and the current status first.</summary>
    public Subscription? TrySubscribe(byte[] hello)
    {
        lock (_lock)
        {
            if (_clients.Count >= MaxClients)
            {
                return null;
            }
            var channel = Channel.CreateBounded<byte[]>(
                new BoundedChannelOptions(ClientQueueCapacity) { SingleReader = true, SingleWriter = false });
            channel.Writer.TryWrite(hello);
            channel.Writer.TryWrite(AgentProtocol.Encode(new StatusMessage(_receiving)));
            var id = Guid.NewGuid();
            _clients.Add(id, channel);
            return new Subscription(id, channel.Reader);
        }
    }

    public void Unsubscribe(Guid id)
    {
        lock (_lock)
        {
            if (_clients.Remove(id, out var channel))
            {
                channel.Writer.TryComplete();
            }
        }
    }

    /// <summary>Called for every valid packet received from the game.</summary>
    public void OnPacket(in TelemetryPacket packet)
    {
        lock (_lock)
        {
            var now = time.GetTimestamp();
            _lastPacketAt = now;
            if (!_receiving)
            {
                _receiving = true;
                Broadcast(AgentProtocol.Encode(new StatusMessage(true)));
            }
            // Outside a driving session the game sends no usable values.
            if (!packet.IsRaceOn)
            {
                return;
            }
            if (_everSent && time.GetElapsedTime(_lastSentAt, now) < MinSendInterval)
            {
                return;
            }
            _lastSentAt = now;
            _everSent = true;
            if (_clients.Count > 0)
            {
                Broadcast(AgentProtocol.Encode(TelemetryMessage.From(packet)));
            }
        }
    }

    /// <summary>Called periodically: turns the status off when the packets stop.</summary>
    public void CheckReceivingTimeout()
    {
        lock (_lock)
        {
            if (_receiving && time.GetElapsedTime(_lastPacketAt) > ReceivingTimeout)
            {
                _receiving = false;
                Broadcast(AgentProtocol.Encode(new StatusMessage(false)));
            }
        }
    }

    private void Broadcast(byte[] message)
    {
        List<Guid>? lagging = null;
        foreach (var (id, channel) in _clients)
        {
            if (!channel.Writer.TryWrite(message))
            {
                (lagging ??= []).Add(id);
            }
        }
        if (lagging is null)
        {
            return;
        }
        foreach (var id in lagging)
        {
            _clients.Remove(id, out var channel);
            channel?.Writer.TryComplete();
        }
    }
}
