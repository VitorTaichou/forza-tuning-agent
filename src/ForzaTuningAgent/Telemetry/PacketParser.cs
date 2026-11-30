using System.Buffers.Binary;

namespace ForzaTuningAgent.Telemetry;

/// <summary>
/// Decodes the Forza Horizon Data Out packet: little-endian, 324 bytes in FH4, FH5 and FH6.
/// Offsets validated against real FH5 packets (tests/fixtures).
/// </summary>
public static class PacketParser
{
    public const int PacketSize = 324;

    private const int IsRaceOn = 0;
    private const int TimestampMs = 4;
    private const int EngineMaxRpm = 8;
    private const int EngineIdleRpm = 12;
    private const int CurrentEngineRpm = 16;
    private const int Acceleration = 20;
    private const int Velocity = 32;
    private const int AngularVelocity = 44;
    private const int NormalizedSuspensionTravel = 68;
    private const int TireSlipRatio = 84;
    private const int WheelRotationSpeed = 100;
    private const int TireSlipAngle = 164;
    private const int SuspensionTravelMeters = 196;
    private const int CarOrdinal = 212;
    private const int CarClass = 216;
    private const int PerformanceIndex = 220;
    private const int Drivetrain = 224;
    private const int NumCylinders = 228;
    private const int Speed = 256;
    private const int Power = 260;
    private const int Torque = 264;
    private const int TireTemp = 268;
    private const int Boost = 284;
    private const int Accel = 315;
    private const int Brake = 316;
    private const int Clutch = 317;
    private const int HandBrake = 318;
    private const int Gear = 319;
    private const int Steer = 320;

    /// <summary>Returns false, without reading anything, when the datagram is not exactly 324 bytes.</summary>
    public static bool TryParse(ReadOnlySpan<byte> data, out TelemetryPacket packet)
    {
        if (data.Length != PacketSize)
        {
            packet = default;
            return false;
        }

        packet = new TelemetryPacket
        {
            IsRaceOn = S32(data, IsRaceOn) != 0,
            TimestampMs = BinaryPrimitives.ReadUInt32LittleEndian(data[TimestampMs..]),
            EngineMaxRpm = F32(data, EngineMaxRpm),
            EngineIdleRpm = F32(data, EngineIdleRpm),
            CurrentEngineRpm = F32(data, CurrentEngineRpm),
            Acceleration = ThreeAxes(data, Acceleration),
            Velocity = ThreeAxes(data, Velocity),
            AngularVelocity = ThreeAxes(data, AngularVelocity),
            NormalizedSuspensionTravel = FourWheels(data, NormalizedSuspensionTravel),
            TireSlipRatio = FourWheels(data, TireSlipRatio),
            WheelRotationSpeed = FourWheels(data, WheelRotationSpeed),
            TireSlipAngle = FourWheels(data, TireSlipAngle),
            SuspensionTravelMeters = FourWheels(data, SuspensionTravelMeters),
            CarOrdinal = S32(data, CarOrdinal),
            CarClass = S32(data, CarClass),
            PerformanceIndex = S32(data, PerformanceIndex),
            Drivetrain = S32(data, Drivetrain),
            NumCylinders = S32(data, NumCylinders),
            Speed = F32(data, Speed),
            Power = F32(data, Power),
            Torque = F32(data, Torque),
            TireTemp = FourWheels(data, TireTemp),
            Boost = F32(data, Boost),
            Accel = data[Accel],
            Brake = data[Brake],
            Clutch = data[Clutch],
            HandBrake = data[HandBrake],
            Gear = data[Gear],
            Steer = unchecked((sbyte)data[Steer]),
        };
        return true;
    }

    private static int S32(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(data[offset..]);

    private static float F32(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadSingleLittleEndian(data[offset..]);

    private static Axes ThreeAxes(ReadOnlySpan<byte> data, int offset) =>
        new(F32(data, offset), F32(data, offset + 4), F32(data, offset + 8));

    private static Wheels FourWheels(ReadOnlySpan<byte> data, int offset) =>
        new(F32(data, offset), F32(data, offset + 4), F32(data, offset + 8), F32(data, offset + 12));
}
