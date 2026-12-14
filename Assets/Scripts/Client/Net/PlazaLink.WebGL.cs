#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace ChainKnights.Client.Net
{
    /// <summary>
    /// 웹 빌드의 광장 선: 브라우저 WebSocket (Assets/Plugins/WebGL/ChainKnightsNet.jslib).
    /// 서버(Server/networking/websocket.cpp)는 같은 포트에서 웹소켓을 받아, 게임 패킷 틀(헤더 id + size + 본문)을
    /// 바이너리 메시지에 실어 나른다. 그래서 위는 데스크톱 PlazaLink와 똑같다. 스레드 없이 매 프레임 꺼내 본다.
    /// </summary>
    public sealed class PlazaLink
    {
        public enum LinkState { Connecting, Connected, Failed, Closed }

        [DllImport("__Internal")] private static extern int CKWS_Open(string url);
        [DllImport("__Internal")] private static extern int CKWS_State(int id);
        [DllImport("__Internal")] private static extern int CKWS_Send(int id, byte[] data, int length);
        [DllImport("__Internal")] private static extern int CKWS_PeekSize(int id);
        [DllImport("__Internal")] private static extern int CKWS_Receive(int id, byte[] buffer, int capacity);
        [DllImport("__Internal")] private static extern string CKWS_Error(int id);
        [DllImport("__Internal")] private static extern void CKWS_Close(int id);
        [DllImport("__Internal")] private static extern void CKWS_KeepAlive(int id, byte[] data, int length, int intervalMs);

        private readonly Queue<(uint id, byte[] payload)> inbox = new Queue<(uint, byte[])>();
        private readonly List<byte> stream = new List<byte>();
        private readonly int socket;
        private readonly float deadline;
        private LinkState state = LinkState.Connecting;
        private string error;

        public string Address { get; }
        public string Error => error;

        public LinkState State
        {
            get { Poll(); return state; }
        }

        public bool Connected => State == LinkState.Connected;

        private PlazaLink(string address, int socket, float deadline)
        {
            Address = address;
            this.socket = socket;
            this.deadline = deadline;
        }

        /// <summary>"wss://주소/경로", "주소:포트" 또는 "주소"(기본 포트). 바로 돌아오고, State가 Connected/Failed로 바뀐다.</summary>
        public static PlazaLink Connect(string address, int defaultPort = 8080, int timeoutMs = 4000)
        {
            string url = address.Trim();
            bool isUrl = url.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("wss://", StringComparison.OrdinalIgnoreCase);
            if (!isUrl && url.IndexOf(':') < 0)
                url += ":" + defaultPort;
            int id = CKWS_Open(url); // 스킴이 없으면 페이지가 https일 때 wss, 아니면 ws를 붙인다
            return new PlazaLink(address.Trim(), id, Time.realtimeSinceStartup + Math.Max(timeoutMs, 6000) / 1000f);
        }

        private void Poll()
        {
            if (state == LinkState.Failed || state == LinkState.Closed)
                return;
            int js = CKWS_State(socket); // 0 붙는 중 · 1 열림 · 3 닫힘
            if (state == LinkState.Connecting)
            {
                if (js == 1)
                {
                    state = LinkState.Connected;
                    // 탭이 뒤에 있을 때만 JS가 15초마다 핑 (보이는 동안은 게임이 10초마다 보낸다)
                    var ping = new ChainKnights.Core.Net.Packets.C2S_Ping().Serialize();
                    CKWS_KeepAlive(socket, ping, ping.Length, 15000);
                }
                else if (js == 3)
                {
                    Fail(CKWS_Error(socket));
                    return;
                }
                else if (Time.realtimeSinceStartup > deadline)
                {
                    Fail("timeout");
                    return;
                }
            }
            if (state != LinkState.Connected)
                return;

            int size;
            int guard = 0;
            while (guard++ < 256 && (size = CKWS_PeekSize(socket)) >= 0)
            {
                var chunk = new byte[size];
                CKWS_Receive(socket, chunk, size);
                stream.AddRange(chunk);
            }
            if (!Split())
                return;
            if (js == 3)
                Fail(CKWS_Error(socket) ?? "connection closed");
        }

        /// <summary>받은 바이트에서 완성된 패킷만 꺼낸다. 틀이 깨졌으면 끊고 false.</summary>
        private bool Split()
        {
            int offset = 0;
            var bytes = stream.ToArray();
            while (bytes.Length - offset >= 8)
            {
                uint id = BitConverter.ToUInt32(bytes, offset);
                uint size = BitConverter.ToUInt32(bytes, offset + 4);
                if (size < 8 || size > 1 << 20)
                {
                    Fail("bad frame size " + size);
                    return false;
                }
                if (bytes.Length - offset < size)
                    break;
                var payload = new byte[size - 8];
                Array.Copy(bytes, offset + 8, payload, 0, payload.Length);
                inbox.Enqueue((id, payload));
                offset += (int)size;
            }
            if (offset > 0)
                stream.RemoveRange(0, offset);
            return true;
        }

        /// <summary>생성된 패킷의 Serialize() 결과를 그대로 보낸다 (웹소켓 메시지 하나).</summary>
        public void Send(byte[] packet)
        {
            if (packet == null || State != LinkState.Connected)
                return;
            if (CKWS_Send(socket, packet, packet.Length) == 0)
                Fail(CKWS_Error(socket) ?? "send failed");
        }

        public bool TryReceive(out uint id, out byte[] payload)
        {
            Poll();
            if (inbox.Count > 0)
            {
                var item = inbox.Dequeue();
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
            error = string.IsNullOrEmpty(reason) ? "websocket" : reason;
            CKWS_Close(socket);
        }

        public void Close()
        {
            if (state == LinkState.Closed)
                return;
            state = LinkState.Closed;
            CKWS_Close(socket);
        }
    }
}
#endif
