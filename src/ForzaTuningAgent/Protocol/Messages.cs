using System.Text.Json;
using System.Text.Json.Serialization;
using ForzaTuningAgent.Telemetry;

namespace ForzaTuningAgent.Protocol;

/// <summary>
/// WebSocket protocol, version 1. JSON text messages, only from the agent to the page.
/// </summary>
public static class AgentProtocol
{
    public const int Version = 1;

    public static byte[] Encode(HelloMessage message) =>
        JsonSerializer.SerializeToUtf8Bytes(message, AgentJsonContext.Default.HelloMessage);

    public static byte[] Encode(StatusMessage message) =>
        JsonSerializer.SerializeToUtf8Bytes(message, AgentJsonContext.Default.StatusMessage);

    public static byte[] Encode(TelemetryMessage message) =>
        JsonSerializer.SerializeToUtf8Bytes(message, AgentJsonContext.Default.TelemetryMessage);
}

public sealed record HelloMessage(string AgentVersion, int Protocol, string? LatestVersion)
{
    [JsonPropertyOrder(-1)]
    public string Type => "hello";
}

public sealed record StatusMessage(bool Receiving)
{
    [JsonPropertyOrder(-1)]
    public string Type => "status";
}

public sealed record TelemetryMessage
{
    private const float MetresPerSecondToKmh = 3.6f;
    private const float WattsPerKilowatt = 1000f;

    [JsonPropertyOrder(-1)]
    public string Type => "telemetry";

    /// <summary>The game's own clock, in milliseconds.</summary>
    public required uint T { get; init; }
    public required float Rpm { get; init; }
    public required float MaxRpm { get; init; }
    public required float SpeedKmh { get; init; }

    /// <summary>As sent by the game: 0 is reverse.</summary>
    public required int Gear { get; init; }
    public required float PowerKw { get; init; }
    public required float TorqueNm { get; init; }
    public required int CarOrdinal { get; init; }
    public required int CarClass { get; init; }
    public required int Pi { get; init; }
    public required int Drivetrain { get; init; }

    /// <summary>Normalized travel per wheel: 0 fully extended, 1 fully compressed.</summary>
    public required float[] Suspension { get; init; }
    public required float[] SlipRatio { get; init; }
    public required float[] SlipAngle { get; init; }

    /// <summary>As sent by the game; the unit has not been confirmed.</summary>
    public required float[] TireTemp { get; init; }

    /// <summary>0 to 1.</summary>
    public required float Throttle { get; init; }

    /// <summary>0 to 1.</summary>
    public required float Brake { get; init; }

    /// <summary>-1 (full left) to 1 (full right).</summary>
    public required float Steer { get; init; }

    public static TelemetryMessage From(in TelemetryPacket packet) => new()
    {
        T = packet.TimestampMs,
        Rpm = Finite(packet.CurrentEngineRpm),
        MaxRpm = Finite(packet.EngineMaxRpm),
        SpeedKmh = Finite(packet.Speed * MetresPerSecondToKmh),
        Gear = packet.Gear,
        PowerKw = Finite(packet.Power / WattsPerKilowatt),
        TorqueNm = Finite(packet.Torque),
        CarOrdinal = packet.CarOrdinal,
        CarClass = packet.CarClass,
        Pi = packet.PerformanceIndex,
        Drivetrain = packet.Drivetrain,
        Suspension = Finite(packet.NormalizedSuspensionTravel),
        SlipRatio = Finite(packet.TireSlipRatio),
        SlipAngle = Finite(packet.TireSlipAngle),
        TireTemp = Finite(packet.TireTemp),
        Throttle = packet.Accel / (float)byte.MaxValue,
        Brake = packet.Brake / (float)byte.MaxValue,
        Steer = Math.Clamp(packet.Steer / (float)sbyte.MaxValue, -1f, 1f),
    };

    // JSON has no NaN or Infinity; a corrupt value must not break the stream.
    private static float Finite(float value) => float.IsFinite(value) ? value : 0f;

    private static float[] Finite(Wheels wheels) =>
        [Finite(wheels.FrontLeft), Finite(wheels.FrontRight), Finite(wheels.RearLeft), Finite(wheels.RearRight)];
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(HelloMessage))]
[JsonSerializable(typeof(StatusMessage))]
[JsonSerializable(typeof(TelemetryMessage))]
internal sealed partial class AgentJsonContext : JsonSerializerContext;
