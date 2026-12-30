param([string]$BuildDirectory='Builds/Windows')
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$folder=Join-Path $root 'Artifacts\Craft'
[void][IO.Directory]::CreateDirectory($folder)
$report=Join-Path $folder 'craft.json'
$log=Join-Path $folder 'player.log'
$views='camera','strikes'
if(Test-Path -LiteralPath $report){Remove-Item -LiteralPath $report}
$arguments=@('--smoke-craft','-job-worker-count','1','-screen-width','1600','-screen-height','900',
    '-screen-fullscreen','0','--capture-folder',"`"$folder`"",'-logFile',"`"$log`"")
$start=[DateTime]::UtcNow
$player=Start-Process -FilePath (Join-Path (Join-Path $root $BuildDirectory) 'Era.exe') -ArgumentList $arguments -WindowStyle Hidden -PassThru
try {
    if(-not $player.WaitForExit(65000)){throw "Craft review timed out. See $log"}
    if(-not (Test-Path -LiteralPath $report)){throw "Missing camera and combat report. See $log"}
    $result=Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    if($player.ExitCode -ne 0 -or -not $result.ok -or $result.errors -ne 0 -or
       -not $result.slide -or -not $result.outside -or -not $result.released -or $result.marks -ne 2){
        throw "Craft review failed. See $report and $log"
    }
    foreach($name in $views){
        $shot=Get-Item -LiteralPath (Join-Path $folder "$name.png")
        if($shot.LastWriteTimeUtc -lt $start -or $shot.Length -lt 10000){throw "Missing or empty view $name"}
    }
    Write-Output "PASS Craft $($result.version) wall=$($result.distance) released=$($result.restored) slide=$($result.slide) marks=$($result.marks) errors=$($result.errors) $folder"
} finally {
    if(-not $player.HasExited){Stop-Process -Id $player.Id}
}
