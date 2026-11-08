# -*- coding: utf-8 -*-
"""광장 서버 안내 방송 (서버 PC, Windows). 같은 LAN의 게임이 UDP 8089로 "CHAINKNIGHTS?"를 보내면
"CHAINKNIGHTS plaza <주소>:<포트>"로 답한다. start_server.ps1이 숨은 창으로 띄우고 stop_server.ps1이 끈다.
사용: python beacon.py <서버 PC LAN IP> [8080]"""
import socket, sys

ip = sys.argv[1] if len(sys.argv) > 1 else "127.0.0.1"
port = sys.argv[2] if len(sys.argv) > 2 else "8080"
reply = f"CHAINKNIGHTS plaza {ip}:{port}".encode("ascii")

s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
s.bind(("0.0.0.0", 8089))
print(f"beacon: answering CHAINKNIGHTS? with {reply.decode()}", flush=True)
while True:
    try:
        data, addr = s.recvfrom(256)
    except OSError:
        continue
    if data.startswith(b"CHAINKNIGHTS?"):
        try:
            s.sendto(reply, addr)
        except OSError:
            pass
