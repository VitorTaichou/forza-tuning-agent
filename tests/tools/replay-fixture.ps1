# Development helper: plays the game's part by sending captured packets to the agent.
#
# A file with one packet (324 bytes) is sent over and over, at about 60 packets per second,
# with the timestamp advancing like the game's clock. A file with several packets, as written
# by capture-udp.ps1, is played once in order, at the pace of the timestamps in the packets.
#
#   pwsh tests/tools/replay-fixture.ps1                      # full throttle, 10 seconds
#   pwsh tests/tools/replay-fixture.ps1 -Seconds 60 -Fixture fh5-evo8-coasting-3rd-gear.bin
#   pwsh tests/tools/replay-fixture.ps1 -Fixture C:\captures\braking.bin -Port 9997
#   pwsh tests/tools/replay-fixture.ps1 -Fixture C:\captures\braking.bin -Loop -Seconds 120
param(
    # A file name under tests/fixtures, or the path of any capture.
    [string]$Fixture = 'fh5-evo8-full-throttle-1st-gear.bin',
    # One packet: how long to send it. Several packets: only used with -Loop.
    [int]$Seconds = 10,
    [int]$Port = 9999,
    # Several packets: start again at the end, until -Seconds have passed.
    [switch]$Loop
)

$ErrorActionPreference = 'Stop'
$packetSize = 324
# A gap between two packets longer than this (a pause in the game) is not waited for.
$maxGapMs = 100

$path = if (Test-Path -LiteralPath $Fixture -PathType Leaf) { $Fixture } else { Join-Path $PSScriptRoot "../fixtures/$Fixture" }
$bytes = [System.IO.File]::ReadAllBytes($path)
if ($bytes.Length -eq 0 -or $bytes.Length % $packetSize -ne 0) {
    throw "$path is not a sequence of $packetSize-byte packets."
}
$count = $bytes.Length / $packetSize

$client = [System.Net.Sockets.UdpClient]::new()
$target = [System.Net.IPEndPoint]::new([System.Net.IPAddress]::Loopback, $Port)
$clock = [System.Diagnostics.Stopwatch]::StartNew()
$sent = 0
try {
    if ($count -eq 1) {
        while ($clock.Elapsed.TotalSeconds -lt $Seconds) {
            # The timestamp at offset 4 advances like the game's clock.
            [System.BitConverter]::GetBytes([uint32]$clock.ElapsedMilliseconds).CopyTo($bytes, 4)
            [void]$client.Send($bytes, $bytes.Length, $target)
            $sent++
            $wait = $sent * 1000 / 60 - $clock.ElapsedMilliseconds
            if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
        }
    }
    else {
        $packet = [byte[]]::new($packetSize)
        $due = 0.0
        do {
            $previous = $null
            for ($i = 0; $i -lt $count; $i++) {
                if ($Loop -and $clock.Elapsed.TotalSeconds -ge $Seconds) { break }
                [System.Array]::Copy($bytes, $i * $packetSize, $packet, 0, $packetSize)
                $stamp = [System.BitConverter]::ToUInt32($packet, 4)
                if ($null -ne $previous) {
                    $gap = [double]$stamp - [double]$previous
                    if ($gap -lt 0) { $gap = 0 }
                    if ($gap -gt $maxGapMs) { $gap = $maxGapMs }
                    $due += $gap
                }
                else {
                    $due += 1000 / 60
                }
                $previous = $stamp
                $wait = $due - $clock.Elapsed.TotalMilliseconds
                if ($wait -ge 1) { Start-Sleep -Milliseconds ([int]$wait) }
                [void]$client.Send($packet, $packet.Length, $target)
                $sent++
            }
        } while ($Loop -and $clock.Elapsed.TotalSeconds -lt $Seconds)
    }
}
finally {
    $client.Dispose()
}
Write-Output "Sent $sent packets of $packetSize bytes to udp://127.0.0.1:$Port."
