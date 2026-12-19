# Repacks Pattisoft.Signalbox.Evaluation from ../Api and vendors it here. Run after the engine or the snapshot format changes.
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$api = Resolve-Path (Join-Path $root '..' 'Api')
& (Join-Path $api 'scripts' 'pack-evaluation.ps1')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Copy-Item (Join-Path $api 'artifacts' 'Pattisoft.Signalbox.Evaluation.*.nupkg') (Join-Path $root 'vendor') -Force
# The restore cache keeps the old package under the same version: clear it so the new one is used.
$globalPackages = (dotnet nuget locals global-packages --list) -replace '^global-packages: ', ''
Remove-Item (Join-Path $globalPackages 'pattisoft.signalbox.evaluation') -Recurse -Force -ErrorAction SilentlyContinue
Set-Location $root
dotnet restore
