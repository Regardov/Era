# Offline audit. Does not import or modify source or Unity textures.
param([string]$OutputDirectory = (Join-Path $PSScriptRoot '../Artifacts/ItemIcons'))
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$art = Join-Path $root 'ArtSource/Items/v0.31'
$resources = Join-Path $root 'Assets/Era/Resources/Items/v031'
$scripts = Join-Path $root 'Assets/Era/Scripts'

Add-Type -AssemblyName System.Drawing
if (-not ('EraSilhouette' -as [type])) {
    $refs = if ($PSVersionTable.PSEdition -eq 'Core') {
        [Drawing.Bitmap].Assembly.Location, [Drawing.Color].Assembly.Location, [System.Runtime.InteropServices.Marshal].Assembly.Location
    } else { 'System.Drawing.dll' }
    Add-Type -ReferencedAssemblies $refs -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public class EraSilhouette
{
    readonly bool[] mask = new bool[54*54];
    public int minX=256,minY=256,maxX=-1,maxY=-1,visible,transparent,fringe,isolated,covered,border;
    public EraSilhouette(Bitmap icon)
    {
        if (icon.Width != 256 || icon.Height != 256) throw new ArgumentException("Expected 256 x 256");
        var rect = new Rectangle(0,0,256,256);
        var data = icon.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        byte[] pixels = new byte[256*256*4];
        try { Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); }
        finally { icon.UnlockBits(data); }
        int[] alpha = new int[mask.Length], samples = new int[mask.Length];
        for (int y=0;y<256;y++) for (int x=0;x<256;x++)
        {
            byte a=pixels[(y*256+x)*4+3];
            if (a==0) transparent++;
            else if (x<3 || y<3 || x>=253 || y>=253) border++;
            if (a>12)
            {
                visible++;
                minX=Math.Min(minX,x); maxX=Math.Max(maxX,x);
                minY=Math.Min(minY,y); maxY=Math.Max(maxY,y);
            }
            // Separate faint pixels well outside the opaque part from normal edge smoothing.
            else if (a>0)
            {
                fringe++;
                bool near=false;
                for(int yy=Math.Max(y-3,0); yy<=Math.Min(y+3,255) && !near; yy++)
                    for(int xx=Math.Max(x-3,0); xx<=Math.Min(x+3,255); xx++)
                        if (pixels[(yy*256+xx)*4+3]>127) { near=true; break; }
                if (!near) isolated++;
            }
            // Average source alpha in each cell of a 54 px HUD grid.
            int at=(y*54/256)*54+x*54/256;
            alpha[at]+=a; samples[at]++;
        }
        for(int i=0;i<mask.Length;i++)
            if (alpha[i]>=128*samples[i]) { mask[i]=true; covered++; }
    }
    public double Similarity(EraSilhouette other)
    {
        int overlap=0;
        for(int i=0;i<mask.Length;i++) if (mask[i] && other.mask[i]) overlap++;
        return (double)overlap/(covered+other.covered-overlap);
    }
}
'@
}

function Read-EraArtworkManifest([string]$FileName) {
    $records = @{}
    foreach ($entry in (Get-Content (Join-Path $art $FileName) -Raw -Encoding UTF8 | ConvertFrom-Json).items) {
        $records.Add($entry.item, $entry)
    }
    if ($records.Count -ne 116) { throw "Expected 116 distinct entries in $FileName" }
    return $records
}

# These expressions follow the compact enum and D(...) declarations in ItemCatalog.
# A changed layout should fail explicitly rather than silently dropping items.
$catalog = Get-Content (Join-Path $scripts 'ItemCatalog.cs') -Raw -Encoding UTF8
$library = Get-Content (Join-Path $scripts 'IconLibrary.cs') -Raw -Encoding UTF8
$names = [regex]::Match($catalog, 'enum ItemId\s*\{([^}]+)').Groups[1].Value.Trim() -split '\s*,\s*'
$disabled = [regex]::Match($catalog, 'bool IsAvailable\(int item\)([^}]+)').Groups[1].Value
$retired = [regex]::Matches($disabled, 'case ItemId\.(\w+)') | ForEach-Object { $_.Groups[1].Value }
$definitions = [regex]::Matches($catalog, 'D\("([^"]*)","([^"]*)","([^"]*)","([^"]*)",([UREML]),')
$catalogue = Get-Content (Join-Path $art 'catalogue.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$provided = [regex]::Match($library, 'UserSuppliedObjects\s*=\s*\{([^}]+)').Groups[1].Value.Trim() -replace 'ItemId\.','' -split '\s*,\s*'
if (($library -replace '\s+','') -cnotmatch 'ItemResourcePath\(intitem\)=>"Items/"\+\(ItemCatalog\.IsAvailable\(item\)\?"v031/":"v025/"\)\+\(ItemId\)item;') {
    throw 'Check active and retired resource paths in IconLibrary before auditing the v031 textures'
}
if ($names.Count -ne 129 -or $definitions.Count -ne 129 -or $catalogue.Count -ne 129 -or $retired.Count -ne 13 -or $provided.Count -ne 50) {
    throw 'Check ItemCatalog and IconLibrary against the expected 129 IDs, 13 retired, 50 provided'
}
$manifest = Read-EraArtworkManifest 'manifest.json'
$runtime = Read-EraArtworkManifest 'runtime-manifest.json'
$regions = @{}
$hashes = @{}
$guids = @{}
$shapes = @{}
$rows = for ($i=0; $i -lt $names.Count; $i++) {
    $id = $names[$i]
    $definition = $definitions[$i].Groups
    $record = $catalogue[$i]
    $active = $id -cnotin $retired
    if ($record.item -cne $id -or $record.available -ne $active -or $record.name -cne $definition[1].Value -or
        $record.nameRu -cne $definition[2].Value -or $record.effect -cne $definition[3].Value -or $record.effectRu -cne $definition[4].Value) {
        throw "ItemCatalog and catalogue.json disagree at #$i $id"
    }
    if (-not $active) { continue }
    $entry = $manifest[$id]
    $final = $runtime[$id]
    $kind = if ($id -cin $provided) { 'provided' } else { 'generated' }
    $rect = $entry.rect -join ' '
    if ($entry.item -cne $id -or $final.item -cne $id -or $entry.kind -cne $kind -or $final.kind -cne $kind -or
        $entry.source -cne $final.source -or $entry.sha256 -ne $final.sha256 -or $rect -ne ($final.rect -join ' ')) {
        throw "Bad source mapping for $id"
    }
    $regions.Add("$($entry.source) $rect", $id)
    $source = Join-Path $art $entry.source
    $png = Join-Path $resources "$id.png"
    $archived = Join-Path $art "Runtime/$id.png"
    $hash = (Get-FileHash -LiteralPath $png -Algorithm SHA256).Hash
    if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $entry.sha256 -or $hash -ne $final.runtimeSha256 -or
        (Get-FileHash -LiteralPath $archived -Algorithm SHA256).Hash -ne $hash) { throw "Artwork checksum mismatch for $id" }
    $hashes.Add($hash,$id)
    $meta = Get-Content -LiteralPath "$png.meta" -Raw
    $guid = [regex]::Match($meta,'(?m)^guid: ([a-f0-9]{32})\s*$').Groups[1].Value
    if (!$guid -or $meta -notmatch 'alphaIsTransparency: 1' -or $meta -notmatch 'isReadable: 1') { throw "Bad import settings for $id" }
    $guids.Add($guid,$id)
    $bitmap = [Drawing.Bitmap]::new($png)
    try { $shape = [EraSilhouette]::new($bitmap) } finally { $bitmap.Dispose() }
    if ($shape.border -or $shape.visible -lt 3277 -or $shape.transparent -lt 26215 -or
        [Math]::Abs($shape.minX+$shape.maxX-255) -ge 52 -or [Math]::Abs($shape.minY+$shape.maxY-255) -ge 52) {
        throw "Check edges, opacity or centering of $id"
    }
    $shapes.Add($id,$shape)
    [pscustomobject]@{
        id=$i; item=$id; nameRu=$record.nameRu; rank='UREML'.IndexOf($definition[5].Value)
        source=$entry.source; region=$rect; runtimeSha256=$hash.ToLowerInvariant()
        padding=(@($shape.minX,$shape.minY,(255-$shape.maxX),(255-$shape.maxY)) | Measure-Object -Minimum).Minimum
        faint=$shape.fringe; isolated=$shape.isolated; covered54=$shape.covered; closest=''; iou=0.0
    }
}
if ($rows.Count -ne 116 -or @(Get-ChildItem -LiteralPath $resources -Filter '*.png').Count -ne 116) {
    throw 'Expected 116 active items and runtime textures'
}
$similarPairs = 0
for ($i=0; $i -lt $rows.Count; $i++) {
    $one = $rows[$i]
    for ($j=$i+1; $j -lt $rows.Count; $j++) {
        $two = $rows[$j]
        $overlap = $shapes[$one.item].Similarity($shapes[$two.item])
        if ($overlap -ge 0.85) { $similarPairs++ }
        if ($overlap -gt $one.iou) { $one.iou = $overlap; $one.closest = $two.item }
        if ($overlap -gt $two.iou) { $two.iou = $overlap; $two.closest = $one.item }
    }
}
foreach ($row in $rows) { $row.iou = $row.iou.ToString('0.0000',[Globalization.CultureInfo]::InvariantCulture) }

# Same 5 columns, 6 rows per page and rarity ordering as GameHud.ItemCatalogue.
# The icons use the 54 px inventory slot with its 2 px rarity border.
$null = New-Item -ItemType Directory -Force -Path $OutputDirectory
$output = (Resolve-Path -LiteralPath $OutputDirectory).Path
$sheet = [Drawing.Bitmap]::new(1416,1932)
$canvas = [Drawing.Graphics]::FromImage($sheet)
$canvas.Clear([Drawing.Color]::FromArgb(14,22,28))
$canvas.InterpolationMode = 'Bilinear'
$canvas.PixelOffsetMode = 'Half'
$canvas.TextRenderingHint = 'AntiAliasGridFit'
$heading = [Drawing.Font]::new('Segoe UI',22,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel)
$label = [Drawing.Font]::new('Segoe UI',15,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel)
$detail = [Drawing.Font]::new('Consolas',13,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
$ink = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(240,235,214))
$subtle = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(155,173,179))
$slot = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(31,46,56))
$frame = [Drawing.SolidBrush]::new([Drawing.Color]::Black)
$colors = '#1AE04F','#1A99FF','#C214FF','#FF3866','#FFBA0F'
try {
    $canvas.DrawString('ERA   /   Seven Realms',$heading,$ink,24,17)
    $canvas.DrawString('116 ITEMS    /    HUD 54 x 54 px    /    1600 x 900    /    100%',$detail,$subtle,910,26)
    $at=0
    foreach ($row in ($rows | Sort-Object rank,id)) {
        $page=[int][Math]::Floor($at/30)
        $y=60+468*$page
        if ($at%30 -eq 0) {
            $canvas.DrawLine([Drawing.Pens]::DarkSlateGray,106,$y+9,1384,$y+9)
            $canvas.DrawString(('PAGE  0'+($page+1)),$detail,$subtle,25,$y)
        }
        $x=28+($at%5)*274
        $y+=34+([int][Math]::Floor(($at%30)/5))*72
        $frame.Color=[Drawing.ColorTranslator]::FromHtml($colors[$row.rank])
        $canvas.FillRectangle($frame,$x-2,$y-2,58,58)
        $canvas.FillRectangle($slot,$x,$y,54,54)
        $bitmap = [Drawing.Bitmap]::new((Join-Path $resources ($row.item+'.png')))
        try { $canvas.DrawImage($bitmap,$x,$y,54,54) } finally { $bitmap.Dispose() }
        $canvas.DrawString($row.nameRu,$label,$ink,$x+64,$y+5)
        $canvas.DrawString(('#{0:D3}  {1}' -f $row.id,$row.item),$detail,$subtle,$x+65,$y+31)
        $at++
    }
    $sheet.Save((Join-Path $output 'Inventory.png'),[Drawing.Imaging.ImageFormat]::Png)
} finally {
    foreach ($obj in $frame,$slot,$subtle,$ink,$detail,$label,$heading,$canvas,$sheet) { $obj.Dispose() }
}
$csvOptions = if ($PSVersionTable.PSVersion.Major -lt 6) { @{NoTypeInformation=$true} } else { @{} }
$rows | Export-Csv (Join-Path $output 'Inventory.csv') -Encoding UTF8 @csvOptions
Write-Output "PASS ItemIconAudit: $($rows.Count) active IDs, $($retired.Count) retired, $($hashes.Count) distinct PNGs, $similarPairs pairs at IoU >= 0.85. Reports in $output"
