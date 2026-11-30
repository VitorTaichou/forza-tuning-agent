# forza-tuning-agent

Local telemetry agent for [Forza Tuning](https://forza-tuning.vercel.app). It receives the Data Out packets that Forza Horizon sends over UDP and relays them to the site, which is open in your browser, over a WebSocket. Both ends are on your own machine: nothing is sent to a server.

```
Forza Horizon ──UDP 127.0.0.1:9999──> agent ──WebSocket 127.0.0.1:9998──> the site in your browser
```

The agent has no window. Its state is shown on the Telemetry screen of the site.

Unofficial project, not affiliated with Microsoft, Turn 10 Studios or Playground Games.

## Install on Windows

1. Download `install.bat` from the [latest release](https://github.com/VitorTaichou/forza-tuning-agent/releases/latest) and run it.
2. Turn Data Out on in the game (see below).
3. Open https://forza-tuning.vercel.app and go to **Telemetry**.

The script downloads `ForzaTuningAgent-win-x64.exe` from the same release, checks its SHA-256 against `SHA256SUMS`, copies it to `%LOCALAPPDATA%\ForzaTuningAgent`, adds a shortcut to your Startup folder and starts the agent. It does not ask for administrator rights. To install without the script touching the network, download the `.exe` yourself into the same folder as `install.bat` before running it.

### The SmartScreen warning

The files are not code-signed, so Windows may show a blue "Windows protected your PC" window when you run `install.bat`. Choose **More info** and then **Run anyway**. If you would rather check first, compare the files with `SHA256SUMS` from the release:

```
certutil -hashfile ForzaTuningAgent-win-x64.exe SHA256
```

### Microsoft Store or Xbox app version of the game

Store apps are not allowed to send network traffic to `127.0.0.1` by default, so the packets never reach the agent. Run `enable-loopback.bat` once to add an exemption for Forza Horizon 5. It is the only script that asks for administrator rights, and it runs this single command:

```
CheckNetIsolation.exe LoopbackExempt -a -n="microsoft.624F8B84B80_8wekyb3d8bbwe"
```

The Steam version does not need it.

### Uninstall

Run `uninstall.bat`. It stops the agent, removes the startup shortcut and deletes `%LOCALAPPDATA%\ForzaTuningAgent`.

## Install on Linux (experimental)

```
chmod +x install.sh
./install.sh
```

The script installs the binary as `~/.local/bin/forza-tuning-agent` and registers a systemd user service, `forza-tuning-agent.service`. It refuses to run as root. To remove everything, run `uninstall.sh`.

## Turn Data Out on in the game

In Forza Horizon 5, open **Settings**, then **HUD and Gameplay**, and scroll to the end of the list:

| Setting | Value |
|---|---|
| Data Out | On |
| Data Out IP Address | `127.0.0.1` |
| Data Out IP Port | `9999` |

The game sends data only while you are driving. While it is paused or in a menu it sends empty packets, and the site shows that it is waiting for you to drive.

## What the agent does and does not do

- It listens only on `127.0.0.1`. Other machines on your network cannot reach it.
- It accepts a WebSocket connection only when the `Origin` header is exactly `https://forza-tuning.vercel.app` and the `Host` header is exactly `127.0.0.1:9998`. Anything else gets `403`. Another site open in your browser cannot read your telemetry.
- It is read-only. It only sends; anything the page sends is discarded. It runs no commands and writes no files on request.
- It discards any UDP datagram that is not exactly 324 bytes.
- It forwards at most 30 messages per second to the page.
- Once at start and every 6 hours it asks the GitHub API for the number of the latest release, so that the site can tell you when your agent is outdated. It never downloads or installs anything by itself. Set `checkForUpdates` to `false` to turn this off.
- On Windows it writes a small log, `agent.log`, next to the executable. The file starts over on every run.

## Browsers

The site is served over HTTPS and connects to `ws://127.0.0.1:9998`.

- Chrome and Edge ask for permission the first time: "access devices on your local network". Press **Connect to the agent** on the Telemetry screen and choose **Allow**. That request is the page reaching the agent on your own computer. If you blocked it by mistake, click the icon at the left of the address bar, open the site settings and set **Local network access** to **Allow**.
- In a browser with no such permission, the page connects by itself when it opens.
- Only Chrome was tested. Firefox and Safari were not; Safari may block the connection.

## Configuration

Optional. Create `forza-tuning-agent.json` next to the executable:

```json
{
  "udpPort": 9999,
  "allowedOrigins": ["https://forza-tuning.vercel.app"],
  "checkForUpdates": true
}
```

- `udpPort`: the port for Data Out. Ports between 5200 and 5300 are refused, because the game uses them.
- `allowedOrigins`: the sites allowed to connect. Exact origins only: no wildcards and no paths.
- The WebSocket port is fixed at 9998, because that is the only one the site connects to.

An invalid file stops the agent at start with the reason in the log.

## Troubleshooting

| What the site shows | What to check |
|---|---|
| Not connected | Press **Connect to the agent** and allow the browser's request. See Browsers above. |
| Agent not found | Is the agent running? On Windows, look for `ForzaTuningAgent.exe` in Task Manager and read `agent.log`. Only one copy can run at a time. |
| Connected, waiting for data | Data Out is off, or its IP or port differ from `127.0.0.1` and `9999`. With the Microsoft Store version, run `enable-loopback.bat`. |
| Receiving, but no car | The game is paused or in a menu. Drive. |

## Development

Requires the .NET 10 SDK.

```
dotnet test
dotnet run --project src/ForzaTuningAgent -- --dev
dotnet publish src/ForzaTuningAgent -c Release -r win-x64 -o publish/win-x64
dotnet publish src/ForzaTuningAgent -c Release -r linux-x64 -o publish/linux-x64
```

`--dev` also accepts connections from `http://localhost:5173`, the site's development server. Each publish produces one self-contained file.

`tests/fixtures` holds real packets captured from Forza Horizon 5. To play the game's part without the game:

```
pwsh tests/tools/replay-fixture.ps1 -Seconds 30
```

### WebSocket protocol (version 1)

JSON text messages, only from the agent to the page.

```json
{ "type": "hello", "agentVersion": "0.1.0", "protocol": 1, "latestVersion": null }
{ "type": "status", "receiving": true }
{ "type": "telemetry", "t": 0, "rpm": 0, "maxRpm": 0, "speedKmh": 0, "gear": 0,
  "powerKw": 0, "torqueNm": 0, "carOrdinal": 0, "carClass": 0, "pi": 0, "drivetrain": 1,
  "suspension": [0,0,0,0], "slipRatio": [0,0,0,0], "slipAngle": [0,0,0,0],
  "tireTemp": [0,0,0,0], "throttle": 0, "brake": 0, "steer": 0 }
```

- `hello` and `status` are sent when the page connects; `status` again whenever it changes. `receiving` is true while a valid packet arrived in the last second.
- `telemetry` is sent only for packets of a driving session.
- Arrays are front left, front right, rear left, rear right.
- `suspension` is the normalized travel, 0 to 1. `throttle` and `brake` are 0 to 1, `steer` is -1 to 1. `gear` 0 is reverse.
- `carClass`: 0 = D, 1 = C, 2 = B, 3 = A, 4 = S1, 5 = S2, 6 = X. `drivetrain`: 0 = FWD, 1 = RWD, 2 = AWD.
- `tireTemp` is passed on as the game sends it; its unit has not been confirmed.

### Releasing

Pushing a tag such as `v0.1.0` runs `.github/workflows/release.yml`, which tests, publishes both binaries and creates the GitHub release with the binaries, the scripts and `SHA256SUMS`. The workflows use no secrets, only the automatic `GITHUB_TOKEN`.

## License

MIT. See [LICENSE](LICENSE).
