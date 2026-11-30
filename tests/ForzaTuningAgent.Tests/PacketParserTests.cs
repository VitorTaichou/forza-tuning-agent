using ForzaTuningAgent.Telemetry;

namespace ForzaTuningAgent.Tests;

public class PacketParserTests
{
    // Values decoded and checked against the game menus when the packets were captured.
    [Theory]
    [InlineData(Fixtures.Idle, 1266.2, 0.2, 1, 0.7, 5.0, 0, 0)]
    [InlineData(Fixtures.HandbrakeA, 1318.4, 0.0, 1, 0.0, 0.0, 0, 255)]
    [InlineData(Fixtures.HandbrakeB, 1318.4, 0.0, 1, 0.0, 0.0, 0, 255)]
    [InlineData(Fixtures.FullThrottle, 7651.7, 35.1, 1, 711.4, 891.5, 255, 0)]
    [InlineData(Fixtures.Coasting, 5185.3, 78.3, 3, 22.1, 40.5, 255, 0)]
    public void Decodes_the_real_packets(
        string file, double rpm, double speedKmh, int gear, double powerKw, double torqueNm, int accel, int handBrake)
    {
        var packet = Fixtures.Parse(file);

        Assert.Equal(rpm, packet.CurrentEngineRpm, 0.05);
        Assert.Equal(speedKmh, packet.Speed * 3.6, 0.05);
        Assert.Equal(gear, packet.Gear);
        Assert.Equal(powerKw, packet.Power / 1000, 0.05);
        Assert.Equal(torqueNm, packet.Torque, 0.05);
        Assert.Equal(accel, packet.Accel);
        Assert.Equal(handBrake, packet.HandBrake);
    }

    [Theory]
    [InlineData(Fixtures.Idle)]
    [InlineData(Fixtures.HandbrakeA)]
    [InlineData(Fixtures.HandbrakeB)]
    [InlineData(Fixtures.FullThrottle)]
    [InlineData(Fixtures.Coasting)]
    public void Decodes_the_car_identity(string file)
    {
        var packet = Fixtures.Parse(file);

        Assert.True(packet.IsRaceOn);
        Assert.Equal(7999.995, packet.EngineMaxRpm, 0.001);
        Assert.Equal(1318.358, packet.EngineIdleRpm, 0.001);
        Assert.Equal(378, packet.CarOrdinal);
        Assert.Equal(4, packet.CarClass);
        Assert.Equal(889, packet.PerformanceIndex);
        Assert.Equal(2, packet.Drivetrain);
        Assert.Equal(8, packet.NumCylinders);
    }

    [Fact]
    public void Decodes_the_packet_sent_while_the_game_is_paused()
    {
        var packet = Fixtures.Parse(Fixtures.Paused);

        Assert.False(packet.IsRaceOn);
        Assert.NotEqual(0u, packet.TimestampMs);
        Assert.Equal(0, packet.CarOrdinal);
        Assert.Equal(0, packet.PerformanceIndex);
        Assert.Equal(0f, packet.EngineMaxRpm);
    }

    [Fact]
    public void Decodes_per_wheel_values_as_finite_numbers()
    {
        var packet = Fixtures.Parse(Fixtures.FullThrottle);

        foreach (var wheels in new[] { packet.NormalizedSuspensionTravel, packet.TireSlipRatio, packet.TireSlipAngle, packet.TireTemp })
        {
            Assert.All(wheels.ToArray(), value => Assert.True(float.IsFinite(value)));
        }
        Assert.All(packet.NormalizedSuspensionTravel.ToArray(), value => Assert.InRange(value, 0f, 1f));
        Assert.All(packet.TireTemp.ToArray(), value => Assert.InRange(value, 100f, 140f));
    }

    // Values read from the real packets: the velocity along the car is the speed, the wheels turn
    // at speed / tire radius (about 0.31 m), and a car standing still has all of them at zero.
    [Fact]
    public void Decodes_the_motion_of_the_car()
    {
        var driving = Fixtures.Parse(Fixtures.Coasting);

        Assert.Equal(driving.Speed, driving.Velocity.Z, 0.01);
        Assert.Equal(1.495, driving.Acceleration.Z, 0.0005);
        Assert.Equal(0.014, driving.AngularVelocity.Y, 0.0005);
        Assert.All(driving.WheelRotationSpeed.ToArray(), value => Assert.InRange(value, 68.9f, 69.6f));
        Assert.Equal(0.019, driving.SuspensionTravelMeters.RearRight, 0.0005);
        Assert.Equal(-5.391, driving.Boost, 0.0005);

        var launching = Fixtures.Parse(Fixtures.FullThrottle);

        Assert.Equal(9.13, launching.Acceleration.Z, 0.005);
        Assert.Equal(3.268, launching.Acceleration.X, 0.0005);
        Assert.Equal(70.688, launching.WheelRotationSpeed.FrontRight, 0.0005);
        Assert.Equal(-0.032, launching.SuspensionTravelMeters.FrontRight, 0.0005);
        Assert.Equal(18.413, launching.Boost, 0.0005);

        var standing = Fixtures.Parse(Fixtures.HandbrakeA);

        Assert.All(standing.Velocity.ToArray(), value => Assert.Equal(0, value, 0.001));
        Assert.All(standing.AngularVelocity.ToArray(), value => Assert.Equal(0, value, 0.001));
        Assert.All(standing.WheelRotationSpeed.ToArray(), value => Assert.Equal(0, value, 0.01));
        Assert.All(standing.SuspensionTravelMeters.ToArray(), value => Assert.Equal(0, value, 0.001));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(232)]
    [InlineData(311)]
    [InlineData(323)]
    [InlineData(325)]
    [InlineData(331)]
    [InlineData(1024)]
    public void Discards_datagrams_that_are_not_324_bytes(int size)
    {
        Assert.False(PacketParser.TryParse(new byte[size], out _));
    }

    [Fact]
    public void Reads_a_negative_steer_as_signed()
    {
        var data = Fixtures.Read(Fixtures.Idle);
        data[320] = 0x81;

        Assert.True(PacketParser.TryParse(data, out var packet));
        Assert.Equal(-127, packet.Steer);
    }
}
