using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Net;

namespace ChainKnights.Client.Net
{
    /// <summary>
    /// 화면이 들고 있는 협력 연결 하나. 참가자든 호스트든 같은 모양으로 쓴다:
    /// Link로 호스트와 이야기하고, 호스트라면 Room과 TcpHost도 함께 돌린다 (자기 자신은 루프백으로 참가).
    /// </summary>
    public sealed class CoopClient
    {
        private readonly Dictionary<int, ICoopLink> peers = new Dictionary<int, ICoopLink>();
        /// <summary>광장 서버를 거쳐 들어온 참가자: 광장 userid → 연결 (호스트만).</summary>
        private readonly Dictionary<int, RelayLink> relayPeers = new Dictionary<int, RelayLink>();
        private readonly List<int> dropped = new List<int>();
        private int nextPeer = 1;

        public ICoopLink Link { get; private set; }
        public CoopRoom Room { get; private set; }
        public TcpHost Server { get; private set; }
        public bool IsHost => Room != null;

        public int Seat { get; set; } = -1;
        public string QuestId { get; set; }
        public double PlanSeconds { get; set; } = 20;
        public PlayerInfo[] Roster { get; } = new PlayerInfo[BattleRules.MaxArthurs];
        public PlayerInfo Me { get; set; } = new PlayerInfo();

        /// <summary>이번 턴에 "선택 완료"가 알려진 자리. 내 것은 세션이 알고, 남의 것은 이 표만 안다.</summary>
        public bool[] Submitted { get; } = new bool[BattleRules.MaxArthurs];

        public string HostAddress { get; private set; }

        /// <param name="listen">false면 포트를 열지 않는다: 광장 서버 중계로만 받는다 (노트북에 방화벽 허용 창이 뜨지 않게).</param>
        public static CoopClient Host(int port, string questId, double planSeconds, Func<Job, IReadOnlyList<DeckCard>> aiDeck, Func<Job, string> aiName, out string error, bool listen = true)
        {
            error = null;
            TcpHost server = null;
            if (listen)
            {
                server = TcpHost.Open(port, out error);
                if (server == null)
                    return null;
            }
            var client = new CoopClient { Server = server };
            client.Room = new CoopRoom(0, questId, aiDeck, aiName) { PlanSeconds = planSeconds };
            LoopbackLink.CreatePair(out var mine, out var rooms);
            client.Link = mine;
            client.peers[0] = rooms;
            client.HostAddress = string.Join(" · ", TcpHost.LocalAddresses().Select(a => port == Coop.DefaultPort ? a : a + ":" + port));
            return client;
        }

        /// <summary>광장 서버를 거쳐 호스트의 방에 들어간다. 주소 대신 호스트의 광장 userid.</summary>
        public static CoopClient JoinRelay(RelayLink link, string hostName)
        {
            return new CoopClient { Link = link, HostAddress = hostName };
        }

        /// <summary>
        /// 광장 서버가 넘겨 준 협력 메시지. 호스트면 보낸 사람의 연결에 넣고(처음 보는 사람이면 새 참가 연결),
        /// 참가자면 호스트에게서 온 것일 때만 받는다.
        /// </summary>
        public void RouteRelay(int fromUserId, string payload, Action<int, string> send)
        {
            if (Room != null)
            {
                if (!relayPeers.TryGetValue(fromUserId, out var link))
                {
                    link = new RelayLink(fromUserId, send);
                    relayPeers[fromUserId] = link;
                    peers[nextPeer++] = link;
                }
                link.Push(payload);
            }
            else if (Link is RelayLink mine && mine.PeerId == fromUserId)
                mine.Push(payload);
        }

        /// <summary>광장에서 누가 나갔다: 그 사람과 이어진 중계 연결을 끊긴 것으로 친다.</summary>
        public void RelayPeerLeft(int userId)
        {
            if (relayPeers.TryGetValue(userId, out var link))
                link.Drop();
            if (Link is RelayLink mine && mine.PeerId == userId)
                mine.Drop("plaza");
        }

        /// <summary>광장 서버 연결이 끊겼다: 중계로 이어진 사람은 모두 끊긴다 (직접 연결은 그대로).</summary>
        public void RelayAllDropped()
        {
            foreach (var link in relayPeers.Values)
                link.Drop();
            if (Link is RelayLink mine)
                mine.Drop("plaza");
        }

        // ───────────── 스팀 P2P (Docs/설계_스팀_온라인.md) ─────────────

        /// <summary>스팀으로 들어온 참가자: SteamID → 연결 (호스트만).</summary>
        private readonly Dictionary<ulong, SteamLink> steamPeers = new Dictionary<ulong, SteamLink>();

        /// <summary>스팀 로비 주인(호스트)에게 P2P로 붙는다.</summary>
        public static CoopClient JoinSteam(ulong hostSteamId, string hostName)
        {
            return new CoopClient { Link = new SteamLink(hostSteamId), HostAddress = hostName };
        }

        /// <summary>스팀으로 온 협력 메시지. 호스트면 보낸 사람의 연결에 (처음이면 새 참가 연결), 참가자면 호스트에게서 온 것만.</summary>
        public void RouteSteam(ulong from, string payload)
        {
            if (Room != null)
            {
                if (!steamPeers.TryGetValue(from, out var link))
                {
                    link = new SteamLink(from);
                    steamPeers[from] = link;
                    peers[nextPeer++] = link;
                }
                link.Push(payload);
            }
            else if (Link is SteamLink mine && mine.PeerId == from)
                mine.Push(payload);
        }

        /// <summary>그 사람과의 스팀 연결을 끊긴 것으로 (로비에서 나감 · 세션 실패).</summary>
        public void SteamPeerLeft(ulong steamId)
        {
            if (steamPeers.TryGetValue(steamId, out var link))
                link.Drop();
            if (Link is SteamLink mine && mine.PeerId == steamId)
                mine.Drop("steam");
        }

        /// <summary>호스트가 받아도 되는 스팀 세션인지: 이미 이어진 사람이거나, 받을 자리가 있을 때.</summary>
        public bool KnowsSteamPeer(ulong steamId) => steamPeers.ContainsKey(steamId) || (Link is SteamLink mine && mine.PeerId == steamId);

        public static CoopClient Join(string address, out string error, int timeoutMs = 4000)
        {
            var link = TcpLink.Connect(address, out error, timeoutMs);
            if (link == null)
                return null;
            return new CoopClient { Link = link, HostAddress = address.Trim() };
        }

        public void Send(NetMessage message) => Link?.Send(message);

        public void SendHello() => Send(new NetMessage(Coop.Hello, Coop.Version, Me.Encode()));

        public void SendUpdate() => Send(new NetMessage(Coop.Update, Me.Encode()));

        public bool TryReceive(out NetMessage message)
        {
            if (Link != null && Link.TryReceive(out message))
                return true;
            message = null;
            return false;
        }

        /// <summary>roster/start의 자리 칸을 내 표에 옮기고, 내 자리의 정보로 Me를 맞춘다.</summary>
        public void ReadRoster(NetMessage message, int seatOffset)
        {
            var seats = Coop.ReadSeats(message, seatOffset);
            for (int i = 0; i < Roster.Length; i++)
                Roster[i] = seats[i];
            if (Seat >= 0 && Roster[Seat] != null)
                Me = Roster[Seat].Clone();
        }

        public void ResetSubmitted()
        {
            for (int i = 0; i < Submitted.Length; i++)
                Submitted[i] = false;
        }

        /// <summary>호스트만: 새 연결을 받고, 상대들의 메시지를 방에 넣고, 방이 보낼 것을 흘려보낸다.</summary>
        public void TickHost(float dt)
        {
            if (Room == null)
                return;
            while (Server != null && Server.TryAccept(out var incoming))
                peers[nextPeer++] = incoming;

            dropped.Clear();
            foreach (var pair in peers)
            {
                var link = pair.Value;
                while (link.TryReceive(out var message))
                    Room.Handle(pair.Key, message);
                if (!link.Alive)
                    dropped.Add(pair.Key);
            }
            foreach (int peer in dropped)
            {
                Room.Leave(peer);
                var gone = peers[peer];
                peers.Remove(peer);
                if (gone is RelayLink relay)
                    relayPeers.Remove(relay.PeerId);
                if (gone is SteamLink steam)
                {
                    steamPeers.Remove(steam.PeerId);
                    steam.Close();
                }
            }

            Room.Tick(dt);
            Flush();
        }

        private void Flush()
        {
            foreach (var (peer, message) in Room.Outgoing)
            {
                if (peer == CoopRoom.Broadcast)
                {
                    foreach (var link in peers.Values)
                        link.Send(message);
                }
                else if (peers.TryGetValue(peer, out var link))
                {
                    link.Send(message);
                    // 거절당한 낯선 연결은 끊는다 (자리가 없는 peer).
                    if (message.Type == Coop.Reject && Room.SeatOf(peer) < 0 && peer != 0)
                        link.Close();
                }
            }
            Room.Outgoing.Clear();
        }

        public void Close()
        {
            if (Room != null)
            {
                var closed = new NetMessage(Coop.Closed);
                foreach (var pair in peers)
                    if (pair.Key != 0)
                        pair.Value.Send(closed);
                foreach (var link in peers.Values)
                    link.Close();
                peers.Clear();
                Server?.Close();
            }
            else
            {
                Send(new NetMessage(Coop.Bye));
            }
            Link?.Close();
            Link = null;
            Room = null;
            Server = null;
        }
    }
}
