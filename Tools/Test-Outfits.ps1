$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$folder=Join-Path $root 'Artifacts\Outfits'
[void][IO.Directory]::CreateDirectory($folder)
$report=Join-Path $folder 'outfits.json'
$log=Join-Path $folder 'player.log'
$views='front','back','side','crouch','slide','jump'
if(Test-Path -LiteralPath $report){Remove-Item -LiteralPath $report}
$arguments=@('--smoke-tailoring','-job-worker-count','1','-screen-width','1600','-screen-height','900',
    '-screen-fullscreen','0','--capture-folder',"`"$folder`"",'-logFile',"`"$log`"")
$start=[DateTime]::UtcNow
$player=Start-Process -FilePath (Join-Path $root 'Builds\Windows\Era.exe') -ArgumentList $arguments -WindowStyle Hidden -PassThru
try {
    if(-not $player.WaitForExit(65000)){throw "Outfit review timed out. See $log"}
    if(-not (Test-Path -LiteralPath $report)){throw "Missing outfit report. See $log"}
    $result=Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    if($player.ExitCode -ne 0 -or -not $result.ok -or $result.errors -ne 0 -or
       $result.dressed -ne 3 -or $result.captures -ne $views.Count -or $result.samples.Count -ne 18){
        throw "Outfit review failed. See $report and $log"
    }
    foreach($name in $views){
        $shot=Get-Item -LiteralPath (Join-Path $folder "$name.png")
        if($shot.LastWriteTimeUtc -lt $start -or $shot.Length -lt 10000){throw "Missing or empty view $name"}
    }
    Write-Output "PASS Outfits $($result.version) heroes=$($result.dressed) captures=$($result.captures) errors=$($result.errors) $folder"
} finally {
    if(-not $player.HasExited){Stop-Process -Id $player.Id}
}
