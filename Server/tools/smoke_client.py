"""
서버 연기 검사: 소켓 두 개로 접속해 입장·이동·채팅·상태·퇴장이 서로에게 전달되는지 본다.
사용: python Server/tools/smoke_client.py [host] [port]
패킷 틀: 헤더 uint32 id + uint32 size(헤더 포함), 문자열 uint16 길이 + UTF-8, 리틀엔디언.
"""
import socket, struct, sys, time

HOST = sys.argv[1] if len(sys.argv) > 1 else "127.0.0.1"
PORT = int(sys.argv[2]) if len(sys.argv) > 2 else 8080


def s(text):
    b = text.encode("utf-8")
    return struct.pack("<H", len(b)) + b


def packet(pid, body=b""):
    return struct.pack("<II", pid, 8 + len(body)) + body


def read_string(buf, off):
    (n,) = struct.unpack_from("<H", buf, off)
    return buf[off + 2:off + 2 + n].decode("utf-8"), off + 2 + n


class Client:
    def __init__(self, name):
        self.name = name
        self.sock = socket.create_connection((HOST, PORT), timeout=3)
        self.buf = b""
        self.inbox = []

    def send(self, pid, body=b""):
        self.sock.sendall(packet(pid, body))

    def pump(self, wait=0.4):
        deadline = time.time() + wait
        self.sock.settimeout(0.1)
        while time.time() < deadline:
            try:
                chunk = self.sock.recv(4096)
                if not chunk:
                    break
                self.buf += chunk
            except socket.timeout:
                pass
            while len(self.buf) >= 8:
                pid, size = struct.unpack_from("<II", self.buf, 0)
                if len(self.buf) < size:
                    break
                body = self.buf[8:size]
                self.buf = self.buf[size:]
                self.inbox.append(self.decode(pid, body))
        return self.inbox

    @staticmethod
    def decode(pid, body):
        if pid == 1:
            uid = struct.unpack_from("<i", body, 0)[0]
            name, off = read_string(body, 4)
            job, level, other = struct.unpack_from("<bh?", body, off)
            x, y, facing, mp, state = struct.unpack_from("<ffbbb", body, off + 4)
            return ("Connect", uid, name, job, other, round(x), round(y), facing, state, level, mp)
        if pid == 2:
            uid = struct.unpack_from("<i", body, 0)[0]
            reason, _ = read_string(body, 4)
            return ("Disconnect", uid, reason)
        if pid == 3:
            return ("SetPosition",) + struct.unpack_from("<iffbb", body, 0)
        if pid == 4:
            return ("Move",) + struct.unpack_from("<iffffb?b", body, 0)
        if pid == 5:
            uid = struct.unpack_from("<i", body, 0)[0]
            name, off = read_string(body, 4)
            msg, _ = read_string(body, off)
            return ("Chat", uid, name, msg)
        if pid == 6:
            return ("Status",) + struct.unpack_from("<ib", body, 0)
        if pid == 7:
            code = struct.unpack_from("<h", body, 0)[0]
            msg, _ = read_string(body, 2)
            return ("Error", code, msg)
        return ("?", pid, body)


def expect(cond, what):
    print(("  OK   " if cond else "  FAIL ") + what)
    return cond


ok = True
a = Client("가렌")
a.send(1, s("가렌") + struct.pack("<bhb", 1, 7, 0))
a.pump()
ok &= expect(any(m[0] == "Connect" and m[2] == "가렌" and m[4] is False for m in a.inbox), "A gets own Connect (is_other_user=false)")
a_id = next(m[1] for m in a.inbox if m[0] == "Connect" and m[4] is False)

b = Client("뤼미에르")
b.send(1, s("뤼미에르") + struct.pack("<bhb", 3, 2, 0))
b.pump()
a.pump()
ok &= expect(any(m[0] == "Connect" and m[2] == "가렌" and m[4] is True and m[9] == 7 for m in b.inbox), "B sees A as other user with position and level")
ok &= expect(any(m[0] == "Connect" and m[2] == "뤼미에르" and m[4] is True for m in a.inbox), "A is told about B")

a.inbox.clear(); b.inbox.clear()
a.send(4, struct.pack("<ffffb?b", 1400.0, 700.0, 260.0, 0.0, 2, True, 1))
b.pump(); a.pump()
ok &= expect(any(m[0] == "Move" and m[1] == a_id and round(m[2]) == 1400 for m in b.inbox), "B receives A's Move")
ok &= expect(not any(m[0] == "Move" for m in a.inbox), "A does not get its own Move back")
ok &= expect(any(m[0] == "Move" and m[1] == a_id and m[8] == 1 for m in b.inbox), "B sees A's Move carry map=1")

a.inbox.clear(); b.inbox.clear()
b.send(5, s("빙결룡 중급 가실 분~"))
a.pump(); b.pump()
ok &= expect(any(m[0] == "Chat" and m[2] == "뤼미에르" and "빙결룡" in m[3] for m in a.inbox), "A receives B's Chat")
ok &= expect(any(m[0] == "Chat" and m[2] == "뤼미에르" for m in b.inbox), "B gets its own Chat echoed by broadcast")

a.inbox.clear(); b.inbox.clear()
a.send(6, struct.pack("<bh", 1, 7))
b.pump()
ok &= expect(any(m[0] == "Status" and m[1] == a_id and m[2] == 1 for m in b.inbox), "B sees A's status = party")

# 늦게 들어온 C는 A의 최신 위치와 상태를 받아야 한다
c = Client("셀린")
c.send(1, s("셀린") + struct.pack("<bhb", 4, 5, 0))
c.pump()
ok &= expect(any(m[0] == "Connect" and m[2] == "가렌" and m[5] == 1400 and m[8] == 1 for m in c.inbox), "late joiner C gets A's latest position and state")
ok &= expect(any(m[0] == "Connect" and m[2] == "가렌" and m[10] == 1 for m in c.inbox), "late joiner C gets A's map (field)")
print([m for m in b.inbox if m[0]=="Move"]); 
a.inbox.clear(); b.inbox.clear(); c.inbox.clear()
b.send(2)
b.sock.close()
a.pump(); c.pump()
ok &= expect(any(m[0] == "Disconnect" for m in a.inbox), "A is told B left")
ok &= expect(any(m[0] == "Disconnect" for m in c.inbox), "C is told B left")

# 끊긴 소켓(패킷 없이 닫힘)도 퇴장으로 처리되는지
c.sock.close()
a.inbox.clear()
a.pump(1.0)
ok &= expect(any(m[0] == "Disconnect" for m in a.inbox), "socket drop (C) is broadcast as Disconnect")

a.send(2)
a.sock.close()
print("ALL OK" if ok else "SOME FAILED")
sys.exit(0 if ok else 1)
