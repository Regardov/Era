#requires -Version 7.0
# Compiles the real transport without Unity. Only the two enums and two constants
# referenced from the game's data model are needed for this socket-level check.
$ErrorActionPreference = 'Stop'
$scripts = Join-Path $PSScriptRoot '..\Assets\Era\Scripts'
$transport = Get-Content -LiteralPath (Join-Path $scripts 'CoopTransport.cs') -Raw -Encoding utf8
$data = Get-Content -LiteralPath (Join-Path $scripts 'GameData.cs') -Encoding utf8
$enums = ($data -match '^\s*public enum (Hero|Relic) ') -join "`n"
$constants = ($data -match '^\s*public const int (Protocol|MaxPlayers) ') -join "`n"
Add-Type -TypeDefinition "$transport`nnamespace Era { $enums public static class GameData { $constants } }"

function Wait-CoopCondition([scriptblock]$Test, [string]$Label) {
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    while (-not (& $Test)) {
        if ($timer.ElapsedMilliseconds -gt 4000) { throw "Timeout: $Label" }
        Start-Sleep -Milliseconds 10
    }
}
function Receive-CoopEvent($Transport, [string]$Kind, [string]$Body = '') {
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $eventItem = $null
    while ($timer.ElapsedMilliseconds -lt 4000) {
        while ($Transport.TryDequeue([ref]$eventItem)) {
            if ($eventItem.kind -eq $Kind -and (!$Body -or $Body -ceq $eventItem.text)) { return $eventItem }
        }
        Start-Sleep -Milliseconds 10
    }
    throw "Timeout waiting for $Kind"
}

$server = [Era.CoopTransport]::new()
$first = [Era.CoopTransport]::new()
$second = [Era.CoopTransport]::new()
$returning = [Era.CoopTransport]::new()
try {
    $port = $server.Host(0, $true)
    $first.Join('127.0.0.1', $port)
    $second.Join('127.0.0.1', $port)
    Wait-CoopCondition { $server.PeerCount -eq 2 -and $first.Connected -and $second.Connected } 'two guests'
    $payload = 'Ж' * 50000
    $first.Send($payload)
    $id = (Receive-CoopEvent $server 'message' $payload).peer
    $server.SendTo($id, 'private')
    $null = Receive-CoopEvent $first 'message' 'private'
    $server.Send('shared', $true)
    if ((Receive-CoopEvent $second 'message').text -cne 'shared') { throw 'Private frame leaked to a different guest' }
    $null = Receive-CoopEvent $first 'message' 'shared'
    # Do not drain the guest for more than 80 updates. Only the newest world
    # should be waiting and the ordered message that follows it is a barrier.
    for ($i = 1; $i -le 100; $i++) {
        $server.SendTo($id, "world-$i", $true)
        Start-Sleep -Milliseconds 4
    }
    Start-Sleep -Milliseconds 120
    $server.SendTo($id, 'after-world')
    Start-Sleep -Milliseconds 100
    if ((Receive-CoopEvent $first 'message').text -cne 'world-100') { throw 'Stale snapshot after loading' }
    if ((Receive-CoopEvent $first 'message').text -cne 'after-world') { throw 'Lost control event' }
    $first.Dispose()
    if ((Receive-CoopEvent $server 'disconnected').peer -ne $id) { throw 'Wrong peer disconnected' }
    $returning.Join('127.0.0.1', $port)
    Wait-CoopCondition { $server.PeerCount -eq 2 -and $returning.Connected } 'reconnect'
    $returning.Send('back')
    if ((Receive-CoopEvent $server 'message' 'back').peer -eq $id) { throw 'Stale connection reused' }
    # Simulate one sender outpacing the main thread. The other player must stay connected.
    for ($i = 0; $i -lt 85; $i++) {
        $returning.Send('held')
        Start-Sleep -Milliseconds 3
    }
    Wait-CoopCondition { $server.PeerCount -eq 1 -and $second.Connected } 'isolate the delayed guest'
    $server.Send('continue', $true)
    $null = Receive-CoopEvent $second 'message' 'continue'
    Write-Output "PASS TCP localhost x3, protocol $([Era.GameData]::Protocol), UTF-8 100000 B, private delivery, reconnect, queue isolation"
} finally {
    $first.Dispose()
    $second.Dispose()
    $returning.Dispose()
    $server.Dispose()
}
