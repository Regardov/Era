$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$folder = Join-Path $root 'Artifacts/Grove'
$exe = Join-Path $root 'Builds/Windows/Era.exe'
New-Item -ItemType Directory -Force -Path $folder | Out-Null
$captures = @('grove.json','phase-1.png','phase-2.png','phase-3.png','inventory.png','defeat.png')
foreach ($quality in 'normal','low') {
    foreach ($pose in 'run','turn','jump','cast','hit','down') { $captures += "$quality-$pose.png" }
}
foreach ($capture in $captures) {
    $file = Join-Path $folder $capture
    if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
}
$arguments = @('--smoke-grove','-screen-width','1600','-screen-height','900','-screen-fullscreen','0','-job-worker-count','1','--capture-folder',"`"$folder`"",'-logFile',"`"$folder\player.log`"")
$player = Start-Process -FilePath $exe -ArgumentList $arguments -WindowStyle Hidden -PassThru
try {
    if (-not $player.WaitForExit(60000)) { throw "Grove test timed out. See $folder/player.log" }
    foreach ($capture in $captures) {
        if ((Get-Item -LiteralPath (Join-Path $folder $capture)).Length -lt 1) { throw "Empty file $capture" }
    }
    $report = Get-Content -LiteralPath (Join-Path $folder 'grove.json') -Raw | ConvertFrom-Json
    if ($player.ExitCode -ne 0 -or -not $report.ok -or $report.seed -ne 7341 -or $report.icons -ne 8 -or $report.stagesShown -ne 3 -or -not $report.defeat -or $report.motionSets -ne 2 -or $report.errors -ne 0 -or $report.normalMs -le 0 -or $report.reducedMs -le 0) {
        throw "Grove check failed $($report | ConvertTo-Json -Compress)"
    }
    Write-Output "PASS Grove v$($report.version) seed $($report.seed), 8 drops, 3 phases, defeat, motion at both settings, camera pass $($report.normalMs) / $($report.reducedMs) ms"
} finally {
    if (-not $player.HasExited) { Stop-Process -Id $player.Id }
}
