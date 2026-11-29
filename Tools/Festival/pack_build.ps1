# CHAIN KNIGHTS festival: zip Builds\Windows (without the Burst debug folder) to Builds\ChainKnights_festival.zip
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$build = Join-Path $root "Builds\Windows"
$zip = Join-Path $root "Builds\ChainKnights_festival.zip"
if (-not (Test-Path (Join-Path $build "ChainKnights.exe"))) { throw "No build at $build - build first." }
if (Test-Path $zip) { Remove-Item $zip -Force }
# 노트북용 연결 확인: exe 옆에 스크립트 + 더블클릭용 cmd (server.txt를 고쳐 쓸 수 있게 exe 폴더에서 돈다)
Copy-Item (Join-Path $PSScriptRoot "check_connection.ps1") (Join-Path $build "check_connection.ps1") -Force
# 음악 출처 표기 (Enchanted Festival은 CC-BY라 작곡가 이름을 같이 내보낸다)
Copy-Item (Join-Path $PSScriptRoot "CREDITS.txt") (Join-Path $build "CREDITS.txt") -Force
$check = @"
@echo off
rem CHAIN KNIGHTS - laptop: check that this laptop reaches the plaza server (no install). Double-click.
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0check_connection.ps1"
pause
"@
[IO.File]::WriteAllText((Join-Path $build "check_connection.cmd"), $check, (New-Object Text.ASCIIEncoding))
# 내 PC에서 시험하다 남은 server.txt는 노트북에 가져가지 않는다 (노트북은 안내 방송으로 찾거나 확인 스크립트가 새로 적는다)
if (Test-Path (Join-Path $build "server.txt")) { Remove-Item (Join-Path $build "server.txt") -Force }
$items = Get-ChildItem $build | Where-Object { $_.Name -notlike "*BurstDebugInformation_DoNotShip*" -and $_.Name -notin @("crash_log.txt", "festival_times.csv") }
Compress-Archive -Path ($items | ForEach-Object { $_.FullName }) -DestinationPath $zip -CompressionLevel Optimal
Write-Host ("Wrote {0} ({1:N0} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
