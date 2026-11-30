# =====================================================================
#  ChaomiLauncher build script
#  Compiles with the Windows built-in .NET Framework csc.exe; no SDK or
#  extra runtime install is required.
#  Run:  powershell -ExecutionPolicy Bypass -File .\build.ps1
#  Out:  .\bin\ChaomiLauncher.exe
# =====================================================================
$ErrorActionPreference = 'Stop'

$root   = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc    = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "System compiler not found: $csc" }

$outDir = Join-Path $root 'bin'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$out    = Join-Path $outDir 'ChaomiLauncher.exe'

$refs = @(
    'System.Windows.Forms.dll',
    'System.Drawing.dll',
    'System.Management.dll',
    'System.IO.Compression.dll',
    'System.IO.Compression.FileSystem.dll'
) | ForEach-Object { "/reference:$_" }

$src = Join-Path $root 'Program.cs'
$res = Join-Path $root 'douyin.png'
$ico = Join-Path $root 'chaomi.ico'

& $csc /nologo /target:winexe /utf8output /codepage:65001 `
    /win32icon:"$ico" /out:"$out" $refs "/resource:$res" "/resource:$ico" "$src"

if ($LASTEXITCODE -ne 0) { throw "Build failed, exit=$LASTEXITCODE" }
Write-Output ("Built: " + $out)
