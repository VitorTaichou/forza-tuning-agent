using System.Text.Json;
using ForzaTuningAgent.Telemetry;

namespace ForzaTuningAgent.Tests;

public class TelemetryHubTests
{
    private sealed class ManualClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(double milliseconds) => _ticks += TimeSpan.FromMilliseconds(milliseconds).Ticks;
    }

    private static readonly byte[] Hello = """{"type":"hello"}"""u8.ToArray();

    private readonly ManualClock _clock = new();
    private readonly TelemetryHub _hub;
    private readonly TelemetryPacket _driving = Fixtures.Parse(Fixtures.FullThrottle);

    public TelemetryHubTests()
    {
        _hub = new TelemetryHub(_clock);
    }

    private Subscription Subscribe()
    {
        var subscription = _hub.TrySubscribe(Hello);
        Assert.NotNull(subscription);
        return subscription;
    }

    /// <summary>Everything queued for the page so far, as "type" or "status:true|false".</summary>
    private static List<string> Drain(Subscription subscription)
    {
        var kinds = new List<string>();
        while (subscription.Messages.TryRead(out var message))
        {
            var json = JsonDocument.Parse(message).RootElement;
            var type = json.GetProperty("type").GetString()!;
            kinds.Add(type == "status" ? $"status:{json.GetProperty("receiving").GetBoolean().ToString().ToLowerInvariant()}" : type);
        }
        return kinds;
    }

    [Fact]
    public void A_new_page_gets_hello_and_the_current_status()
    {
        Assert.Equal(["hello", "status:false"], Drain(Subscribe()));

        _hub.OnPacket(_driving);

        Assert.Equal(["hello", "status:true"], Drain(Subscribe()));
    }

    [Fact]
    public void The_first_packet_turns_the_status_on_and_is_forwarded()
    {
        var page = Subscribe();
        Drain(page);

        _hub.OnPacket(_driving);

        Assert.Equal(["status:true", "telemetry"], Drain(page));
    }

    [Fact]
    public void A_60_Hz_stream_is_forwarded_at_30_Hz()
    {
        var page = Subscribe();
        _hub.OnPacket(_driving);
        Drain(page);

        for (var i = 0; i < 60; i++)
        {
            _clock.Advance(1000.0 / 60);
            _hub.OnPacket(_driving);
        }

        Assert.Equal(30, Drain(page).Count(kind => kind == "telemetry"));
    }

    [Fact]
    public void A_faster_stream_never_exceeds_30_messages_per_second()
    {
        var page = Subscribe();
        _hub.OnPacket(_driving);
        Drain(page);

        for (var i = 0; i < 144; i++)
        {
            _clock.Advance(1000.0 / 144);
            _hub.OnPacket(_driving);
        }

        Assert.InRange(Drain(page).Count(kind => kind == "telemetry"), 25, 34);
    }

    private static (double Now, double Peak) FrontLeftSuspension(Subscription page)
    {
        Assert.True(page.Messages.TryRead(out var message));
        var json = JsonDocument.Parse(message).RootElement;
        return (json.GetProperty("suspension")[0].GetDouble(), json.GetProperty("suspensionPeak")[0].GetDouble());
    }

    [Fact]
    public void The_suspension_peak_of_a_dropped_packet_goes_in_the_next_message()
    {
        var rest = _driving.NormalizedSuspensionTravel;
        var page = Subscribe();
        _hub.OnPacket(_driving);
        Drain(page);

        // Dropped by the 30 Hz limit: the wheel hits the bump stop for this one packet.
        _clock.Advance(1000.0 / 60);
        _hub.OnPacket(_driving with { NormalizedSuspensionTravel = rest with { FrontLeft = 0.99f } });
        Assert.Empty(Drain(page));

        _clock.Advance(1000.0 / 60);
        _hub.OnPacket(_driving);
        var (now, peak) = FrontLeftSuspension(page);
        Assert.Equal(rest.FrontLeft, now, 0.0001);
        Assert.Equal(0.99, peak, 0.0001);

        // The peak starts again after each message.
        _clock.Advance(1000.0 / 60);
        _hub.OnPacket(_driving);
        _clock.Advance(1000.0 / 60);
        _hub.OnPacket(_driving);
        (now, peak) = FrontLeftSuspension(page);
        Assert.Equal(rest.FrontLeft, now, 0.0001);
        Assert.Equal(rest.FrontLeft, peak, 0.0001);
    }

    [Fact]
    public void Packets_outside_a_driving_session_count_as_receiving_but_are_not_forwarded()
    {
        var page = Subscribe();
        Drain(page);

        _hub.OnPacket(_driving with { IsRaceOn = false });

        Assert.Equal(["status:true"], Drain(page));
    }

    [Fact]
    public void The_status_turns_off_one_second_after_the_last_packet()
    {
        var page = Subscribe();
        _hub.OnPacket(_driving);
        Drain(page);

        _clock.Advance(900);
        _hub.CheckReceivingTimeout();
        Assert.Empty(Drain(page));
        Assert.True(_hub.Receiving);

        _clock.Advance(200);
        _hub.CheckReceivingTimeout();
        _hub.CheckReceivingTimeout();
        Assert.Equal(["status:false"], Drain(page));
        Assert.False(_hub.Receiving);

        _hub.OnPacket(_driving);
        Assert.Equal(["status:true", "telemetry"], Drain(page));
    }

    [Fact]
    public void Every_page_gets_the_same_messages()
    {
        var first = Subscribe();
        var second = Subscribe();
        Drain(first);
        Drain(second);

        _hub.OnPacket(_driving);

        Assert.Equal(["status:true", "telemetry"], Drain(first));
        Assert.Equal(["status:true", "telemetry"], Drain(second));
    }

    [Fact]
    public void An_unsubscribed_page_gets_nothing_more()
    {
        var page = Subscribe();
        Drain(page);

        _hub.Unsubscribe(page.Id);
        _hub.OnPacket(_driving);

        Assert.Empty(Drain(page));
        Assert.True(page.Messages.Completion.IsCompleted);
        Assert.Equal(0, _hub.ClientCount);
    }

    [Fact]
    public void A_page_that_does_not_read_is_dropped_instead_of_holding_memory()
    {
        var stuck = Subscribe();
        var healthy = Subscribe();

        for (var i = 0; i < 200; i++)
        {
            _clock.Advance(40);
            _hub.OnPacket(_driving);
            Drain(healthy);
        }

        Assert.Equal(1, _hub.ClientCount);
        Assert.InRange(Drain(stuck).Count, 1, 64);
        // The queue was closed: once emptied, nothing else will ever arrive.
        Assert.True(stuck.Messages.Completion.IsCompleted);
    }

    [Fact]
    public void Refuses_pages_beyond_the_limit()
    {
        for (var i = 0; i < TelemetryHub.MaxClients; i++)
        {
            Subscribe();
        }

        Assert.Null(_hub.TrySubscribe(Hello));
    }
}
