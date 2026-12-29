$ErrorActionPreference = 'Stop'
$eraRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$eraFolder = Join-Path $eraRoot 'Artifacts/Bestiary'
$eraReport = Join-Path $eraFolder 'bestiary.json'
$eraLog = Join-Path $eraFolder 'player.log'
New-Item -ItemType Directory -Force -Path $eraFolder | Out-Null

# Derive the required section count from the library so missing socket meshes fail this test.
$eraSource = Join-Path $eraRoot 'Assets/Era/Resources/Creatures034/Regalia.bytes'
$eraReader = [IO.BinaryReader]::new([IO.File]::OpenRead($eraSource))
try {
    if ($eraReader.ReadUInt32() -ne 0x34334345) { throw 'Unexpected creature library format.' }
    $eraSections = $eraReader.ReadUInt16()
    $eraActors = @{}
    for ($i = 0; $i -lt $eraSections; $i++) {
        $role = $eraReader.ReadString()
        $joint = $eraReader.ReadString()
        $triangles = $eraReader.ReadUInt16()
        if (-not $role -or -not $joint -or -not $triangles) { throw "Empty section at index $i." }
        if (-not $eraActors.ContainsKey($role)) { $eraActors[$role] = @{} }
        if ($eraActors[$role].ContainsKey($joint)) { throw "Duplicate socket $joint on $role." }
        $eraActors[$role][$joint] = $triangles
        # Each triangle has five surface bytes and nine signed 16-bit coordinates.
        $eraReader.BaseStream.Position += 23 * $triangles
    }
    if ($eraActors.Count -ne 23 -or $eraReader.BaseStream.Position -ne $eraReader.BaseStream.Length) {
        throw 'Incomplete creature library.'
    }
} finally { $eraReader.Dispose() }

$eraPages = 1..6 | ForEach-Object { Join-Path $eraFolder "bestiary-$_.png" }
foreach ($path in @($eraReport, $eraLog) + $eraPages) {
    if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path }
}
$eraArgs = @('--smoke-bestiary', '-job-worker-count', '1', '-screen-width', '1600', '-screen-height', '900',
             '-screen-fullscreen', '0', '--capture-folder', ('"' + $eraFolder + '"'), '-logFile', ('"' + $eraLog + '"'))
$eraProcess = Start-Process -FilePath (Join-Path $eraRoot 'Builds/Windows/Era.exe') -ArgumentList $eraArgs -WindowStyle Hidden -PassThru
try {
    if (-not $eraProcess.WaitForExit(65000)) { throw "Bestiary check timed out. See $eraLog" }
    if (-not (Test-Path -LiteralPath $eraReport)) { throw "Missing bestiary report. See $eraLog" }
    $result = Get-Content -LiteralPath $eraReport -Raw | ConvertFrom-Json
    if ($eraProcess.ExitCode -ne 0 -or -not $result.ok -or $result.errors -ne 0 -or
        $result.actors -ne $eraActors.Count -or $result.sections -ne $eraSections -or $result.pages -ne $eraPages.Count) {
        throw "Bestiary check failed. See $eraReport and $eraLog"
    }
    if (Select-String -LiteralPath $eraLog -Pattern 'Shader error|Exception|ERROR' -Quiet) {
        throw "Player errors in $eraLog"
    }
    foreach ($path in $eraPages) {
        $png = [IO.File]::ReadAllBytes($path)
        # PNG signature, IHDR marker and 1600 x 900 size from FrameCapture.
        if ($png.Length -lt 24 -or [BitConverter]::ToString($png, 0, 24) -ne
            '89-50-4E-47-0D-0A-1A-0A-00-00-00-0D-49-48-44-52-00-00-06-40-00-00-03-84') {
            throw "Invalid bestiary capture at $path"
        }
    }
    Write-Output "PASS Bestiary v$($result.version) with $($result.actors) actors, $eraSections sections, $($result.pages) pages at $eraFolder"
} finally {
    if (-not $eraProcess.HasExited) { Stop-Process -Id $eraProcess.Id }
}
