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

        public static CoopClient Host(int port, string questId, double planSeconds, Func<Job, IReadOnlyList<DeckCard>> aiDeck, Func<Job, string> aiName, out string error)
        {
            var server = TcpHost.Open(port, out error);
            if (server == null)
                return null;
            var client = new CoopClient { Server = server };
            client.Room = new CoopRoom(0, questId, aiDeck, aiName) { PlanSeconds = planSeconds };
            LoopbackLink.CreatePair(out var mine, out var rooms);
            client.Link = mine;
            client.peers[0] = rooms;
            client.HostAddress = string.Join(" · ", TcpHost.LocalAddresses().Select(a => port == Coop.DefaultPort ? a : a + ":" + port));
            return client;
        }

        public static CoopClient Join(string address, out string error)
        {
            var link = TcpLink.Connect(address, out error);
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
                peers.Remove(peer);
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
