using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Net;
using NUnit.Framework;

namespace ChainKnights.Core.Tests
{
    /// <summary>
    /// 협력 프로토콜: 호스트 방(CoopRoom)과 참가자가 각자 돌리는 BattleSession이 턴마다 같은 지문을 내는지.
    /// 소켓 없이, 방의 Outgoing을 가짜 참가자에게 손으로 배달한다.
    /// </summary>
    public class CoopTests
    {
        /// <summary>참가자 한 명: 자리 번호, 자기 세션, 호스트에게서 받은 메시지 처리.</summary>
        private sealed class FakePlayer
        {
            public int Peer;
            public int Seat = -1;
            public BattleSession Session;
            public PlayerInfo[] Roster;
            public List<NetMessage> Inbox = new List<NetMessage>();
            public int LastClockTurn;
            public int Desyncs;
            public readonly List<NetMessage> Rejects = new List<NetMessage>();

            public void Receive(NetMessage m)
            {
                Inbox.Add(m);
                switch (m.Type)
                {
                    case Coop.Welcome: Seat = m.Int(0); break;
                    case Coop.Reject: Rejects.Add(m); break;
                    case Coop.Roster: Roster = Coop.ReadSeats(m, 2); break;
                    case Coop.Start:
                        Roster = Coop.ReadSeats(m, 3);
                        Session = new BattleSession(Coop.BuildSetup(m.Int(0), m[1], Roster, job => CardText.JobName(job)));
                        Session.StartTurn();
                        break;
                    case Coop.Clock: LastClockTurn = m.Int(0); break;
                    case Coop.Resolve:
                        if (Session.Fingerprint() != m.Int(1))
                            Desyncs++;
                        for (int i = 0; i < BattleRules.MaxArthurs; i++)
                        {
                            var plays = Coop.DecodePlays(m[2 + i]);
                            if (i < Session.Arthurs.Count && Session.Arthurs[i].IsAlive)
                                Session.Submit(i, plays);
                        }
                        Session.ResolveTurn();
                        if (Session.Outcome == BattleOutcome.Ongoing)
                            Session.StartTurn();
                        break;
                }
            }
        }

        private static PlayerInfo Player(string name, Job job) => new PlayerInfo { Name = name, Job = job, Deck = StarterDecks.For(job).ToList() };

        private static void Deliver(CoopRoom room, params FakePlayer[] players)
        {
            foreach (var (peer, message) in room.Outgoing.ToList())
            {
                foreach (var player in players)
                    if (peer == CoopRoom.Broadcast || peer == player.Peer)
                        player.Receive(message);
            }
            room.Outgoing.Clear();
        }

        private static CoopRoom Room(string quest = "start-1") => new CoopRoom(0, quest, job => StarterDecks.For(job), job => CardText.JobName(job), timingSeed: 7);

        [Test]
        public void NetMessage_RoundTrips_TabsNewlinesAndKorean()
        {
            var original = new NetMessage("hello", "가렌\t탭", "줄\n바꿈", "역슬래시\\", "", "끝");
            var decoded = NetMessage.Decode(original.Encode());

            Assert.AreEqual("hello", decoded.Type);
            Assert.AreEqual(original.Fields, decoded.Fields);
            Assert.AreEqual("", decoded[9], "없는 칸은 빈 문자열");
        }

        [Test]
        public void PlayerInfo_And_Plays_RoundTrip()
        {
            var info = Player("이사|콜론:쉼표,", Job.Guardian);
            info.Ready = true;
            var back = PlayerInfo.Decode(info.Encode());

            Assert.AreEqual("이사/콜론.쉼표.", back.Name, "구분 문자는 안전한 글자로 바뀐다");
            Assert.AreEqual(Job.Guardian, back.Job);
            Assert.IsTrue(back.Ready);
            Assert.AreEqual(info.Deck.Select(d => (d.CardId, d.Level)), back.Deck.Select(d => (d.CardId, d.Level)));

            var plays = new List<CardPlay> { new CardPlay(3, TargetRef.Enemy(1, 2)), new CardPlay(9, TargetRef.Ally(0)), new CardPlay(11) };
            var decoded = Coop.DecodePlays(Coop.EncodePlays(plays));
            Assert.AreEqual(3, decoded.Count);
            Assert.AreEqual(BattleSide.Enemy, decoded[0].Target.Side);
            Assert.AreEqual(2, decoded[0].Target.Part);
            Assert.AreEqual(0, decoded[1].Target.Index);
            Assert.AreEqual(-1, decoded[2].Target.Index, "대상 없음도 그대로");
        }

        [Test]
        public void Lobby_SeatsPlayers_RejectsWrongVersion_AndFull()
        {
            var room = Room();
            var players = Enumerable.Range(0, 5).Select(i => new FakePlayer { Peer = i }).ToArray();
            for (int i = 0; i < 4; i++)
                room.Handle(i, new NetMessage(Coop.Hello, Coop.Version, Player("P" + i, Job.Warrior).Encode()));
            room.Handle(4, new NetMessage(Coop.Hello, Coop.Version, Player("P4", Job.Mage).Encode()));
            Deliver(room, players);

            Assert.AreEqual(new[] { 0, 1, 2, 3 }, players.Take(4).Select(p => p.Seat));
            Assert.AreEqual("coop.full", players[4].Rejects.Single()[0]);
            // 넷 다 전사로 들어와도 한 직업에 한 사람: 뒤에 온 사람은 빈 직업을 받는다
            Assert.AreEqual(new[] { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest }, room.Seats.Select(s => s.Job));

            var stale = new FakePlayer { Peer = 9 };
            room.Handle(9, new NetMessage(Coop.Hello, "0", Player("Old", Job.Priest).Encode()));
            Deliver(room, stale);
            Assert.AreEqual("coop.version", stale.Rejects.Single()[0]);
        }

        [Test]
        public void Start_NeedsEveryoneReady_ThenFillsEmptySeatsWithDistinctAiJobs()
        {
            var room = Room();
            var a = new FakePlayer { Peer = 0 };
            var b = new FakePlayer { Peer = 1 };
            room.Handle(0, new NetMessage(Coop.Hello, Coop.Version, Player("가렌", Job.Warrior).Encode()));
            room.Handle(1, new NetMessage(Coop.Hello, Coop.Version, Player("이사", Job.Guardian).Encode()));
            Deliver(room, a, b);

            // 호스트(peer 0)는 처음부터 준비, 참가자는 아직
            Assert.IsTrue(room.Seats[0].Ready);
            Assert.IsFalse(room.CanStart(out var reason));
            Assert.AreEqual("plaza.needReady", reason);
            Assert.IsFalse(room.Start(1));

            var readyB = Player("이사", Job.Guardian); readyB.Ready = true;
            room.Handle(1, new NetMessage(Coop.Update, readyB.Encode()));
            Assert.IsTrue(room.CanStart(out _));
            Assert.IsTrue(room.Start(123));
            Deliver(room, a, b);

            Assert.IsTrue(room.Seats.All(s => s != null));
            Assert.IsTrue(room.Seats[2].IsAi && room.Seats[3].IsAi);
            Assert.AreEqual(new[] { Job.Mage, Job.Priest }, room.Seats.Skip(2).Select(s => s.Job), "사람이 안 고른 직업부터");
            Assert.AreEqual(RoomPhase.WaitingReady, room.Phase);
            Assert.IsNotNull(a.Session);
            Assert.AreEqual(4, a.Session.Arthurs.Count);
            Assert.AreEqual("이사", b.Session.Arthurs[1].Name);
            Assert.AreEqual(room.Session.Fingerprint(), a.Session.Fingerprint());
        }

        [Test]
        public void Lobby_RefusesATakenJob_AndKeepsTheOldOne()
        {
            var room = Room();
            var a = new FakePlayer { Peer = 0 };
            var b = new FakePlayer { Peer = 1 };
            room.Handle(0, new NetMessage(Coop.Hello, Coop.Version, Player("가렌", Job.Warrior).Encode()));
            room.Handle(1, new NetMessage(Coop.Hello, Coop.Version, Player("뤼미에르", Job.Mage).Encode()));
            Deliver(room, a, b);

            room.Handle(1, new NetMessage(Coop.Update, Player("뤼미에르", Job.Warrior).Encode()));
            Deliver(room, a, b);
            Assert.AreEqual("coop.jobTaken", b.Rejects.Single()[0]);
            Assert.AreEqual(Job.Mage, room.Seats[1].Job);
            Assert.AreEqual(Job.Mage, b.Roster[1].Job, "되돌린 자리를 다시 알린다");

            // 비어 있는 직업으로는 바꿀 수 있다
            room.Handle(1, new NetMessage(Coop.Update, Player("뤼미에르", Job.Priest).Encode()));
            Assert.AreEqual(Job.Priest, room.Seats[1].Job);
            Assert.AreEqual(Job.Guardian, room.FreeJob(1, Job.Warrior), "가렌의 전사는 막히고 빈 직업 중 첫째");
        }

        [Test]
        public void Battle_StaysInSync_AcrossTurns_WithAiTimeoutAndSignals()
        {
            var room = Room();
            var a = new FakePlayer { Peer = 0 };
            var b = new FakePlayer { Peer = 1 };
            var pa = Player("가렌", Job.Warrior); pa.Ready = true;
            var pb = Player("뤼미에르", Job.Mage); pb.Ready = true;
            room.Handle(0, new NetMessage(Coop.Hello, Coop.Version, pa.Encode()));
            room.Handle(1, new NetMessage(Coop.Hello, Coop.Version, pb.Encode()));
            room.Handle(0, new NetMessage(Coop.Update, pa.Encode()));
            room.Handle(1, new NetMessage(Coop.Update, pb.Encode()));
            room.PlanSeconds = 5;
            Assert.IsTrue(room.Start(2024));
            Deliver(room, a, b);

            for (int turn = 1; turn <= 4 && room.Session.Outcome == BattleOutcome.Ongoing; turn++)
            {
                Assert.AreEqual(turn, a.Session.Turn);
                Assert.AreEqual(RoomPhase.WaitingReady, room.Phase);
                // 연출을 끝낸 참가자들이 ready를 보내면 시계가 돈다
                room.Handle(0, new NetMessage(Coop.Ready, turn.ToString()));
                room.Tick(0.1);
                Assert.AreEqual(RoomPhase.WaitingReady, room.Phase, "한 명이 아직이면 기다린다");
                room.Handle(1, new NetMessage(Coop.Ready, turn.ToString()));
                Deliver(room, a, b);
                Assert.AreEqual(RoomPhase.Planning, room.Phase);
                Assert.AreEqual(turn, a.LastClockTurn);

                // a는 손패에서 낼 수 있는 만큼 낸다, b는 신호만 보내고 시간을 넘긴다 (빈손 처리)
                var hand = a.Session.Arthurs[0].Hand;
                var plays = new List<CardPlay>();
                int budget = a.Session.Cost;
                foreach (var card in hand)
                {
                    if (card.Card.Cost > budget) continue;
                    budget -= card.Card.Cost;
                    var skill = card.Card.SkillFor(Job.Warrior);
                    var target = skill.Effects.Any(e => e.Target == EffectTarget.EnemySingle) ? TargetRef.Enemy(a.Session.Enemies.First(e => e.IsAlive).Index)
                        : skill.Effects.Any(e => e.Target == EffectTarget.AllySingle) ? TargetRef.Ally(0) : TargetRef.None;
                    plays.Add(new CardPlay(card.InstanceId, target));
                }
                room.Handle(0, new NetMessage(Coop.Submit, turn.ToString(), Coop.EncodePlays(plays)));
                room.Handle(1, new NetMessage(Coop.Signal, turn.ToString(), ((int)SignalKind.Chain).ToString(), ((int)Element.Fire).ToString(), "-1"));
                Deliver(room, a, b);
                Assert.IsTrue(a.Inbox.Any(m => m.Type == Coop.Submitted && m.Int(1) == 0));
                Assert.IsTrue(b.Inbox.Any(m => m.Type == Coop.Signaled && m.Int(1) == 1 && m.Int(2) == (int)SignalKind.Chain));

                // 시간이 다 가면 (AI 동료도 그 사이에 냈고) 공개된다
                for (int i = 0; i < 80 && room.Phase == RoomPhase.Planning; i++)
                    room.Tick(0.1);
                Deliver(room, a, b);
                Assert.AreNotEqual(RoomPhase.Planning, room.Phase, "5초 + 여유 뒤에는 공개된다");
                Assert.AreEqual(0, a.Desyncs, $"턴 {turn} 참가자 a 지문");
                Assert.AreEqual(0, b.Desyncs, $"턴 {turn} 참가자 b 지문");
                if (room.Session.Outcome == BattleOutcome.Ongoing)
                {
                    Assert.AreEqual(room.Session.Fingerprint(), a.Session.Fingerprint(), "공개 뒤 다음 턴도 같은 상태");
                    Assert.AreEqual(a.Session.Fingerprint(), b.Session.Fingerprint());
                }
            }
        }

        [Test]
        public void LeavingMidBattle_HandsTheSeatToAi()
        {
            var room = Room();
            var a = new FakePlayer { Peer = 0 };
            var b = new FakePlayer { Peer = 1 };
            var pa = Player("가렌", Job.Warrior); pa.Ready = true;
            var pb = Player("셀린", Job.Priest); pb.Ready = true;
            room.Handle(0, new NetMessage(Coop.Hello, Coop.Version, pa.Encode()));
            room.Handle(1, new NetMessage(Coop.Hello, Coop.Version, pb.Encode()));
            room.Handle(0, new NetMessage(Coop.Update, pa.Encode()));
            room.Handle(1, new NetMessage(Coop.Update, pb.Encode()));
            room.PlanSeconds = 3;
            room.Start(5);
            room.Handle(0, new NetMessage(Coop.Ready, "1"));
            room.Handle(1, new NetMessage(Coop.Ready, "1"));
            Deliver(room, a, b);

            room.Leave(1);
            Deliver(room, a, b);
            Assert.IsTrue(room.Seats[1].IsAi);
            Assert.IsTrue(a.Inbox.Any(m => m.Type == Coop.Left && m.Int(0) == 1 && m[1] == "셀린"));

            room.Handle(0, new NetMessage(Coop.Submit, "1", ""));
            for (int i = 0; i < 60 && room.Phase == RoomPhase.Planning; i++)
                room.Tick(0.1);
            Deliver(room, a);
            Assert.AreEqual(0, a.Desyncs);
            Assert.AreEqual(2, a.Session.Turn, "나간 자리를 AI가 채워서 턴이 넘어간다");
        }
    }
}
