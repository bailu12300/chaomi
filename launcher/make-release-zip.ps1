# =====================================================================
#  Build the green-portable release: ChaomiLauncher-Darner.exe + darner\
#  runtime. Run after build.ps1 (and after bin\darner runtime is staged).
#
#  Outputs:
#    .\bin\ChaomiLauncher-Darner-<tag>.zip  (top folder: ChaomiLauncher-Darner\)
#    .\bin\artifacts\ChaomiLauncher-Darner.exe  (bare exe for the in-app
#    self-update download / overwrite path)
# =====================================================================
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$bin  = Join-Path $root 'bin'
$exe  = Join-Path $bin 'ChaomiLauncher-Darner.exe'
$rt   = Join-Path $bin 'darner'

if (-not (Test-Path $exe)) { throw "Launcher exe not found: $exe (run build.ps1 first)" }
if (-not (Test-Path $rt))  { throw "Portable runtime not found: $rt (stage bin\darner)" }

# Tag mirrors Program.cs LauncherTag; keep it in one place by reading it there.
$src = Get-Content (Join-Path $root 'Program.cs') -Raw
if ($src -match 'LauncherTag\s*=\s*"([^"]+)"') { $tag = $Matches[1] } else { $tag = 'release' }

# Bare exe attachment (self-update downloads this and overwrites in place).
$artDir  = Join-Path $bin 'artifacts'
New-Item -ItemType Directory -Force -Path $artDir | Out-Null
$bareExe = Join-Path $artDir 'ChaomiLauncher-Darner.exe'
Copy-Item $exe $bareExe -Force

# Assemble the green portable package in a temp stage folder.
$stage     = Join-Path $env:TEMP ("chaomi-release-" + [Guid]::NewGuid().ToString('N'))
$stageRoot = Join-Path $stage 'ChaomiLauncher-Darner'
New-Item -ItemType Directory -Force -Path $stageRoot | Out-Null
Copy-Item $exe (Join-Path $stageRoot 'ChaomiLauncher-Darner.exe') -Force
Copy-Item $rt  (Join-Path $stageRoot 'darner') -Recurse -Force

$zip = Join-Path $bin ("ChaomiLauncher-Darner-{0}.zip" -f $tag)
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $stageRoot -DestinationPath $zip -CompressionLevel Optimal
Remove-Item $stage -Recurse -Force

$size = (Get-Item $zip).Length
Write-Output ("Release zip: {0}  ({1:N1} MB)" -f $zip, ($size / 1MB))
Write-Output ("Bare exe:    {0}" -f $bareExe)
