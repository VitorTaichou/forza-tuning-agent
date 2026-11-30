# forza-tuning-agent

Local telemetry agent for the Forza Tuning site (https://forza-tuning.vercel.app). It receives the Data Out UDP packets from Forza Horizon on `127.0.0.1:9999` and relays them to the site over a WebSocket on `127.0.0.1:9998`.

Unofficial project, not affiliated with Microsoft, Turn 10 Studios or Playground Games.

## Development

Requires the .NET 10 SDK.

```
dotnet test
dotnet run --project src/ForzaTuningAgent -- --dev
```
