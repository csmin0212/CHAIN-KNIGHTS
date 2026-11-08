# CHAIN KNIGHTS submission: zip source + Windows build to Builds\[N]CHAIN KNIGHTS_출품결과.zip
# Usage: powershell -ExecutionPolicy Bypass -File Tools\Festival\pack_submission.ps1 [-Section 4] [-Team "팀이름"]
param([string]$Section = "4", [string]$Team = "CHAIN KNIGHTS")
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$build = Join-Path $root "Builds\Windows"
if (-not (Test-Path (Join-Path $build "ChainKnights.exe"))) { throw "No build at $build - build first." }
$stage = Join-Path $root "Builds\Submission"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force (Join-Path $stage "Source") | Out-Null
New-Item -ItemType Directory -Force (Join-Path $stage "Game") | Out-Null

# 1) Source: tracked folders plus the art/audio the repo HEAD may not hold yet. Skips Library/Temp/output and the art archives.
$srcDirs = @("Assets", "Packages", "ProjectSettings", "Server", "Tools", "Docs")
$exclude = @("\Docs\Art\Archive", "\Docs\Art\V2GenerationRecords", "\Docs\Art\VillageGenerationRecords", "\Server\bin", "\Server\obj", "\Tools\CoreTests\bin", "\Tools\CoreTests\obj", "\Assets\ProjectSettings")
foreach ($d in $srcDirs) {
    $from = Join-Path $root $d
    Get-ChildItem $from -Recurse -File | Where-Object {
        $rel = $_.FullName.Substring($root.Length)
        -not ($exclude | Where-Object { $rel.StartsWith($_) })
    } | ForEach-Object {
        $rel = $_.FullName.Substring($root.Length + 1)
        $to = Join-Path (Join-Path $stage "Source") $rel
        New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
        Copy-Item $_.FullName $to
    }
}
foreach ($f in @(".gitignore", "CHAIN-KNIGHTS.slnx", "ChainKnights.Core.csproj", "ChainKnights.Client.csproj", "ChainKnights.Core.Tests.csproj")) {
    if (Test-Path (Join-Path $root $f)) { Copy-Item (Join-Path $root $f) (Join-Path $stage "Source") }
}
Copy-Item (Join-Path $root "Docs\출품_README.md") (Join-Path $stage "README.md")

# 2) Game: the Windows build without the Burst debug folder
Get-ChildItem $build | Where-Object { $_.Name -notlike "*BurstDebugInformation_DoNotShip*" } | ForEach-Object {
    Copy-Item $_.FullName (Join-Path $stage "Game") -Recurse
}
if (Test-Path (Join-Path $root "Builds\출품_보고서.pdf")) { Copy-Item (Join-Path $root "Builds\출품_보고서.pdf") $stage }

# 3) Zip
$zip = Join-Path $root ("Builds\[{0}]{1}_협동 카드 배틀 MMORPG_출품결과.zip" -f $Section, $Team)
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip -CompressionLevel Optimal
Write-Host ("Wrote {0} ({1:N0} MB)" -f $zip, ((Get-Item -LiteralPath $zip).Length / 1MB))
