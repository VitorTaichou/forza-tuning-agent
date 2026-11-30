# Development helper: records the packets the game sends, to use them as test fixtures.
#
# The game sends Data Out to one address only, and the agent already listens on 9999. So this
# script listens on another port, writes every 324-byte packet to a file, one after the other,
# and passes each packet on to the agent, which keeps working while the capture runs.
#
#   1. In the game, set Data Out to 127.0.0.1, port 9997.
#   2. pwsh tests/tools/capture-udp.ps1 -Out braking.bin
#   3. Drive. Press Ctrl+C to stop.
#   4. Set Data Out back to port 9999.
#
#   pwsh tests/tools/capture-udp.ps1 -Out dyno.bin -Seconds 30     # stops by itself
#   pwsh tests/tools/capture-udp.ps1 -Out idle.bin -ForwardPort 0  # does not pass packets on
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [int]$Port = 9997,
    [int]$ForwardPort = 9999,
    [int]$Seconds = 0,
    # Also records the packets sent while the game is paused or in a menu (IsRaceOn 0).
    [switch]$IncludePaused
)

$ErrorActionPreference = 'Stop'
$packetSize = 324

if ($Port -eq $ForwardPort) { throw 'Port and ForwardPort must be different.' }

$path = [System.IO.Path]::GetFullPath($Out, (Get-Location).Path)
$loopback = [System.Net.IPAddress]::Loopback
$listener = [System.Net.Sockets.UdpClient]::new([System.Net.IPEndPoint]::new($loopback, $Port))
$listener.Client.ReceiveTimeout = 250
$sender = $null
$target = $null
if ($ForwardPort -gt 0) {
    $sender = [System.Net.Sockets.UdpClient]::new()
    $target = [System.Net.IPEndPoint]::new($loopback, $ForwardPort)
}
$file = [System.IO.File]::Create($path)
$clock = [System.Diagnostics.Stopwatch]::StartNew()
$remote = [System.Net.IPEndPoint]::new([System.Net.IPAddress]::Any, 0)
$recorded = 0
$paused = 0
$otherSize = 0

Write-Output "Listening on udp://127.0.0.1:$Port. Writing to $path. Press Ctrl+C to stop."
try {
    while ($Seconds -le 0 -or $clock.Elapsed.TotalSeconds -lt $Seconds) {
        try {
            $bytes = $listener.Receive([ref]$remote)
        }
        catch [System.Net.Sockets.SocketException] {
            # Nothing arrived within the timeout: go around, so that Ctrl+C is noticed.
            continue
        }
        if ($null -ne $sender) { [void]$sender.Send($bytes, $bytes.Length, $target) }
        if ($bytes.Length -ne $packetSize) { $otherSize++; continue }
        if (-not $IncludePaused -and [System.BitConverter]::ToInt32($bytes, 0) -eq 0) { $paused++; continue }
        $file.Write($bytes, 0, $bytes.Length)
        $recorded++
    }
}
finally {
    $file.Dispose()
    $listener.Dispose()
    if ($null -ne $sender) { $sender.Dispose() }
    Write-Output "Recorded $recorded packets ($($recorded * $packetSize) bytes) in $path."
    if ($paused -gt 0) { Write-Output "Left out $paused packets sent while the game was paused." }
    if ($otherSize -gt 0) { Write-Output "Left out $otherSize packets that were not $packetSize bytes long." }
}
