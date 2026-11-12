# CHAIN KNIGHTS festival: start the plaza server on this PC and open it to the LAN.
# Right-click > Run with PowerShell (it re-launches itself as administrator).
#
# What it does
#   1. finds this PC's LAN IPv4 and the WSL2 Ubuntu IP
#   2. forwards <LAN IP>:8080 -> WSL:8080 (netsh portproxy) and opens TCP 8080 + 27888 in the firewall
#   3. builds and starts Server/bin/gameserver 8080 inside WSL (log: /tmp/ck_server.log)
#   4. runs the smoke client against the LAN address
#   5. writes Builds/Windows/run_on_laptop.cmd with the address the laptops must use
#
# Stop with stop_server.ps1.

param([string]$LanIp = "")

$ErrorActionPreference = "Stop"
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Start-Process powershell -Verb RunAs -ArgumentList "-NoExit", "-ExecutionPolicy", "Bypass", "-File", "`"$PSCommandPath`"", "-LanIp", "`"$LanIp`""
    exit
}

$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$distro = "Ubuntu"
$port = 8080
$coopPort = 27888

# 1. addresses
if ($LanIp -eq "") {
    $cands = Get-NetIPAddress -AddressFamily IPv4 | Where-Object {
        $_.InterfaceAlias -notmatch 'WSL|Loopback|vEthernet|Bluetooth|VirtualBox|VMware' -and $_.IPAddress -notlike '169.254.*' -and $_.IPAddress -ne '127.0.0.1'
    } | Sort-Object { if ($_.IPAddress -like '192.168.137.*') { 0 } elseif ($_.InterfaceAlias -match 'Ethernet|이더넷') { 1 } else { 2 } }  # 내 PC 모바일 핫스팟(192.168.137.1)이 있으면 그것부터: 노트북이 늘 같은 주소로 붙는다
    if (-not $cands) { throw "No LAN IPv4 found. Connect to the router/switch first, or pass -LanIp 192.168.x.x" }
    $LanIp = $cands[0].IPAddress
    Write-Host ("LAN  : {0}  ({1})" -f $LanIp, $cands[0].InterfaceAlias)
    if ($cands.Count -gt 1) { Write-Host ("       other adapters: " + (($cands | Select-Object -Skip 1 | ForEach-Object { "$($_.IPAddress) ($($_.InterfaceAlias))" }) -join ", ")) }
} else {
    Write-Host "LAN  : $LanIp (given)"
}
$wslIp = (wsl -d $distro -- hostname -I).Trim().Split(" ")[0]
if (-not $wslIp) { throw "WSL ($distro) gave no IP. Is WSL installed and the distro named '$distro'?" }
Write-Host "WSL  : $wslIp"

# 2. port forward + firewall
netsh interface portproxy delete v4tov4 listenaddress=$LanIp listenport=$port | Out-Null
netsh interface portproxy delete v4tov4 listenaddress=0.0.0.0 listenport=$port | Out-Null
netsh interface portproxy add v4tov4 listenaddress=0.0.0.0 listenport=$port connectaddress=$wslIp connectport=$port protocol=tcp | Out-Null
foreach ($rule in @(@{ Name = "ChainKnightsPlaza8080"; Port = $port; Disp = "CHAIN KNIGHTS plaza TCP 8080" }, @{ Name = "ChainKnightsCoop27888"; Port = $coopPort; Disp = "CHAIN KNIGHTS co-op TCP 27888" })) {
    if (-not (Get-NetFirewallRule -Name $rule.Name -ErrorAction SilentlyContinue)) {
        New-NetFirewallRule -Name $rule.Name -DisplayName $rule.Disp -Direction Inbound -Action Allow -Protocol TCP -LocalPort $rule.Port -Profile Any | Out-Null
    }
}
if (-not (Get-NetFirewallRule -Name "ChainKnightsBeacon8089" -ErrorAction SilentlyContinue)) {
    New-NetFirewallRule -Name "ChainKnightsBeacon8089" -DisplayName "CHAIN KNIGHTS LAN beacon UDP 8089" -Direction Inbound -Action Allow -Protocol UDP -LocalPort 8089 -Profile Any | Out-Null
}
# LAN beacon: clients with no address ask "CHAINKNIGHTS?" on UDP 8089 and get this PC's address back (Tools/Festival/beacon.py)
Get-CimInstance Win32_Process -Filter "Name = 'python.exe' OR Name = 'pythonw.exe'" | Where-Object { $_.CommandLine -like '*beacon.py*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
$beacon = Join-Path $root "Tools\Festival\beacon.py"
Start-Process -WindowStyle Hidden -FilePath python -ArgumentList "`"$beacon`"", $LanIp, $port
Write-Host "Beacon: UDP 8089 answers with ${LanIp}:$port (laptops find this PC without any address)"
Write-Host "Port : 0.0.0.0:$port -> ${wslIp}:$port, firewall open for $port and $coopPort"

# 3. build + start the server in WSL
# C:\Users\me\... -> /mnt/c/Users/me/...  (built here so Korean/space paths never pass through wsl argument quoting)
$serverWsl = "/mnt/" + $root.Substring(0, 1).ToLower() + ($root.Substring(2) -replace '\\', '/') + "/Server"
$cmd = "cd '$serverWsl' && pkill -x gameserver; make -s && (setsid nohup ./bin/gameserver $port > /tmp/ck_server.log 2>&1 < /dev/null &) && sleep 1 && pgrep -x gameserver > /dev/null && echo SERVER_UP"
$out = wsl -d $distro -- bash -lc $cmd
if ($out -notmatch "SERVER_UP") { Write-Host $out; throw "gameserver did not start (see /tmp/ck_server.log in WSL)" }
Write-Host "Game : gameserver $port running in WSL"

# 4. smoke test through the LAN address
$smoke = Join-Path $root "Server\tools\smoke_client.py"
if (Test-Path $smoke) {
    $env:PYTHONUTF8 = "1"
    $res = & python $smoke $LanIp $port 2>&1 | Select-Object -Last 1
    Write-Host "Check: $res"
}

# 5. laptop launcher next to the build. No address inside: the exe finds this PC through the beacon.
#    (If a network blocks broadcast, put "<ip>:8080" in a server.txt next to the exe or pass -server.)
$build = Join-Path $root "Builds\Windows"
if (Test-Path (Join-Path $build "ChainKnights.exe")) {
    foreach ($who in @("A", "B")) {
        # A opens the co-op room after the first battle, B lands on the join screen (recent rooms remember A's address)
        $coop = if ($who -eq "A") { "-coophost" } else { "-coopjoin" }
        $launcher = @"
@echo off
rem CHAIN KNIGHTS - laptop $who client (festival demo). Copy the whole Builds\Windows folder, then double-click this.
rem -festival: title -> prologue (a hero's morning, guild registration, first battle) -> result -> party board. Nothing is saved; every visitor starts fresh.
rem The name after -name is what others see in the plaza; edit it if you like.
cd /d "%~dp0"
start "" ChainKnights.exe -festival $coop -name Laptop$who
"@
        [IO.File]::WriteAllText((Join-Path $build "run_on_laptop_$who.cmd"), $launcher, (New-Object Text.ASCIIEncoding))
    }
    $here = @"
@echo off
rem CHAIN KNIGHTS - this PC (festival demo, solo). Server must be running (start_server.ps1).
cd /d "%~dp0"
start "" ChainKnights.exe -festival -server 127.0.0.1:$port
"@
    [IO.File]::WriteAllText((Join-Path $build "run_festival_here.cmd"), $here, (New-Object Text.ASCIIEncoding))
    Write-Host "Wrote: $build\run_on_laptop_A.cmd / run_on_laptop_B.cmd / run_festival_here.cmd"
}

Write-Host ""
Write-Host "=============================================="
Write-Host " Laptops: Settings > Plaza server = ${LanIp}:$port"
Write-Host "          or run run_on_laptop.cmd in the build folder"
Write-Host " Server log: wsl -d $distro -- tail -f /tmp/ck_server.log"
Write-Host "=============================================="
