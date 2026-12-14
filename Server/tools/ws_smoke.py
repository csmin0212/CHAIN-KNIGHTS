"""
웹소켓(웹 빌드) 연기 검사: 같은 포트에 브라우저처럼 붙어서 TCP 클라이언트와 서로 보이는지 본다.
사용: python3 Server/tools/ws_smoke.py [host] [port]
표준 라이브러리만 쓴다. 브라우저가 보내는 프레임처럼 마스크를 씌운다.
"""
import base64, hashlib, os, socket, struct, sys, time

HOST = sys.argv[1] if len(sys.argv) > 1 else "127.0.0.1"
PORT = int(sys.argv[2]) if len(sys.argv) > 2 else 8080
PROTOCOL = 4
GUID = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"


def s(text):
    b = text.encode("utf-8")
    return struct.pack("<H", len(b)) + b


def packet(pid, body=b""):
    return struct.pack("<II", pid, 8 + len(body)) + body


def hello(job, level, map_id=0, version=PROTOCOL):
    return struct.pack("<bhbh", job, level, map_id, version)


def read_string(buf, off):
    (n,) = struct.unpack_from("<H", buf, off)
    return buf[off + 2:off + 2 + n].decode("utf-8"), off + 2 + n


def decode(pid, body):
    if pid == 1:
        uid = struct.unpack_from("<i", body, 0)[0]
        name, off = read_string(body, 4)
        other = struct.unpack_from("<bh?", body, off)[2]
        return ("Connect", uid, name, other)
    if pid == 2:
        return ("Disconnect", struct.unpack_from("<i", body, 0)[0])
    if pid == 4:
        return ("Move",) + struct.unpack_from("<iffffb?b", body, 0)
    if pid == 5:
        uid = struct.unpack_from("<i", body, 0)[0]
        name, off = read_string(body, 4)
        msg, _ = read_string(body, off)
        return ("Chat", uid, name, msg)
    if pid == 9:
        return ("Ping", struct.unpack_from("<i", body, 0)[0])
    return ("?", pid)


def mask_frame(payload, opcode=0x2, fin=True):
    head = bytes([(0x80 if fin else 0) | opcode])
    n = len(payload)
    if n < 126:
        head += bytes([0x80 | n])
    elif n <= 0xFFFF:
        head += bytes([0x80 | 126]) + struct.pack(">H", n)
    else:
        head += bytes([0x80 | 127]) + struct.pack(">Q", n)
    key = os.urandom(4)
    return head + key + bytes(b ^ key[i % 4] for i, b in enumerate(payload))


class Raw:
    def __init__(self):
        self.sock = socket.create_connection((HOST, PORT), timeout=3)
        self.buf = b""
        self.inbox = []

    def send(self, pid, body=b""):
        self.sock.sendall(packet(pid, body))

    def _recv(self):
        return self.sock.recv(4096)

    def _feed(self, chunk):
        self.buf += chunk

    def pump(self, wait=0.4):
        deadline = time.time() + wait
        self.sock.settimeout(0.1)
        while time.time() < deadline:
            try:
                chunk = self._recv()
                if not chunk:
                    break
                self._feed(chunk)
            except socket.timeout:
                pass
            while len(self.buf) >= 8:
                pid, size = struct.unpack_from("<II", self.buf, 0)
                if len(self.buf) < size:
                    break
                self.inbox.append(decode(pid, self.buf[8:size]))
                self.buf = self.buf[size:]
        return self.inbox


class Ws(Raw):
    """브라우저 흉내: 손 맞춤 뒤 게임 패킷을 바이너리 프레임에 싣는다."""

    def __init__(self, forwarded=None):
        self.sock = socket.create_connection((HOST, PORT), timeout=3)
        self.buf = b""
        self.raw = b""
        self.inbox = []
        self.control = []
        key = base64.b64encode(os.urandom(16)).decode()
        extra = "X-Forwarded-For: %s\r\n" % forwarded if forwarded else ""
        req = ("GET /plaza HTTP/1.1\r\nHost: %s:%d\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
               "Sec-WebSocket-Key: %s\r\nSec-WebSocket-Version: 13\r\nOrigin: https://example.itch.zone\r\n%s\r\n") % (HOST, PORT, key, extra)
        self.sock.sendall(req.encode())
        resp = b""
        while b"\r\n\r\n" not in resp:
            chunk = self.sock.recv(4096)
            if not chunk:
                break
            resp += chunk
        head, _, rest = resp.partition(b"\r\n\r\n")
        self.status = head.split(b"\r\n")[0].decode()
        want = base64.b64encode(hashlib.sha1((key + GUID).encode()).digest()).decode()
        self.accept_ok = ("Sec-WebSocket-Accept: " + want).encode() in head
        self.raw = rest

    def send(self, pid, body=b""):
        self.sock.sendall(mask_frame(packet(pid, body)))

    def send_bytes(self, data):
        self.sock.sendall(data)

    def _feed(self, chunk):
        self.raw += chunk
        while len(self.raw) >= 2:
            b0, b1 = self.raw[0], self.raw[1]
            n = b1 & 0x7F
            at = 2
            if n == 126:
                if len(self.raw) < 4:
                    return
                n = struct.unpack_from(">H", self.raw, 2)[0]
                at = 4
            elif n == 127:
                if len(self.raw) < 10:
                    return
                n = struct.unpack_from(">Q", self.raw, 2)[0]
                at = 10
            if b1 & 0x80:
                raise RuntimeError("server frames must not be masked")
            if len(self.raw) < at + n:
                return
            payload = self.raw[at:at + n]
            self.raw = self.raw[at + n:]
            op = b0 & 0x0F
            if op == 0x2:
                self.buf += payload
            else:
                self.control.append((op, payload))

    def pump(self, wait=0.4):
        if self.raw:
            pending, self.raw = self.raw, b""
            self._feed(pending)
        return super().pump(wait)


def expect(cond, what):
    print(("  OK   " if cond else "  FAIL ") + what)
    return cond


ok = True

# 0. 손 맞춤 계산 (RFC 6455 예시는 서버 쪽 sha1으로 확인할 수 없으니 실제 응답으로)
plain_http = socket.create_connection((HOST, PORT), timeout=3)
plain_http.sendall(b"GET / HTTP/1.1\r\nHost: x\r\n\r\n")
time.sleep(0.3)
body = plain_http.recv(4096)
ok &= expect(body.startswith(b"HTTP/1.1 400") and b"CHAIN KNIGHTS plaza" in body, "plain HTTP GET gets 400 + name (health check)")
plain_http.close()

a = Ws()
ok &= expect(a.status.startswith("HTTP/1.1 101"), "websocket handshake answers 101")
ok &= expect(a.accept_ok, "Sec-WebSocket-Accept matches sha1(key + GUID)")
a.send(1, s("웹가렌") + hello(1, 3))
a.pump()
ok &= expect(any(m[0] == "Connect" and m[2] == "웹가렌" and m[3] is False for m in a.inbox), "web client gets own Connect")
a_id = next((m[1] for m in a.inbox if m[0] == "Connect" and m[3] is False), -1)

b = Raw()
b.send(1, s("데스크톱") + hello(3, 2))
b.pump(); a.pump()
ok &= expect(any(m[0] == "Connect" and m[2] == "웹가렌" and m[3] is True for m in b.inbox), "TCP client sees web client")
ok &= expect(any(m[0] == "Connect" and m[2] == "데스크톱" and m[3] is True for m in a.inbox), "web client is told about TCP client")

a.inbox.clear(); b.inbox.clear()
a.send(5, s("브라우저에서 안녕"))
b.pump(); a.pump()
ok &= expect(any(m[0] == "Chat" and m[3] == "브라우저에서 안녕" for m in b.inbox), "web chat reaches TCP client")
ok &= expect(any(m[0] == "Chat" and m[3] == "브라우저에서 안녕" for m in a.inbox), "web client gets chat echo in a frame")

a.inbox.clear(); b.inbox.clear()
b.send(4, struct.pack("<ffffb?b", 900.0, 500.0, 260.0, 0.0, 1, True, 0))
a.pump()
ok &= expect(any(m[0] == "Move" and round(m[2]) == 900 for m in a.inbox), "TCP Move reaches web client")

# 한 패킷을 두 프레임(조각)으로, 두 패킷을 한 프레임으로
a.inbox.clear(); b.inbox.clear()
p1 = packet(5, s("조각 하나"))
a.send_bytes(mask_frame(p1[:5], opcode=0x2, fin=False) + mask_frame(p1[5:], opcode=0x0, fin=True))
a.send_bytes(mask_frame(packet(9) + packet(9)))
time.sleep(1.1)  # 채팅 1초 2줄 제한을 피해서
b.pump(); a.pump()
ok &= expect(any(m[0] == "Chat" and m[3] == "조각 하나" for m in b.inbox), "packet split across two frames is reassembled")
ok &= expect(sum(1 for m in a.inbox if m[0] == "Ping") == 2, "two packets in one frame both answered")

# 웹소켓 ping → pong
a.send_bytes(mask_frame(b"hi", opcode=0x9))
a.pump()
ok &= expect(any(op == 0xA and p == b"hi" for op, p in a.control), "websocket ping gets pong")

# 닫기 프레임 → 남에게 퇴장으로
b.inbox.clear()
a.send_bytes(mask_frame(b"", opcode=0x8))
time.sleep(0.3)
b.pump(1.0)
ok &= expect(any(m[0] == "Disconnect" and m[1] == a_id for m in b.inbox), "close frame is broadcast as Disconnect")

# 마스크 없는 프레임은 끊는다
bad = Ws()
bad.sock.sendall(b"\x82\x08" + packet(9))
time.sleep(0.3)
try:
    bad.sock.settimeout(0.5)
    closed = bad.sock.recv(16) == b""
except (ConnectionResetError, socket.timeout):
    closed = True
ok &= expect(closed, "unmasked client frame closes the connection")

b.send(2)
b.sock.close()
print("ALL OK" if ok else "SOME FAILED")
sys.exit(0 if ok else 1)
