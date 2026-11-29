# 스팀에 빌드 올리기 (Docs/스팀_출시_안내.md 4-2).
# Builds/SteamTest를 Builds/SteamDepot으로 옮겨 담으며 배포하면 안 되는 것을 빼고, steamcmd로 올린다.
# 올린 빌드는 Steamworks → SteamPipe → 빌드에서 브랜치에 지정하고 게시해야 플레이어에게 간다 (SetLive는 비워 둔다).
param(
    [Parameter(Mandatory = $true)][string]$SteamCmd,   # Steamworks SDK의 tools\ContentBuilder\builder\steamcmd.exe
    [Parameter(Mandatory = $true)][string]$Account,    # 빌드 올릴 권한이 있는 스팀 계정 이름 (비밀번호 · 스팀 가드 코드는 steamcmd가 묻는다)
    [string]$Desc = ""                                 # 빌드 설명 (비우면 날짜)
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$source = Join-Path $root "Builds\SteamTest"
$depot = Join-Path $root "Builds\SteamDepot"
$appVdf = Join-Path $PSScriptRoot "app_build.vdf"

if (-not (Test-Path (Join-Path $source "ChainKnights.exe"))) { throw "Builds\SteamTest\ChainKnights.exe가 없습니다. 먼저 빌드하세요." }
if (-not (Test-Path $SteamCmd)) { throw "steamcmd.exe를 찾을 수 없습니다: $SteamCmd" }
$vdfText = (Get-Content $appVdf -Raw) + (Get-Content (Join-Path $PSScriptRoot "depot_build.vdf") -Raw)
if ($vdfText -match '"APPID"|"DEPOTID"') { throw "app_build.vdf / depot_build.vdf의 APPID · DEPOTID를 실제 번호로 바꾸세요." }
if (-not (Test-Path (Join-Path $root "Assets\JMO Assets"))) { Write-Warning "Cartoon FX가 이 PC에 없습니다. 타격 이펙트가 예전 그림으로 나갑니다." }

# 배포판에서 빼는 것: 개발용 AppID 파일, 버스트 디버그 정보, 빌드 기록
if (Test-Path $depot) { Remove-Item $depot -Recurse -Force }
robocopy $source $depot /E /NFL /NDL /NJH /NJS /XF steam_appid.txt *.provenance.json /XD *_DoNotShip | Out-Null
if ($LASTEXITCODE -ge 8) { throw "복사 실패 (robocopy $LASTEXITCODE)" }

if ($Desc -eq "") { $Desc = "CHAIN KNIGHTS " + (Get-Date -Format "yyyy-MM-dd HH:mm") }
$temp = Join-Path $PSScriptRoot "app_build.upload.vdf"
(Get-Content $appVdf -Raw) -replace '"Desc" "[^"]*"', ('"Desc" "' + $Desc + '"') | Set-Content $temp -Encoding ascii
try {
    & $SteamCmd +login $Account +run_app_build $temp +quit
    if ($LASTEXITCODE -ne 0) { throw "steamcmd 실패 ($LASTEXITCODE)" }
} finally {
    Remove-Item $temp -ErrorAction SilentlyContinue
}
Write-Host "올렸습니다. Steamworks → SteamPipe → 빌드에서 브랜치에 지정하고 게시하세요."
