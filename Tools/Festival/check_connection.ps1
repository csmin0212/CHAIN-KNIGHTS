# CHAIN KNIGHTS: 노트북에서 광장 서버 연결 확인 (check_connection.cmd가 이걸 실행한다)
# 1. 같은 와이파이에서 서버 PC를 자동으로 찾는다 (UDP 8089 안내 방송, Tools/Festival/beacon.py)
# 2. 찾은 주소로 TCP 연결을 열어 게임 서버가 살아 있는지 본다 (포트 전달만 살아 있고 서버가 죽었으면 바로 끊긴다)
# 3. 자동 찾기가 막혔으면 핫스팟 주소(192.168.137.1)와 직접 입력한 주소로 다시 보고, 되면 exe 옆 server.txt에 적어 둔다
# 결과는 한 줄 판정 + 할 일. 아무것도 설치하지 않는다.
param([string]$Server = "")

$ErrorActionPreference = "Continue"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$serverTxt = Join-Path $here "server.txt"

function Find-Beacon([int]$TimeoutMs = 2500) {
    $udp = New-Object System.Net.Sockets.UdpClient
    try {
        $udp.EnableBroadcast = $true
        $udp.Client.ReceiveTimeout = $TimeoutMs
        $query = [Text.Encoding]::ASCII.GetBytes("CHAINKNIGHTS?")
        $targets = @([Net.IPAddress]::Broadcast)
        foreach ($a in (Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -ne '127.0.0.1' -and $_.IPAddress -notlike '169.254.*' })) {
            $ip = [Net.IPAddress]::Parse($a.IPAddress).GetAddressBytes()
            $maskBits = [uint32]0
            if ($a.PrefixLength -gt 0) { $maskBits = [uint32]([math]::Pow(2, 32) - [math]::Pow(2, 32 - $a.PrefixLength)) }
            $mask = [BitConverter]::GetBytes($maskBits); [Array]::Reverse($mask)
            $b = New-Object byte[] 4
            for ($i = 0; $i -lt 4; $i++) { $b[$i] = $ip[$i] -bor (-bnot $mask[$i] -band 0xFF) }
            $targets += New-Object Net.IPAddress (,$b)
        }
        foreach ($t in $targets) { try { [void]$udp.Send($query, $query.Length, (New-Object Net.IPEndPoint($t, 8089))) } catch {} }
        $deadline = (Get-Date).AddMilliseconds($TimeoutMs)
        while ((Get-Date) -lt $deadline) {
            $from = New-Object Net.IPEndPoint([Net.IPAddress]::Any, 0)
            try { $data = $udp.Receive([ref]$from) } catch { break }
            $text = [Text.Encoding]::ASCII.GetString($data).Trim()
            if ($text.StartsWith("CHAINKNIGHTS plaza ")) { return $text.Substring(19).Trim() }
        }
    } finally { $udp.Close() }
    return $null
}

# "ok" 서버가 받아 줌 / "closed" 서버 PC까지는 닿았는데 게임 서버가 꺼짐 / "blocked" 닿지 않음
function Test-Plaza([string]$Address) {
    $h = $Address; $p = 8080
    if ($Address -match '^(.+):(\d+)$') { $h = $Matches[1]; $p = [int]$Matches[2] }
    $c = New-Object System.Net.Sockets.TcpClient
    try {
        $pending = $c.BeginConnect($h, $p, $null, $null)
        if (-not $pending.AsyncWaitHandle.WaitOne(3000)) { return "blocked" }
        $c.EndConnect($pending)
        # 포트 전달(netsh portproxy)은 뒤의 서버가 죽어 있어도 연결을 받아 준다. 그래서 게임처럼 인사(C2S_Hello)를 보내고
        # 무엇이든 답이 오는지 본다 (버전이 달라도 서버는 답한다). 패킷: uint32 id + uint32 크기(헤더 포함), 문자열 uint16 길이 + UTF-8
        $name = [Text.Encoding]::UTF8.GetBytes("check")
        $body = [BitConverter]::GetBytes([uint16]$name.Length) + $name + [byte]1 + [BitConverter]::GetBytes([int16]1) + [byte]0 + [BitConverter]::GetBytes([int16]3)
        $packet = [BitConverter]::GetBytes([uint32]1) + [BitConverter]::GetBytes([uint32](8 + $body.Length)) + $body
        $stream = $c.GetStream()
        $stream.Write($packet, 0, $packet.Length)
        $stream.ReadTimeout = 2500
        $buf = New-Object byte[] 64
        try { $n = $stream.Read($buf, 0, $buf.Length) } catch { $n = 0 }
        if ($n -gt 0) { return "ok" }
        return "closed"
    } catch { return "blocked" } finally { $c.Close() }
}

function Save-Address([string]$Address) {
    [IO.File]::WriteAllText($serverTxt, $Address, (New-Object Text.ASCIIEncoding))
}

function Say([string]$Text, [string]$Color = "Gray") { Write-Host $Text -ForegroundColor $Color }

Say ""
Say "  CHAIN KNIGHTS · 광장 서버 연결 확인" "Cyan"
Say "  ----------------------------------------"
$ssid = (netsh wlan show interfaces 2>$null | Select-String '^\s*SSID\s*:' | Select-Object -First 1)
if ($ssid) { Say ("  와이파이 : " + ($ssid.ToString().Split(':', 2)[1].Trim())) }
$mine = (Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -ne '127.0.0.1' -and $_.IPAddress -notlike '169.254.*' -and $_.InterfaceAlias -notmatch 'vEthernet|WSL|Loopback' } | ForEach-Object { $_.IPAddress }) -join ", "
Say "  이 노트북 : $mine"
if (Test-Path $serverTxt) { Say ("  server.txt : " + (Get-Content $serverTxt -Raw).Trim()) }
Say ""

$verdict = $null
if ($Server -ne "") {
    $found = $Server
} else {
    Say "  [1] 서버 PC 자동으로 찾는 중…"
    $found = Find-Beacon
}

if ($found) {
    Say "      찾음 : $found" "Green"
    Say "  [2] 연결 확인 중…"
    $r = Test-Plaza $found
    if ($r -eq "ok") {
        # 예전에 적어 둔 다른 주소가 있으면 지금 찾은 주소로 바꾼다 (집 ↔ 학교처럼 망이 바뀌었을 때 옛 주소에 붙지 않게)
        if ((Test-Path $serverTxt) -and ((Get-Content $serverTxt -Raw).Trim() -ne $found)) { Save-Address $found; Say "      server.txt를 $found 로 고쳐 둠" }
        $verdict = "OK"
    } elseif ($r -eq "closed") {
        $verdict = "SERVER_DOWN"
    } else {
        $verdict = "BLOCKED"
    }
} else {
    Say "      자동으로는 못 찾음 (이 와이파이가 안내 방송을 막거나, 서버 PC에서 start_server.ps1이 안 켜져 있음)" "Yellow"
    $tries = @()
    if (Test-Path $serverTxt) { $tries += (Get-Content $serverTxt -Raw).Trim() }
    $tries += "192.168.137.1:8080"
    foreach ($t in ($tries | Select-Object -Unique)) {
        Say "  [2] $t 로 연결 확인 중…"
        $r = Test-Plaza $t
        if ($r -eq "ok") { $found = $t; break }
        if ($r -eq "closed") { $found = $t; $verdict = "SERVER_DOWN"; break }
    }
    if (-not $found) {
        Say ""
        $typed = Read-Host "  서버 PC 창의 'LAN :' 주소를 입력 (예: 192.168.0.12, 빈칸이면 건너뜀)"
        if ($typed) {
            if ($typed -notmatch ':\d+$') { $typed = "$typed`:8080" }
            Say "  [3] $typed 로 연결 확인 중…"
            $r = Test-Plaza $typed
            if ($r -ne "blocked") { $found = $typed }
            if ($r -eq "closed") { $verdict = "SERVER_DOWN" }
        }
    }
    if ($found -and -not $verdict) {
        Save-Address $found
        Say "      server.txt에 $found 를 적어 둠 → 게임이 이 주소로 바로 붙는다" "Green"
        $verdict = "OK"
    } elseif (-not $verdict) {
        $verdict = "NOT_FOUND"
    }
}

Say ""
Say "  ----------------------------------------"
switch ($verdict) {
    "OK" {
        Say "  OK · 서버에 붙습니다." "Green"
        Say "  run_on_laptop_A.cmd / B.cmd 를 켜면 광장에 들어가고, 협동도 이 연결로 됩니다."
    }
    "SERVER_DOWN" {
        Say "  서버 PC까지는 닿는데 게임 서버가 꺼져 있습니다." "Yellow"
        Say "  서버 PC에서 Tools\Festival\start_server.ps1 을 다시 실행하세요. (재부팅 · 절전 뒤엔 꺼져 있음)"
    }
    "BLOCKED" {
        Say "  서버 PC를 찾았지만 연결이 막힙니다." "Red"
        Say "  이 와이파이가 기기끼리 통신을 막는 것 같습니다."
        Say "  → 서버 PC에서 모바일 핫스팟을 켜고, 노트북 둘을 그 핫스팟에 붙인 뒤"
        Say "    서버 PC에서 start_server.ps1 을 다시 실행하고 이 확인을 한 번 더."
    }
    default {
        Say "  서버를 찾지 못했습니다." "Red"
        Say "  1) 서버 PC에서 start_server.ps1 이 켜져 있는지"
        Say "  2) 세 대가 같은 와이파이인지 (위 '와이파이' 이름 비교)"
        Say "  3) 둘 다 맞는데도 안 되면 학교 와이파이가 막는 것 → 서버 PC 모바일 핫스팟에 붙이고 다시"
    }
}
Say ""
