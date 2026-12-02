# =====================================================================
#  Build the green-portable release zip: ChaomiLauncher.exe + mandy\ runtime.
#  Run after build.ps1 and package-runtime.ps1.
#  Out: .\bin\ChaomiLauncher-<tag>.zip  (top folder: ChaomiLauncher\)
# =====================================================================
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$bin  = Join-Path $root 'bin'
$exe  = Join-Path $bin 'ChaomiLauncher.exe'
$mandy = Join-Path $bin 'mandy'

if (-not (Test-Path $exe)) { throw "Launcher exe not found: $exe (run build.ps1 first)" }
if (-not (Test-Path $mandy)) { throw "Portable runtime not found: $mandy (run package-runtime.ps1 first)" }

# Tag mirrors Program.cs LauncherTag; keep it in one place by reading it there.
$src = Get-Content (Join-Path $root 'Program.cs') -Raw
if ($src -match 'LauncherTag\s*=\s*"([^"]+)"') { $tag = $Matches[1] } else { $tag = 'release' }
$zip = Join-Path $bin ("ChaomiLauncher-{0}.zip" -f $tag)

$stage = Join-Path $env:TEMP ("chaomi-release-" + [Guid]::NewGuid().ToString('N'))
$stageRoot = Join-Path $stage 'ChaomiLauncher'
New-Item -ItemType Directory -Force -Path $stageRoot | Out-Null
Copy-Item $exe (Join-Path $stageRoot 'ChaomiLauncher.exe') -Force
Copy-Item $mandy (Join-Path $stageRoot 'mandy') -Recurse -Force

if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $stageRoot -DestinationPath $zip -CompressionLevel Optimal
Remove-Item $stage -Recurse -Force

$size = (Get-Item $zip).Length
Write-Output ("Release zip: {0}  ({1:N1} MB)" -f $zip, ($size / 1MB))
