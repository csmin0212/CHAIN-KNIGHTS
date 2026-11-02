# CHAIN KNIGHTS festival: stop the plaza server and remove the LAN port forward.
$ErrorActionPreference = "Continue"
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Start-Process powershell -Verb RunAs -ArgumentList "-NoExit", "-ExecutionPolicy", "Bypass", "-File", "`"$PSCommandPath`""
    exit
}
wsl -d Ubuntu -- bash -lc "pkill -x gameserver && echo stopped || echo 'not running'"
netsh interface portproxy delete v4tov4 listenaddress=0.0.0.0 listenport=8080 | Out-Null
Write-Host "port forward removed (firewall rules kept)"
