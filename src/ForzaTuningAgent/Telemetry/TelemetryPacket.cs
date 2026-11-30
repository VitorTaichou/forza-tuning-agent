namespace ForzaTuningAgent.Telemetry;

/// <summary>One value per wheel, in the order the game sends them.</summary>
public readonly record struct Wheels(float FrontLeft, float FrontRight, float RearLeft, float RearRight)
{
    public float[] ToArray() => [FrontLeft, FrontRight, RearLeft, RearRight];
}

/// <summary>
/// One value per axis of the car: X to the right, Y up, Z forward (seen in real packets: at full
/// throttle the acceleration is on Z, and the velocity on Z is the speed).
/// </summary>
public readonly record struct Axes(float X, float Y, float Z)
{
    public float[] ToArray() => [X, Y, Z];
}

/// <summary>The fields of a Data Out packet that the agent uses, in the units the game sends.</summary>
public readonly record struct TelemetryPacket
{
    public bool IsRaceOn { get; init; }
    public uint TimestampMs { get; init; }
    public float EngineMaxRpm { get; init; }
    public float EngineIdleRpm { get; init; }
    public float CurrentEngineRpm { get; init; }

    /// <summary>Metres per second squared, in the car's axes. Gravity is not included.</summary>
    public Axes Acceleration { get; init; }

    /// <summary>Metres per second, in the car's axes.</summary>
    public Axes Velocity { get; init; }

    /// <summary>Radians per second, around the car's axes.</summary>
    public Axes AngularVelocity { get; init; }

    /// <summary>0 fully extended, 1 fully compressed.</summary>
    public Wheels NormalizedSuspensionTravel { get; init; }
    public Wheels TireSlipRatio { get; init; }

    /// <summary>Radians per second.</summary>
    public Wheels WheelRotationSpeed { get; init; }
    public Wheels TireSlipAngle { get; init; }

    /// <summary>Metres, from the position at rest: negative when extended.</summary>
    public Wheels SuspensionTravelMeters { get; init; }
    public int CarOrdinal { get; init; }
    public int CarClass { get; init; }
    public int PerformanceIndex { get; init; }
    public int Drivetrain { get; init; }
    public int NumCylinders { get; init; }

    /// <summary>Metres per second.</summary>
    public float Speed { get; init; }

    /// <summary>Watts.</summary>
    public float Power { get; init; }

    /// <summary>Newton metres.</summary>
    public float Torque { get; init; }

    /// <summary>Unit not confirmed in the game yet.</summary>
    public Wheels TireTemp { get; init; }

    /// <summary>As sent by the game: negative at idle (unit not confirmed, reads like psi).</summary>
    public float Boost { get; init; }

    public byte Accel { get; init; }
    public byte Brake { get; init; }
    public byte Clutch { get; init; }
    public byte HandBrake { get; init; }
    public byte Gear { get; init; }
    public sbyte Steer { get; init; }
}
