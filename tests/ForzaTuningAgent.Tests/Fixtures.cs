using ForzaTuningAgent.Telemetry;

namespace ForzaTuningAgent.Tests;

/// <summary>Real FH5 Data Out packets (2004 Lancer Evolution VIII MR, S1 889, AWD).</summary>
internal static class Fixtures
{
    public const string Idle = "fh5-evo8-idle.bin";
    public const string HandbrakeA = "fh5-evo8-handbrake-a.bin";
    public const string HandbrakeB = "fh5-evo8-handbrake-b.bin";
    public const string FullThrottle = "fh5-evo8-full-throttle-1st-gear.bin";
    public const string Coasting = "fh5-evo8-coasting-3rd-gear.bin";

    /// <summary>Sent while the game is paused or in a menu: IsRaceOn 0 and every value zero.</summary>
    public const string Paused = "fh5-paused-race-off.bin";

    public static byte[] Read(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", name));

    public static TelemetryPacket Parse(string name)
    {
        Assert.True(PacketParser.TryParse(Read(name), out var packet));
        return packet;
    }
}
