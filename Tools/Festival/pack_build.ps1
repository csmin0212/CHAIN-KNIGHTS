# CHAIN KNIGHTS festival: zip Builds\Windows (without the Burst debug folder) to Builds\ChainKnights_festival.zip
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$build = Join-Path $root "Builds\Windows"
$zip = Join-Path $root "Builds\ChainKnights_festival.zip"
if (-not (Test-Path (Join-Path $build "ChainKnights.exe"))) { throw "No build at $build - build first." }
if (Test-Path $zip) { Remove-Item $zip -Force }
$items = Get-ChildItem $build | Where-Object { $_.Name -notlike "*BurstDebugInformation_DoNotShip*" -and $_.Name -notin @("crash_log.txt", "festival_times.csv") }
Compress-Archive -Path ($items | ForEach-Object { $_.FullName }) -DestinationPath $zip -CompressionLevel Optimal
Write-Host ("Wrote {0} ({1:N0} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
