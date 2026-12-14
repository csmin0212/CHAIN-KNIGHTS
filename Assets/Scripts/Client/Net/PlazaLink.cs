#if !UNITY_WEBGL || UNITY_EDITOR
// 웹 빌드(브라우저)는 소켓을 열 수 없어 웹소켓판을 쓴다: PlazaLink.WebGL.cs
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Threading;

namespace ChainKnights.Client.Net
{
    /// <summary>
    /// 전용 서버(Server/, 강의 서버 구조)와의 TCP 선. 패킷 틀은 헤더 uint32 id + uint32 size(헤더 포함) + 본문.
    /// 연결은 뒤에서 하고(Connecting → Connected/Failed), 읽기는 뒤 스레드가 완성된 패킷만 큐에 쌓는다.
    /// 본문 직렬화는 생성된 Packets.Generated.cs(C2S_*/S2C_*)가 맡는다.
    /// </summary>
    public sealed class PlazaLink
    {
        public enum LinkState { Connecting, Connected, Failed, Closed }

        private readonly ConcurrentQueue<(uint id, byte[] payload)> inbox = new ConcurrentQueue<(uint, byte[])>();
        private readonly object writeLock = new object();
        private TcpClient client;
        private NetworkStream stream;
        private volatile LinkState state = LinkState.Connecting;
        private volatile string error;

        public LinkState State => state;
        public string Error => error;
        public string Address { get; }
        public bool Connected => state == LinkState.Connected;

        private PlazaLink(string address)
        {
            Address = address;
        }

        /// <summary>"주소" 또는 "주소:포트"(기본 8080). 바로 돌아오고, State가 Connected/Failed로 바뀐다.</summary>
        public static PlazaLink Connect(string address, int defaultPort = 8080, int timeoutMs = 4000)
        {
            var link = new PlazaLink(address.Trim());
            string host = link.Address;
            int port = defaultPort;
            int colon = host.LastIndexOf(':');
            if (colon > 0 && host.IndexOf(':') == colon && int.TryParse(host.Substring(colon + 1), out int parsed))
            {
                port = parsed;
                host = host.Substring(0, colon);
            }
            if (host.Length == 0)
                host = "127.0.0.1";
            var thread = new Thread(() => link.ConnectWork(host, port, timeoutMs)) { IsBackground = true, Name = "PlazaConnect" };
            thread.Start();
            return link;
        }

        private void ConnectWork(string host, int port, int timeoutMs)
        {
            try
            {
                var tcp = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
                var pending = tcp.BeginConnect(host, port, null, null);
                if (!pending.AsyncWaitHandle.WaitOne(timeoutMs))
                {
                    tcp.Close();
                    Fail("timeout");
                    return;
                }
                tcp.EndConnect(pending);
                client = tcp;
                stream = tcp.GetStream();
                state = LinkState.Connected;
                ReadLoop();
            }
            catch (Exception e)
            {
                Fail(e.Message);
            }
        }

        private void ReadLoop()
        {
            var header = new byte[8];
            try
            {
                while (state == LinkState.Connected)
                {
                    ReadExactly(header, 8);
                    uint id = BitConverter.ToUInt32(header, 0);
                    uint size = BitConverter.ToUInt32(header, 4);
                    if (size < 8 || size > 1 << 20)
                        throw new IOException("bad frame size " + size);
                    var payload = new byte[size - 8];
                    ReadExactly(payload, payload.Length);
                    inbox.Enqueue((id, payload));
                }
            }
            catch (Exception e)
            {
                Fail(state == LinkState.Connected ? e.Message : null);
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

        /// <summary>생성된 패킷의 Serialize() 결과를 그대로 보낸다.</summary>
        public void Send(byte[] packet)
        {
            if (state != LinkState.Connected || packet == null)
                return;
            try
            {
                lock (writeLock)
                    stream.Write(packet, 0, packet.Length);
            }
            catch (Exception e)
            {
                Fail(e.Message);
            }
        }

        public bool TryReceive(out uint id, out byte[] payload)
        {
            if (inbox.TryDequeue(out var item))
            {
                id = item.id;
                payload = item.payload;
                return true;
            }
            id = 0;
            payload = null;
            return false;
        }

        private void Fail(string reason)
        {
            if (state == LinkState.Failed || state == LinkState.Closed)
                return;
            state = LinkState.Failed;
            error = reason;
            try { client?.Close(); } catch (Exception) { }
        }

        public void Close()
        {
            if (state == LinkState.Closed)
                return;
            state = LinkState.Closed;
            try { client?.Close(); } catch (Exception) { }
        }
    }
}
#endif
