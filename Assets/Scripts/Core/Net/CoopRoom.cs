using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;

namespace ChainKnights.Core.Net
{
    public enum RoomPhase
    {
        /// <summary>로비: 자리 앉기, 직업·덱 바꾸기, 준비.</summary>
        Lobby,
        /// <summary>턴을 시작했고 모두가 연출을 끝내기를 기다린다 (시계는 아직 멈춤).</summary>
        WaitingReady,
        /// <summary>시계가 돌고 카드를 고른다.</summary>
        Planning,
    }

    /// <summary>
    /// 호스트가 들고 있는 방. 소켓을 모르고, 들어온 메시지를 Handle로 받아 Outgoing에 보낼 것을 쌓는다.
    /// 자기 BattleSession으로 제출을 검증하고 시계를 돌리며, 빈자리와 나간 사람은 AI가 대신 둔다.
    /// </summary>
    public sealed class CoopRoom
    {
        public const double ReadyGraceSeconds = 60;
        public const double TimeoutGraceSeconds = 1.5;
        public const int Broadcast = -1;

        private readonly PlayerInfo[] seats = new PlayerInfo[BattleRules.MaxArthurs];
        private readonly int[] seatPeer = Enumerable.Repeat(-1, BattleRules.MaxArthurs).ToArray();
        private readonly Func<Job, IReadOnlyList<DeckCard>> aiDeck;
        private readonly Func<Job, string> aiName;
        private readonly Random timing;
        private readonly HashSet<int> awaitingReady = new HashSet<int>();
        private readonly double[] aiSubmitAt = new double[BattleRules.MaxArthurs];
        private readonly double[] aiSignalAt = new double[BattleRules.MaxArthurs];
        private double waitElapsed, planElapsed, timeLeft, graceLeft;

        public int HostPeer { get; }
        public string QuestId { get; set; }
        public double PlanSeconds { get; set; } = 20;
        public RoomPhase Phase { get; private set; } = RoomPhase.Lobby;
        public BattleSession Session { get; private set; }
        public int Seed { get; private set; }
        public IReadOnlyList<PlayerInfo> Seats => seats;

        /// <summary>보낼 것. (받는 peer, 메시지). peer가 Broadcast면 모두에게.</summary>
        public List<(int peer, NetMessage message)> Outgoing { get; } = new List<(int, NetMessage)>();

        public CoopRoom(int hostPeer, string questId, Func<Job, IReadOnlyList<DeckCard>> aiDeck, Func<Job, string> aiName, int timingSeed = 0)
        {
            HostPeer = hostPeer;
            QuestId = questId;
            this.aiDeck = aiDeck ?? (job => StarterDecks.For(job));
            this.aiName = aiName ?? (job => CardText.JobName(job));
            timing = new Random(timingSeed == 0 ? Environment.TickCount : timingSeed);
        }

        public int SeatOf(int peer) => Array.IndexOf(seatPeer, peer);
        public int PeerOf(int seat) => seat >= 0 && seat < seatPeer.Length ? seatPeer[seat] : -1;
        public IEnumerable<int> Peers => seatPeer.Where(p => p >= 0);
        public int HumanCount => seatPeer.Count(p => p >= 0);
        public bool InBattle => Phase != RoomPhase.Lobby;

        // ───────────────────────── 로비 ─────────────────────────

        /// <summary>새 연결이 보낸 첫 메시지(hello). 자리를 주면 welcome + roster, 아니면 reject.</summary>
        public void Handle(int peer, NetMessage message)
        {
            switch (message.Type)
            {
                case Coop.Hello: Join(peer, message); break;
                case Coop.Update: UpdatePlayer(peer, PlayerInfo.Decode(message[0])); break;
                case Coop.Bye: Leave(peer); break;
                case Coop.Ready: OnReady(peer, message.Int(0)); break;
                case Coop.Submit: OnSubmit(peer, message.Int(0), message[1]); break;
                case Coop.Signal: OnSignal(peer, message.Int(0), message.Int(1), message.Int(2, -1), message.Int(3, -1)); break;
            }
        }

        private void Join(int peer, NetMessage hello)
        {
            if (hello[0] != Coop.Version)
            {
                Send(peer, new NetMessage(Coop.Reject, "coop.version"));
                return;
            }
            if (InBattle)
            {
                Send(peer, new NetMessage(Coop.Reject, "coop.inBattle"));
                return;
            }
            var info = PlayerInfo.Decode(hello[1]);
            if (info == null)
            {
                Send(peer, new NetMessage(Coop.Reject, "coop.badDeck"));
                return;
            }
            int seat = Array.IndexOf(seatPeer, -1);
            if (SeatOf(peer) >= 0)
                seat = SeatOf(peer);
            if (seat < 0)
            {
                Send(peer, new NetMessage(Coop.Reject, "coop.full"));
                return;
            }
            info.IsAi = false;
            // 호스트는 출발을 누르는 것이 곧 준비다
            info.Ready = peer == HostPeer;
            // 한 직업에 한 사람: 이미 누가 고른 직업이면 빈 직업을 준다. 그 직업의 덱은 참가자가 곧 자기 것으로 보내온다.
            var job = FreeJob(seat, info.Job);
            if (job != info.Job)
            {
                info.Job = job;
                info.Deck = aiDeck(job).ToList();
            }
            seats[seat] = info;
            seatPeer[seat] = peer;
            Send(peer, new NetMessage(Coop.Welcome, seat.ToString()));
            SendRoster();
        }

        private void UpdatePlayer(int peer, PlayerInfo info)
        {
            int seat = SeatOf(peer);
            if (seat < 0 || info == null || InBattle)
                return;
            if (FreeJob(seat, info.Job) != info.Job)
            {
                // 다른 사람이 고른 직업으로는 못 바꾼다: 원래 자리 정보를 다시 알려 되돌리게 한다
                Send(peer, new NetMessage(Coop.Reject, "coop.jobTaken"));
                SendRoster();
                return;
            }
            if (peer == HostPeer)
                info.Ready = true;
            if (info.Ready && Coop.ValidateDeck(info.Deck) != null)
            {
                info.Ready = false;
                Send(peer, new NetMessage(Coop.Reject, "coop.badDeck"));
            }
            info.IsAi = false;
            seats[seat] = info;
            SendRoster();
        }

        public void Leave(int peer)
        {
            int seat = SeatOf(peer);
            if (seat < 0)
                return;
            seatPeer[seat] = -1;
            awaitingReady.Remove(peer);
            if (InBattle)
            {
                // 전투 중에 나가면 그 자리는 AI가 이어서 둔다 (덱은 그대로).
                string name = seats[seat].Name;
                seats[seat].IsAi = true;
                Send(Broadcast, new NetMessage(Coop.Left, seat.ToString(), name));
                if (Phase == RoomPhase.Planning && !Session.HasSubmitted(seat))
                    aiSubmitAt[seat] = planElapsed + 1;
                if (Phase == RoomPhase.WaitingReady && awaitingReady.Count == 0)
                    BeginPlanning();
            }
            else
            {
                seats[seat] = null;
                SendRoster();
            }
        }

        private static readonly Job[] JobOrder = { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };

        /// <summary>seat 자리가 wanted를 가질 수 있으면 wanted, 아니면 다른 자리가 안 고른 첫 직업.</summary>
        public Job FreeJob(int seat, Job wanted)
        {
            bool Taken(Job job) => seats.Where((s, i) => i != seat && s != null && !s.IsAi).Any(s => s.Job == job);
            if (!Taken(wanted))
                return wanted;
            var free = JobOrder.FirstOrDefault(j => !Taken(j));
            return free == Job.None ? wanted : free;
        }

        /// <summary>호스트가 의뢰를 바꾼다. 다른 의뢰면 참가자의 준비를 풀어 다시 확인받는다 (같은 의뢰를 다시 고르면 그대로).</summary>
        public void SetQuest(string questId)
        {
            if (InBattle)
                return;
            if (questId != QuestId)
                for (int i = 0; i < seats.Length; i++)
                    if (seats[i] != null && !seats[i].IsAi && seatPeer[i] != HostPeer)
                        seats[i].Ready = false;
            QuestId = questId;
            SendRoster();
        }

        public void SendRoster()
        {
            Send(Broadcast, Coop.RosterMessage(QuestId, PlanSeconds, seats));
        }

        /// <summary>출발할 수 있나: 의뢰가 있고, 앉은 사람이 모두 준비.</summary>
        public bool CanStart(out string reasonKey)
        {
            reasonKey = null;
            if (InBattle) { reasonKey = "coop.inBattle"; return false; }
            if (string.IsNullOrEmpty(QuestId) || QuestCatalog.Get(QuestId) == null) { reasonKey = "coop.noQuest"; return false; }
            if (HumanCount == 0) { reasonKey = "coop.noPlayers"; return false; }
            for (int i = 0; i < seats.Length; i++)
            {
                if (seatPeer[i] >= 0 && (seats[i] == null || !seats[i].Ready)) { reasonKey = "plaza.needReady"; return false; }
            }
            return true;
        }

        /// <summary>빈자리를 AI로 채우고, 모두에게 start를 보내고, 1턴을 시작한다.</summary>
        public bool Start(int seed)
        {
            if (!CanStart(out _))
                return false;
            // 빈자리는 그 자리 그대로 AI가 앉는다 (자리 번호 = 아서 번호, 사람의 자리는 바뀌지 않는다).
            // 직업은 아직 아무도 고르지 않은 것부터, 넷이 다 찼으면 순서대로 겹쳐도 된다.
            var order = new[] { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };
            var taken = seats.Where(s => s != null).Select(s => s.Job).ToList();
            for (int i = 0; i < seats.Length; i++)
            {
                if (seats[i] != null)
                    continue;
                var job = order.FirstOrDefault(j => !taken.Contains(j));
                if (job == Job.None)
                    job = order[i % order.Length];
                taken.Add(job);
                seats[i] = new PlayerInfo { Name = aiName(job), Job = job, Deck = aiDeck(job).ToList(), Ready = true, IsAi = true };
                seatPeer[i] = -1;
            }
            Seed = seed;
            Session = new BattleSession(Coop.BuildSetup(seed, QuestId, seats, aiName));
            Send(Broadcast, Coop.StartMessage(seed, QuestId, PlanSeconds, seats));
            NextTurn();
            return true;
        }

        // ───────────────────────── 전투 ─────────────────────────

        private void NextTurn()
        {
            Session.StartTurn();
            Phase = RoomPhase.WaitingReady;
            awaitingReady.Clear();
            foreach (var peer in Peers)
                awaitingReady.Add(peer);
            waitElapsed = 0;
            if (awaitingReady.Count == 0)
                BeginPlanning();
        }

        private void OnReady(int peer, int turn)
        {
            if (Phase != RoomPhase.WaitingReady || turn != Session.Turn)
                return;
            awaitingReady.Remove(peer);
            if (awaitingReady.Count == 0)
                BeginPlanning();
        }

        private void BeginPlanning()
        {
            Phase = RoomPhase.Planning;
            planElapsed = 0;
            timeLeft = PlanSeconds;
            graceLeft = TimeoutGraceSeconds;
            for (int i = 0; i < seats.Length; i++)
            {
                bool ai = seats[i] != null && seats[i].IsAi && i < Session.Arthurs.Count && Session.Arthurs[i].IsAlive;
                aiSubmitAt[i] = ai ? 1.5 + timing.NextDouble() * Math.Min(4.5, Math.Max(0.5, PlanSeconds * 0.3)) : double.MaxValue;
                aiSignalAt[i] = ai && timing.NextDouble() < 0.7 ? 0.6 + timing.NextDouble() * Math.Max(0.1, aiSubmitAt[i] - 0.9) : double.MaxValue;
            }
            Send(Broadcast, new NetMessage(Coop.Clock, Session.Turn.ToString(), PlanSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        private void OnSubmit(int peer, int turn, string plays)
        {
            int seat = SeatOf(peer);
            if (seat < 0 || !InBattle || turn != Session.Turn)
                return;
            var result = Session.Submit(seat, Coop.DecodePlays(plays));
            if (!result.Success)
            {
                Send(peer, new NetMessage(Coop.Reject, result.Error));
                return;
            }
            Send(Broadcast, new NetMessage(Coop.Submitted, turn.ToString(), seat.ToString()));
        }

        private void OnSignal(int peer, int turn, int kind, int element, int part)
        {
            int seat = SeatOf(peer);
            if (seat < 0 || !InBattle || turn != Session.Turn)
                return;
            SignalFrom(seat, (SignalKind)kind, element >= 0 ? (Element?)(Element)element : null, part);
        }

        private void SignalFrom(int seat, SignalKind kind, Element? element, int part)
        {
            var result = Session.SendSignal(seat, kind, element, part);
            if (!result.Success)
            {
                int peer = PeerOf(seat);
                if (peer >= 0)
                    Send(peer, new NetMessage(Coop.Reject, result.Error));
                return;
            }
            Send(Broadcast, new NetMessage(Coop.Signaled, Session.Turn.ToString(), seat.ToString(), ((int)kind).ToString(),
                element.HasValue ? ((int)element.Value).ToString() : "-1", part.ToString()));
        }

        /// <summary>호스트가 매 프레임 부른다. 시계, AI 동료, 공개 시점을 여기서 정한다.</summary>
        public void Tick(double dt)
        {
            if (Phase == RoomPhase.WaitingReady)
            {
                waitElapsed += dt;
                if (waitElapsed >= ReadyGraceSeconds)
                    BeginPlanning();
                return;
            }
            if (Phase != RoomPhase.Planning)
                return;

            planElapsed += dt;
            timeLeft -= dt;
            for (int i = 0; i < seats.Length && i < Session.Arthurs.Count; i++)
            {
                if (seats[i] == null || !seats[i].IsAi || !Session.Arthurs[i].IsAlive || Session.HasSubmitted(i))
                    continue;
                if (planElapsed >= aiSignalAt[i])
                {
                    aiSignalAt[i] = double.MaxValue;
                    AiSignal(i);
                }
                if (planElapsed >= aiSubmitAt[i])
                {
                    // 사람 동료의 마지막 부탁 신호를 따른다 (호스트가 정하니 모두 같은 결과)
                    int self = i;
                    var heed = Session.Signals.LastOrDefault(s => s.ArthurIndex != self && BattleAI.IsRequest(s.Kind)
                        && s.ArthurIndex < seats.Length && seats[s.ArthurIndex] != null && !seats[s.ArthurIndex].IsAi);
                    Session.Submit(i, BattleAI.ChoosePlays(Session, i, heed));
                    Send(Broadcast, new NetMessage(Coop.Submitted, Session.Turn.ToString(), i.ToString()));
                }
            }

            bool everyoneReady = Session.Arthurs.Where(a => a.IsAlive).All(a => Session.HasSubmitted(a.Index));
            if (timeLeft <= 0)
                graceLeft -= dt;
            if (everyoneReady || graceLeft <= 0)
                ResolveNow();
        }

        private void AiSignal(int seat)
        {
            var arthur = Session.Arthurs[seat];
            if (arthur.Hp < arthur.MaxHp * 0.45)
            {
                SignalFrom(seat, SignalKind.NeedHeal, null, -1);
                return;
            }
            var cards = BattleAI.ChoosePlays(Session, seat).Select(p => arthur.FindInHand(p.InstanceId).Card).ToList();
            if (cards.Count == 0)
                return;
            double roll = timing.NextDouble();
            int part = FirstAlivePart();
            if (roll < 0.4)
                SignalFrom(seat, SignalKind.Chain, cards[0].Element, -1);
            else if (cards.Any(c => c.Category == SkillCategory.Support))
                SignalFrom(seat, SignalKind.Buff, null, -1);
            else if (roll < 0.7 && part >= 0)
                SignalFrom(seat, SignalKind.FocusPart, null, part);
            else
                SignalFrom(seat, SignalKind.Attack, null, -1);
        }

        private int FirstAlivePart()
        {
            foreach (var enemy in Session.Enemies.Where(e => e.IsAlive))
            {
                var part = enemy.Parts.FirstOrDefault(p => !p.IsDestroyed);
                if (part != null)
                    return part.Index;
            }
            return -1;
        }

        /// <summary>제출을 모아 모두에게 공개하고, 자기 세션도 처리한다. 끝났으면 로비로.</summary>
        private void ResolveNow()
        {
            // 내지 않은 사람은 빈손으로 제출한 것으로 친다. 참가자도 똑같이 하므로 (살아 있는 모든 자리에 Submit) 무작위 순서가 같다.
            foreach (var arthur in Session.Arthurs)
                if (arthur.IsAlive && !Session.HasSubmitted(arthur.Index))
                    Session.Submit(arthur.Index, Array.Empty<CardPlay>());
            var fields = new List<string> { Session.Turn.ToString(), Session.Fingerprint().ToString() };
            for (int i = 0; i < BattleRules.MaxArthurs; i++)
                fields.Add(Session.Submissions.TryGetValue(i, out var plays) ? Coop.EncodePlays(plays) : "");
            Send(Broadcast, new NetMessage(Coop.Resolve, fields));
            Session.ResolveTurn();
            if (Session.Outcome == BattleOutcome.Ongoing)
            {
                NextTurn();
                return;
            }
            // 전투 끝: 로비로 돌아간다. AI가 채운 자리는 비우고, 사람의 준비는 그대로 둔다 (같은 의뢰를 바로 다시 갈 수 있게).
            Phase = RoomPhase.Lobby;
            for (int i = 0; i < seats.Length; i++)
                if (seats[i] != null && seats[i].IsAi)
                    seats[i] = null;
            SendRoster();
        }

        private void Send(int peer, NetMessage message) => Outgoing.Add((peer, message));
    }
}
