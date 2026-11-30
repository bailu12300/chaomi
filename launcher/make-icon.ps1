# =====================================================================
#  Regenerate launcher\chaomi.ico from chaomi-src.png
#  Sizes 16/32/48/256, frames stored as PNG (Vista+ / Win10 compatible).
#  Run:  powershell -ExecutionPolicy Bypass -File .\make-icon.ps1
#  Out:  .\chaomi.ico
# =====================================================================
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcPath = Join-Path $root 'chaomi-src.png'
$icoPath = Join-Path $root 'chaomi.ico'
if (-not (Test-Path $srcPath)) { throw "Source icon not found: $srcPath" }

Add-Type -AssemblyName System.Drawing

$sizes = @(16, 32, 48, 256)
$pngs  = @()

$src = [System.Drawing.Image]::FromFile($srcPath)
foreach ($s in $sizes)
{
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode     = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.PixelOffsetMode   = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.DrawImage($src, 0, 0, $s, $s)
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += ,($ms.ToArray())
    $g.Dispose(); $bmp.Dispose(); $ms.Dispose()
}
$src.Dispose()

$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
# ICONDIR
$bw.Write([UInt16]0)            # reserved
$bw.Write([UInt16]1)            # type: icon
$bw.Write([UInt16]$sizes.Count) # image count

$entrySize = 16
$offset = 6 + $entrySize * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++)
{
    $s   = $sizes[$i]
    $len = $pngs[$i].Length
    $dim = if ($s -eq 256) { 0 } else { $s }   # 0 means 256 in ICO
    $bw.Write([Byte]$dim)       # width
    $bw.Write([Byte]$dim)       # height
    $bw.Write([Byte]0)          # palette count
    $bw.Write([Byte]0)          # reserved
    $bw.Write([UInt16]1)        # color planes
    $bw.Write([UInt16]32)       # bits per pixel
    $bw.Write([UInt32]$len)     # bytes in resource
    $bw.Write([UInt32]$offset)   # offset
    $offset += $len
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Flush(); $bw.Close()

Write-Output ("Built: " + $icoPath)
