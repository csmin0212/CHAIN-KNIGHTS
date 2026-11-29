# -*- coding: utf-8 -*-
"""광장 서버 안내 방송 (서버 PC, Windows). 같은 LAN의 게임이 UDP 8089로 "CHAINKNIGHTS?"를 보내면
"CHAINKNIGHTS plaza <주소>:<포트>"로 답한다. start_server.ps1이 숨은 창으로 띄우고 stop_server.ps1이 끈다.
주소는 물어볼 때마다 새로 정한다: 물어본 노트북 쪽으로 나가는 이 PC의 IP (와이파이를 바꾸거나 핫스팟을 켜서
IP가 바뀌어도 옛 주소를 알려 주지 않게. 2026-11-19 IP가 바뀐 뒤 노트북이 옛 주소로 붙으려다 실패한 일).
사용: python beacon.py [예비 IP] [8080]  (예비 IP는 위 방법이 안 될 때만)"""
import socket, sys

fallback_ip = sys.argv[1] if len(sys.argv) > 1 else "127.0.0.1"
port = sys.argv[2] if len(sys.argv) > 2 else "8080"


def local_ip_toward(host):
    """host로 보낼 때 쓰이는 이 PC의 IP (UDP connect는 패킷을 보내지 않고 길만 정한다)."""
    probe = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        probe.connect((host, 9))
        ip = probe.getsockname()[0]
        return ip if ip and not ip.startswith("0.") else fallback_ip
    except OSError:
        return fallback_ip
    finally:
        probe.close()


s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
s.bind(("0.0.0.0", 8089))
print(f"beacon: answering CHAINKNIGHTS? with this PC's current IP toward the asker, port {port} (fallback {fallback_ip})", flush=True)
while True:
    try:
        data, addr = s.recvfrom(256)
    except OSError:
        continue
    if data.startswith(b"CHAINKNIGHTS?"):
        reply = f"CHAINKNIGHTS plaza {local_ip_toward(addr[0])}:{port}".encode("ascii")
        try:
            s.sendto(reply, addr)
        except OSError:
            pass
