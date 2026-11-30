using System.Text;
using System.Text.Json;
using ForzaTuningAgent.Protocol;
using ForzaTuningAgent.Telemetry;

namespace ForzaTuningAgent.Tests;

public class MessagesTests
{
    private static JsonElement Json(byte[] utf8) => JsonDocument.Parse(utf8).RootElement;

    private static string[] Keys(JsonElement json) => [.. json.EnumerateObject().Select(p => p.Name)];

    [Fact]
    public void Hello_matches_the_protocol()
    {
        var bytes = AgentProtocol.Encode(new HelloMessage("0.1.0", AgentProtocol.Version, "0.2.0"));

        Assert.Equal(
            """{"type":"hello","agentVersion":"0.1.0","protocol":1,"latestVersion":"0.2.0"}""",
            Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Hello_sends_null_when_the_latest_version_is_unknown()
    {
        var json = Json(AgentProtocol.Encode(new HelloMessage("0.1.0", AgentProtocol.Version, null)));

        Assert.Equal(JsonValueKind.Null, json.GetProperty("latestVersion").ValueKind);
    }

    [Theory]
    [InlineData(true, """{"type":"status","receiving":true}""")]
    [InlineData(false, """{"type":"status","receiving":false}""")]
    public void Status_matches_the_protocol(bool receiving, string expected)
    {
        Assert.Equal(expected, Encoding.UTF8.GetString(AgentProtocol.Encode(new StatusMessage(receiving))));
    }

    [Fact]
    public void Telemetry_has_exactly_the_fields_of_the_protocol()
    {
        var json = Json(AgentProtocol.Encode(TelemetryMessage.From(Fixtures.Parse(Fixtures.FullThrottle))));

        Assert.Equal(
            [
                "type", "t", "rpm", "maxRpm", "speedKmh", "gear", "powerKw", "torqueNm", "carOrdinal", "carClass",
                "pi", "drivetrain", "suspension", "slipRatio", "slipAngle", "tireTemp", "throttle", "brake", "steer",
            ],
            Keys(json));
    }

    [Fact]
    public void Telemetry_converts_the_real_packet()
    {
        var packet = Fixtures.Parse(Fixtures.FullThrottle);
        var json = Json(AgentProtocol.Encode(TelemetryMessage.From(packet)));

        Assert.Equal("telemetry", json.GetProperty("type").GetString());
        Assert.Equal(packet.TimestampMs, json.GetProperty("t").GetUInt32());
        Assert.Equal(7651.7, json.GetProperty("rpm").GetDouble(), 0.05);
        Assert.Equal(7999.995, json.GetProperty("maxRpm").GetDouble(), 0.001);
        Assert.Equal(35.1, json.GetProperty("speedKmh").GetDouble(), 0.05);
        Assert.Equal(1, json.GetProperty("gear").GetInt32());
        Assert.Equal(711.4, json.GetProperty("powerKw").GetDouble(), 0.05);
        Assert.Equal(891.5, json.GetProperty("torqueNm").GetDouble(), 0.05);
        Assert.Equal(378, json.GetProperty("carOrdinal").GetInt32());
        Assert.Equal(4, json.GetProperty("carClass").GetInt32());
        Assert.Equal(889, json.GetProperty("pi").GetInt32());
        Assert.Equal(2, json.GetProperty("drivetrain").GetInt32());
        Assert.Equal(1.0, json.GetProperty("throttle").GetDouble(), 0.001);
        Assert.Equal(0.0, json.GetProperty("brake").GetDouble(), 0.001);
        foreach (var name in new[] { "suspension", "slipRatio", "slipAngle", "tireTemp" })
        {
            Assert.Equal(4, json.GetProperty(name).GetArrayLength());
        }
    }

    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(127, 1.0)]
    [InlineData(-127, -1.0)]
    [InlineData(-128, -1.0)]
    public void Telemetry_normalizes_the_steering(sbyte raw, double expected)
    {
        var message = TelemetryMessage.From(new TelemetryPacket { Steer = raw });

        Assert.Equal(expected, message.Steer, 0.001);
    }

    [Fact]
    public void Telemetry_replaces_non_finite_values_so_the_json_stays_valid()
    {
        var packet = new TelemetryPacket
        {
            CurrentEngineRpm = float.NaN,
            Speed = float.PositiveInfinity,
            Power = float.NegativeInfinity,
            TireSlipRatio = new Wheels(float.NaN, 1f, float.PositiveInfinity, 2f),
        };

        var json = Json(AgentProtocol.Encode(TelemetryMessage.From(packet)));

        Assert.Equal(0, json.GetProperty("rpm").GetDouble());
        Assert.Equal(0, json.GetProperty("speedKmh").GetDouble());
        Assert.Equal(0, json.GetProperty("powerKw").GetDouble());
        Assert.Equal([0.0, 1.0, 0.0, 2.0], json.GetProperty("slipRatio").EnumerateArray().Select(v => v.GetDouble()));
    }
}
