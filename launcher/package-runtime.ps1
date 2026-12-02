# =====================================================================
#  Package the Darner runtime into the launcher green-portable layout.
#  Copies only the files a shipped build needs into <bin>\darner\ so the
#  launcher can run from the exe own folder without a local source tree.
#
#  Source: the extracted Darner Fullscreen payload folder. Override with
#  $env:DARNER_SRC. The 614 Agility SDK (D3D12Core.dll) is bundled from
#  assets\D3D12; DLSS / FSR are fetched on first run.
#
#  Run:  powershell -ExecutionPolicy Bypass -File .\package-runtime.ps1
#  Out:  .\bin\darner\
# =====================================================================
$ErrorActionPreference = 'Stop'

$root    = $PSScriptRoot
$source  = if ($env:DARNER_SRC) { $env:DARNER_SRC } else { 'E:\victory-src\darner\outer\Darner-Fullscreen\payload' }
$outDir  = Join-Path $root 'bin\darner'

$files = @(
    'darner-heap-twin-reflections.exe',
    'Run.ps1',
    'Play.cmd',
    'Prewarm.cmd',
    'Get-DLSS.cmd',
    'LICENSE'
)

if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

# Agility SDK 1.614 (D3D12Core.dll): Win10 自带 D3D12 只到 SM 6.5, 翻译 shader 需要 6.6;
# 内置 614 运行时让 Win10 也能加载 6.6。版本必须是 614 — 618/620 会被 D3D12 拒绝(0x887E0003)。
$agility = Join-Path $root 'assets\D3D12\D3D12Core.dll'
if (Test-Path $agility) {
    $agDir = Join-Path $outDir 'D3D12'
    New-Item -ItemType Directory -Force -Path $agDir | Out-Null
    Copy-Item $agility (Join-Path $agDir 'D3D12Core.dll') -Force
    $agLen = (Get-Item (Join-Path $agDir 'D3D12Core.dll')).Length
    Write-Output ("  + D3D12\D3D12Core.dll (Agility SDK 1.614, " + $agLen.ToString('N0') + " bytes)")
} else {
    Write-Output "  ! 未找到内置 Agility SDK: $agility (Win10 需首跑 darner get-d3d12 联网拉取)"
}

if (-not (Test-Path $source)) {
    Write-Output "[shell] Darner payload source not found: $source"
    Write-Output "        Created empty bin\darner\ placeholder; run this again after wrapping the Darner runtime."
    return
}

$copied = 0
foreach ($rel in $files) {
    $src = Join-Path $source $rel
    if (-not (Test-Path $src)) { Write-Output "  ! missing optional runtime file: $rel"; continue }
    $dst = Join-Path $outDir $rel
    $parent = Split-Path -Parent $dst
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
    Copy-Item $src $dst -Force
    $copied++
    $len = (Get-Item $dst).Length
    Write-Output ("  + " + $rel + "  (" + $len.ToString('N0') + " bytes)")
}

$size = (Get-ChildItem $outDir -Recurse -File | Measure-Object Length -Sum).Sum
Write-Output ("Packaged runtime: " + $copied + " files, " + ($size / 1MB).ToString('N1') + " MB -> " + $outDir)
