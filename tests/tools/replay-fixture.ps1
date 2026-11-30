# Development helper: plays the game's part by sending one captured packet to the agent
# over and over, at about 60 packets per second.
#
#   pwsh tests/tools/replay-fixture.ps1                      # full throttle, 10 seconds
#   pwsh tests/tools/replay-fixture.ps1 -Seconds 60 -Fixture fh5-evo8-coasting-3rd-gear.bin
param(
    [string]$Fixture = 'fh5-evo8-full-throttle-1st-gear.bin',
    [int]$Seconds = 10,
    [int]$Port = 9999
)

$ErrorActionPreference = 'Stop'
$bytes = [System.IO.File]::ReadAllBytes((Join-Path $PSScriptRoot "../fixtures/$Fixture"))
$client = [System.Net.Sockets.UdpClient]::new()
$target = [System.Net.IPEndPoint]::new([System.Net.IPAddress]::Loopback, $Port)
$clock = [System.Diagnostics.Stopwatch]::StartNew()
$sent = 0
try {
    while ($clock.Elapsed.TotalSeconds -lt $Seconds) {
        # The timestamp at offset 4 advances like the game's clock.
        [System.BitConverter]::GetBytes([uint32]$clock.ElapsedMilliseconds).CopyTo($bytes, 4)
        [void]$client.Send($bytes, $bytes.Length, $target)
        $sent++
        $wait = $sent * 1000 / 60 - $clock.ElapsedMilliseconds
        if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
    }
}
finally {
    $client.Dispose()
}
Write-Output "Sent $sent packets of $($bytes.Length) bytes to udp://127.0.0.1:$Port."
