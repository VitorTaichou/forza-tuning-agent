namespace ForzaTuningAgent.Telemetry;

/// <summary>One value per wheel, in the order the game sends them.</summary>
public readonly record struct Wheels(float FrontLeft, float FrontRight, float RearLeft, float RearRight)
{
    public float[] ToArray() => [FrontLeft, FrontRight, RearLeft, RearRight];
}

/// <summary>The fields of a Data Out packet that the agent uses, in the units the game sends.</summary>
public readonly record struct TelemetryPacket
{
    public bool IsRaceOn { get; init; }
    public uint TimestampMs { get; init; }
    public float EngineMaxRpm { get; init; }
    public float EngineIdleRpm { get; init; }
    public float CurrentEngineRpm { get; init; }
    public Wheels NormalizedSuspensionTravel { get; init; }
    public Wheels TireSlipRatio { get; init; }
    public Wheels TireSlipAngle { get; init; }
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

    public byte Accel { get; init; }
    public byte Brake { get; init; }
    public byte Clutch { get; init; }
    public byte HandBrake { get; init; }
    public byte Gear { get; init; }
    public sbyte Steer { get; init; }
}
