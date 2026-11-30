# forza-tuning-agent

Local telemetry agent for [Forza Tuning](https://forza-tuning.vercel.app). It receives the Data Out packets that Forza Horizon sends over UDP and relays them to the site, which is open in your browser, over a WebSocket. Both ends are on your own machine: nothing is sent to a server.

```
Forza Horizon ──UDP 127.0.0.1:9999──> agent ──WebSocket 127.0.0.1:9998──> the site in your browser
```

The agent has no window. Its state is shown on the Telemetry screen of the site.

Unofficial project, not affiliated with Microsoft, Turn 10 Studios or Playground Games.

## Install on Windows

1. Download [`ForzaTuningAgent-win-x64.zip`](https://github.com/VitorTaichou/forza-tuning-agent/releases/latest/download/ForzaTuningAgent-win-x64.zip).
2. Extract it: right-click the zip and choose **Extract All**.
3. Put the extracted folder where you want to keep the agent, for example in your Documents.
4. In that folder, run `install.bat`.
5. Turn Data Out on in the game (see below).
6. On the **Telemetry** screen of https://forza-tuning.vercel.app, press **Connect to the agent**.

The agent is portable: it runs from the folder you chose, and nothing is copied anywhere else. Its log (`agent.log`) and its optional configuration file live in that same folder.

`install.bat` downloads nothing and does not ask for administrator rights. It only:

- makes the agent of that folder start with Windows, through a shortcut in your Startup folder;
- adds a **Forza Tuning Agent** folder to the Start menu, with shortcuts to update it, uninstall it and open its folder;
- starts the agent.

Keep the folder. If you move it, run `install.bat` again from the new place: the shortcuts follow it. A folder inside the Windows temporary folder is refused.

If you do not want it to start with Windows, skip `install.bat` and run `ForzaTuningAgent.exe` yourself whenever you want telemetry. It has no window; the site shows whether it is running.

### Update

Search the Start menu for **Update Forza Tuning Agent**, or run `update.bat` in the agent's folder. It downloads the zip of the latest release, checks its SHA-256 against the release's `SHA256SUMS`, replaces the files of that folder and starts the agent again. The site tells you when a newer version exists; the agent never updates by itself.

Coming from version 0.1.1, which was installed in `%LOCALAPPDATA%\ForzaTuningAgent`: its updater keeps working, and the agent stays in that folder. To have it somewhere else, download the zip and follow the steps above; the old folder can then be deleted.

### The SmartScreen warning

The files are not code-signed, so Windows may show a blue "Windows protected your PC" window when you run `install.bat`. Choose **More info** and then **Run anyway**. If you would rather check first, compare the zip with `SHA256SUMS` from the release:

```
certutil -hashfile ForzaTuningAgent-win-x64.zip SHA256
```

### Microsoft Store or Xbox app version of the game

Store apps are not allowed to send network traffic to `127.0.0.1` by default, so the packets never reach the agent. Run `enable-loopback.bat` once to add an exemption for Forza Horizon 5. It is the only script that asks for administrator rights, and it runs this single command:

```
CheckNetIsolation.exe LoopbackExempt -a -n="microsoft.624F8B84B80_8wekyb3d8bbwe"
```

The Steam version does not need it.

### Uninstall

Search the Start menu for **Uninstall Forza Tuning Agent**, or run `uninstall.bat` in the agent's folder. It stops the agent and removes the shortcuts. Then delete the folder: that is all there is.

## Install on Linux (experimental)

```
tar -xzf ForzaTuningAgent-linux-x64.tar.gz
cd ForzaTuningAgent-linux-x64
./install.sh
```

Put the extracted folder where you want to keep it first: the agent is portable and runs from there. `install.sh` downloads nothing and refuses to run as root; it only registers a systemd user service, `forza-tuning-agent.service`, that runs the binary of that folder. `./update.sh` downloads the latest release into the folder, and `./uninstall.sh` removes the service. If you move the folder, run `./install.sh` again.

The Linux scripts are only syntax-checked in CI. They have not been run on a real desktop.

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
- `webSocketPort` (optional, not shown above): leave it at 9998, the only port the site connects to. It exists for development, to run a second agent next to an installed one.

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

To record new packets while driving, set Data Out in the game to port 9997 and run the capture script. It writes the packets to a file, one after the other, and passes each one on to port 9999, so an agent that is running keeps working:

```
pwsh tests/tools/capture-udp.ps1 -Out braking.bin
pwsh tests/tools/replay-fixture.ps1 -Fixture braking.bin
```

Press Ctrl+C to stop the capture, and set Data Out back to port 9999 afterwards. A file with several packets is replayed once, at the pace it was recorded.

### WebSocket protocol (version 2)

JSON text messages, only from the agent to the page.

```json
{ "type": "hello", "agentVersion": "0.3.0", "protocol": 2, "latestVersion": null }
{ "type": "status", "receiving": true }
{ "type": "telemetry", "t": 0, "rpm": 0, "maxRpm": 0, "speedKmh": 0, "gear": 0,
  "powerKw": 0, "torqueNm": 0, "carOrdinal": 0, "carClass": 0, "pi": 0, "drivetrain": 1,
  "suspension": [0,0,0,0], "slipRatio": [0,0,0,0], "slipAngle": [0,0,0,0],
  "tireTemp": [0,0,0,0], "throttle": 0, "brake": 0, "steer": 0,
  "accel": [0,0,0], "velocity": [0,0,0], "angularVelocity": [0,0,0],
  "wheelSpeed": [0,0,0,0], "suspensionM": [0,0,0,0], "suspensionPeak": [0,0,0,0],
  "clutch": 0, "handbrake": 0, "idleRpm": 0, "boost": 0 }
```

- `hello` and `status` are sent when the page connects; `status` again whenever it changes. `receiving` is true while a valid packet arrived in the last second.
- `telemetry` is sent only for packets of a driving session.
- Arrays of four are front left, front right, rear left, rear right. Arrays of three are the car's X (right), Y (up) and Z (forward) axes.
- `suspension` is the normalized travel, 0 to 1. `throttle`, `brake`, `clutch` and `handbrake` are 0 to 1, `steer` is -1 to 1. `gear` 0 is reverse.
- `carClass`: 0 = D, 1 = C, 2 = B, 3 = A, 4 = S1, 5 = S2, 6 = X. `drivetrain`: 0 = FWD, 1 = RWD, 2 = AWD.
- `tireTemp` and `boost` are passed on as the game sends them; their units have not been confirmed.
- `accel` is in m/s² and does not include gravity, `velocity` is in m/s, `angularVelocity` in rad/s (Y is the yaw rate), `wheelSpeed` in rad/s, `suspensionM` in metres from the position at rest.
- `suspensionPeak` is the highest `suspension` of each wheel among the packets received since the previous message. The game sends about 60 packets per second and the page gets 30, so a wheel that hits the bump stop for one packet still shows up.

Version 1 (agents up to 0.2.0) had the `telemetry` fields up to `steer`. The site still accepts it, without the features that need the newer fields.

### Releasing

Pushing a tag such as `v0.1.0` runs `.github/workflows/release.yml`, which tests, publishes both binaries and creates the GitHub release with three files: `ForzaTuningAgent-win-x64.zip`, `ForzaTuningAgent-linux-x64.tar.gz` and `SHA256SUMS`. `build/package.sh` assembles them, and CI runs it on every push. The archive names are part of the contract with `update.bat` and `update.sh` of the versions already installed: do not rename them. The workflows use no secrets, only the automatic `GITHUB_TOKEN`.

## License

MIT. See [LICENSE](LICENSE).
