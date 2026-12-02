# =====================================================================
#  Package the Leonida runtime into the launcher's green-portable layout.
#  Copies only the files a shipped build needs (no cargo intermediates,
#  no sources, no SDK DLLs) into <bin>\mandy\ so the launcher can run from
#  the exe's own folder without a local source tree or Rust toolchain.
#
#  Run:  powershell -ExecutionPolicy Bypass -File .\package-runtime.ps1
#  Out:  .\bin\mandy\  (mirrors the scripts' relative layout)
# =====================================================================
$ErrorActionPreference = 'Stop'

$root    = Split-Path -Parent $MyInvocation.MyCommand.Path
$source  = if ($env:LEONIDA_SRC) { $env:LEONIDA_SRC } else { 'E:\mandy-port' }
$outDir  = Join-Path $root 'bin\mandy'

# Runtime-required files, relative to the mandy-port root.
$files = @(
    'scripts\play-d3d12.ps1',
    'd3d12\scripts\play-nvidia.ps1',
    'd3d12\scripts\rt_off_hashes.txt',
    'd3d12\leonida.example.toml',
    'd3d12\target\diag\leonida.exe',
    'd3d12\target\diag\built-with.txt',
    'd3d12\target\diag\D3D12\D3D12Core.dll',
    'd3d12\target\diag\D3D12\microsoft-d3d12-license.txt'
)

if (-not (Test-Path $source)) { throw "Source mandy-port root not found: $source" }

# Clear the previous portable runtime so stale files do not linger.
if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$copied = 0
foreach ($rel in $files) {
    $src = Join-Path $source $rel
    if (-not (Test-Path $src)) { throw "Missing required runtime file: $src" }
    $dst = Join-Path $outDir $rel
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst) | Out-Null
    Copy-Item $src $dst -Force
    $copied++
    Write-Output ("  + {0}  ({1:N0} bytes)" -f $rel, (Get-Item $dst).Length)
}

$size = (Get-ChildItem $outDir -Recurse -File | Measure-Object Length -Sum).Sum
Write-Output ("Packaged runtime: {0} files, {1:N1} MB -> {2}" -f $copied, ($size / 1MB), $outDir)
