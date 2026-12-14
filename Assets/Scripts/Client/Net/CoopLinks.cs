using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using ChainKnights.Core.Net;

namespace ChainKnights.Client.Net
{
    /// <summary>한 상대와의 선. 보내기는 바로, 받기는 큐에 쌓인 것을 메인 스레드가 꺼낸다.</summary>
    public interface ICoopLink
    {
        bool Alive { get; }
        string Error { get; }
        void Send(NetMessage message);
        bool TryReceive(out NetMessage message);
        void Close();
    }

    /// <summary>호스트가 자기 자신과 이야기하는 선. 소켓 없이 큐 두 개를 서로 바꿔 쥔다.</summary>
    public sealed class LoopbackLink : ICoopLink
    {
        private readonly ConcurrentQueue<NetMessage> inbox;
        private readonly ConcurrentQueue<NetMessage> outbox;
        private bool closed;

        private LoopbackLink(ConcurrentQueue<NetMessage> inbox, ConcurrentQueue<NetMessage> outbox)
        {
            this.inbox = inbox;
            this.outbox = outbox;
        }

        public static void CreatePair(out LoopbackLink a, out LoopbackLink b)
        {
            var ab = new ConcurrentQueue<NetMessage>();
            var ba = new ConcurrentQueue<NetMessage>();
            a = new LoopbackLink(ba, ab);
            b = new LoopbackLink(ab, ba);
        }

        public bool Alive => !closed;
        public string Error => null;
        public void Send(NetMessage message) { if (!closed) outbox.Enqueue(message); }
        public bool TryReceive(out NetMessage message) => inbox.TryDequeue(out message);
        public void Close() => closed = true;
    }

    /// <summary>TCP 선 하나. 길이(4바이트, 리틀엔디언) + UTF-8 본문. 읽기는 뒤 스레드가 맡는다.</summary>
    public sealed class TcpLink : ICoopLink
    {
        private readonly TcpClient client;
        private readonly NetworkStream stream;
        private readonly ConcurrentQueue<NetMessage> inbox = new ConcurrentQueue<NetMessage>();
        private readonly object writeLock = new object();
        private volatile bool alive = true;
        private volatile string error;

        public TcpLink(TcpClient client)
        {
            this.client = client;
            client.NoDelay = true;
            stream = client.GetStream();
            var reader = new Thread(ReadLoop) { IsBackground = true, Name = "CoopLink" };
            reader.Start();
        }

        public bool Alive => alive;
        public string Error => error;

        public void Send(NetMessage message)
        {
            if (!alive)
                return;
            var body = Encoding.UTF8.GetBytes(message.Encode());
            var frame = new byte[4 + body.Length];
            frame[0] = (byte)body.Length;
            frame[1] = (byte)(body.Length >> 8);
            frame[2] = (byte)(body.Length >> 16);
            frame[3] = (byte)(body.Length >> 24);
            Buffer.BlockCopy(body, 0, frame, 4, body.Length);
            try
            {
                lock (writeLock)
                    stream.Write(frame, 0, frame.Length);
            }
            catch (Exception e)
            {
                Fail(e.Message);
            }
        }

        public bool TryReceive(out NetMessage message) => inbox.TryDequeue(out message);

        private void ReadLoop()
        {
            var header = new byte[4];
            try
            {
                while (alive)
                {
                    ReadExactly(header, 4);
                    int length = header[0] | header[1] << 8 | header[2] << 16 | header[3] << 24;
                    if (length < 0 || length > 1 << 20)
                        throw new IOException("frame too large");
                    var body = new byte[length];
                    ReadExactly(body, length);
                    inbox.Enqueue(NetMessage.Decode(Encoding.UTF8.GetString(body)));
                }
            }
            catch (Exception e)
            {
                Fail(alive ? e.Message : null);
            }
        }

        private void ReadExactly(byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                    throw new IOException("connection closed");
                offset += read;
            }
        }

        private void Fail(string reason)
        {
            if (!alive)
                return;
            alive = false;
            error = reason;
            try { client.Close(); } catch (Exception) { }
        }

        public void Close()
        {
            alive = false;
            try { client.Close(); } catch (Exception) { }
        }

        /// <summary>"주소" 또는 "주소:포트"로 연결한다. 실패하면 예외 메시지를 돌려준다.</summary>
        public static TcpLink Connect(string address, out string error, int timeoutMs = 4000)
        {
            error = null;
            string host = address.Trim();
            int port = Coop.DefaultPort;
            int colon = host.LastIndexOf(':');
            if (colon > 0 && host.IndexOf(':') == colon && int.TryParse(host.Substring(colon + 1), out int parsed))
            {
                port = parsed;
                host = host.Substring(0, colon);
            }
            if (host.Length == 0)
                host = "127.0.0.1";
            try
            {
                var client = new TcpClient(AddressFamily.InterNetwork);
                var pending = client.BeginConnect(host, port, null, null);
                if (!pending.AsyncWaitHandle.WaitOne(timeoutMs))
                {
                    client.Close();
                    error = "timeout";
                    return null;
                }
                client.EndConnect(pending);
                return new TcpLink(client);
            }
            catch (Exception e)
            {
                error = e.Message;
                return null;
            }
        }
    }

    /// <summary>방을 여는 쪽의 귀. 새로 들어온 연결을 TcpLink로 넘겨준다.</summary>
    /// <summary>
    /// 광장 서버를 거치는 협력 연결. 보내기는 C2S_CoopRelay(상대의 광장 userid), 받기는 S2C_CoopRelay가 Push로 넣어 준다.
    /// 호스트는 참가자마다 하나, 참가자는 호스트 하나. 상대가 광장에서 나가면 Drop으로 끊긴 것으로 친다.
    /// </summary>
    public sealed class RelayLink : ICoopLink
    {
        private readonly Queue<NetMessage> inbox = new Queue<NetMessage>();
        private readonly Action<int, string> send;

        /// <summary>상대의 광장 userid.</summary>
        public int PeerId { get; }
        public bool Alive { get; private set; } = true;
        public string Error { get; private set; }

        public RelayLink(int peerId, Action<int, string> send)
        {
            PeerId = peerId;
            this.send = send;
        }

        public void Send(NetMessage message)
        {
            if (Alive)
                send(PeerId, message.Encode());
        }

        public bool TryReceive(out NetMessage message)
        {
            if (inbox.Count > 0)
            {
                message = inbox.Dequeue();
                return true;
            }
            message = null;
            return false;
        }

        public void Push(string payload)
        {
            var message = NetMessage.Decode(payload);
            if (message != null)
                inbox.Enqueue(message);
        }

        public void Drop(string why = null)
        {
            Alive = false;
            Error = why;
        }

        public void Close() => Alive = false;
    }

    /// <summary>
    /// 스팀 P2P 협력 연결 (SteamNetworkingMessages, 스팀 중계를 거쳐 공유기 너머로도 닿는다).
    /// 받기는 SteamNet.Pump가 보낸 사람 SteamID로 나눠 Push로 넣는다. 모양은 RelayLink와 같다.
    /// </summary>
    public sealed class SteamLink : ICoopLink
    {
        private readonly Queue<NetMessage> inbox = new Queue<NetMessage>();

        public ulong PeerId { get; }
        public bool Alive { get; private set; } = true;
        public string Error { get; private set; }

        public SteamLink(ulong peerId) => PeerId = peerId;

        public void Send(NetMessage message)
        {
            if (Alive && !SteamNet.Send(PeerId, message.Encode()))
                Drop("steam send");
        }

        public bool TryReceive(out NetMessage message)
        {
            if (inbox.Count > 0)
            {
                message = inbox.Dequeue();
                return true;
            }
            message = null;
            return false;
        }

        public void Push(string payload)
        {
            var message = NetMessage.Decode(payload);
            if (message != null)
                inbox.Enqueue(message);
        }

        public void Drop(string why = null)
        {
            Alive = false;
            Error = why;
        }

        public void Close()
        {
            Alive = false;
            SteamNet.CloseSession(PeerId);
        }
    }

    public sealed class TcpHost
    {
        private readonly TcpListener listener;

        public int Port { get; }

        private TcpHost(TcpListener listener, int port)
        {
            this.listener = listener;
            Port = port;
        }

        public static TcpHost Open(int port, out string error)
        {
            error = null;
            try
            {
                var listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                return new TcpHost(listener, port);
            }
            catch (Exception e)
            {
                error = e.Message;
                return null;
            }
        }

        public bool TryAccept(out TcpLink link)
        {
            link = null;
            try
            {
                if (!listener.Pending())
                    return false;
                link = new TcpLink(listener.AcceptTcpClient());
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void Close()
        {
            try { listener.Stop(); } catch (Exception) { }
        }

        /// <summary>친구에게 알려 줄 내 IPv4 주소들 (가상 어댑터와 루프백은 뺀다).</summary>
        public static List<string> LocalAddresses()
        {
            var result = new List<string>();
            if (Web.WebBridge.IsWeb)
                return result; // 브라우저는 네트워크 카드를 볼 수 없다
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;
                    string name = nic.Description.ToLowerInvariant();
                    if (name.Contains("virtual") || name.Contains("vmware") || name.Contains("hyper-v") || name.Contains("vethernet") || name.Contains("wsl"))
                        continue;
                    foreach (var address in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (address.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address.Address))
                            result.Add(address.Address.ToString());
                    }
                }
            }
            catch (Exception) { }
            if (result.Count == 0)
                result.Add("127.0.0.1");
            return result;
        }
    }
}
