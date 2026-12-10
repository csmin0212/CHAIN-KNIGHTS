using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using NUnit.Framework;

namespace ChainKnights.Core.Tests
{
    public class BattleSessionTests
    {
        // 카드 번호 (Docs/카드목록.md)
        private const int Marose = 1;        // 전사 화 ★1 코스트1: 자신 1턴 물리 피해 +190 (각성 +317, 드로우 +1)
        private const int Gaheris = 3;       // 전사 화 ★2 코스트3: 단일 물리 507
        private const int Pellinore = 7;     // 수호자 화 ★2 코스트2: 단일 물리 341
        private const int Bagdemagus = 11;   // 전사 화 ★2 코스트2: 단일 물리 341 (각성 558)
        private const int Lamorak = 16;      // 마법사 화 ★2 코스트2: 단일 마법 341
        private const int Dietrich = 28;     // 수호자 화 ★3 코스트2: 적 3턴 물리 피해 −175 (각성 −278)
        private const int Ebain = 131;       // 사제 광 ★3 코스트2: 자신 회복 508 (각성: 아군 1명 839)
        private const int Achilles = 171;    // 전사 암 ★3 코스트4: 단일 물리 746 (각성 1232 + 20% 행동 정지)
        private const int BlondIseult = 177; // 마법사 암 ★4 코스트2: 8턴 독 154 (각성 307)

        /// <summary>덱을 채우는 코스트 2짜리 카드들. 덱 앞쪽 5장이 첫 손패가 되도록 뒤에 붙인다.</summary>
        private static readonly int[] Fillers = { 221, 222, 223, 41, 87, 115, 155, 121, 118, 158 };

        private sealed class FixedRandom : IBattleRandom
        {
            private readonly double value;

            public FixedRandom(double value)
            {
                this.value = value;
            }

            public double NextDouble() => value;

            public int Next(int maxExclusive) => 0;
        }

        /// <summary>0.99면 크리티컬과 행동 정지가 나지 않고, 0이면 항상 난다.</summary>
        private static readonly IBattleRandom NoLuck = new FixedRandom(0.99);

        private static List<DeckCard> Deck(params int[] first)
        {
            var ids = first.Concat(Fillers.Where(f => !first.Contains(f))).Take(BattleRules.DeckSize);
            return ids.Select(id => new DeckCard(id)).ToList();
        }

        private static ArthurSetup Arthur(string name, Job job, List<DeckCard> deck, int maxHp = 5000)
        {
            return new ArthurSetup { Name = name, Job = job, MaxHp = maxHp, Deck = deck };
        }

        private static EnemySetup Dummy(
            Element element = Element.Light,
            int maxHp = 100000,
            int physicalDefense = 0,
            IEnemyBrain brain = null,
            params PartSetup[] parts)
        {
            return new EnemySetup
            {
                Name = "허수아비",
                Element = element,
                MaxHp = maxHp,
                PhysicalDefense = physicalDefense,
                Brain = brain,
                Parts = parts,
            };
        }

        private static IEnemyBrain EveryTurn(params EnemyAction[] actions) => new PatternBrain(_ => actions);

        private static BattleSession Battle(IBattleRandom random, EnemySetup enemy, params ArthurSetup[] arthurs)
        {
            return new BattleSession(new BattleSetup
            {
                Arthurs = arthurs,
                Enemies = new[] { enemy },
                Random = random,
                ShuffleDecks = false,
            });
        }

        [Test]
        public void OpeningChain_PutsASharedElementInMyHandAndAnAllysHand_AndTheAiLeadsWithIt()
        {
            var jobs = new[] { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };
            for (int seed = 1; seed <= 20; seed++)
            {
                var battle = new BattleSession(new BattleSetup
                {
                    Arthurs = jobs.Select((job, i) => new ArthurSetup { Name = job.ToString(), Job = job, MaxHp = 6000, PhysicalDefense = 100, MagicDefense = 100, Deck = StarterDecks.For(job) }).ToList(),
                    Enemies = new[] { Encounters.Golem(Element.Fire), Encounters.Golem(Element.Wind) },
                    Random = new SeededBattleRandom(seed),
                    OpeningChain = true,
                });
                battle.StartTurn();
                Assert.IsTrue(battle.OpeningChainElement.HasValue, "seed " + seed);
                var element = battle.OpeningChainElement.Value;
                Assert.IsTrue(battle.Arthurs[0].Hand.Any(c => c.Card.Element == element), "my hand, seed " + seed);
                Assert.IsTrue(battle.Arthurs.Skip(1).Any(a => a.Hand.Any(c => c.Card.Element == element)), "an ally's hand, seed " + seed);
                Assert.AreEqual(BattleRules.HandSize, battle.Arthurs[1].Hand.Count, "hand size after swap");
                // 그 속성을 쥔 동료의 AI는 1턴에 그 카드를 낸다
                bool someAllyLeads = battle.Arthurs.Skip(1).Any(ally =>
                    BattleAI.ChoosePlays(battle, ally.Index).Any(p => ally.FindInHand(p.InstanceId).Card.Element == element));
                Assert.IsTrue(someAllyLeads, "an ai ally leads with the chain element, seed " + seed);
            }
        }

        private static BattleSession FourParty(int seed, int hpFloor = 0)
        {
            var jobs = new[] { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };
            return new BattleSession(new BattleSetup
            {
                Arthurs = jobs.Select(job => new ArthurSetup { Name = job.ToString(), Job = job, MaxHp = 6000, PhysicalDefense = 100, MagicDefense = 100, Deck = StarterDecks.For(job) }).ToList(),
                Enemies = new[] { Encounters.Glacies(RaidDifficulty.Hard) },
                Random = new SeededBattleRandom(seed),
                ArthurHpFloor = hpFloor,
            });
        }

        [Test]
        public void Heed_ChainSignal_AllyThatCanHeedLeadsWithThatElement()
        {
            int checkedCases = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                var battle = FourParty(seed);
                battle.StartTurn();
                foreach (var element in battle.Arthurs[0].Hand.Select(c => c.Card.Element).Distinct())
                {
                    var signal = new BattleSignal(0, SignalKind.Chain, element);
                    for (int ally = 1; ally < 4; ally++)
                    {
                        if (!BattleAI.CanHeed(battle, ally, signal))
                            continue;
                        checkedCases++;
                        var plays = BattleAI.ChoosePlays(battle, ally, signal);
                        Assert.IsTrue(plays.Any(p => battle.Arthurs[ally].FindInHand(p.InstanceId).Card.Element == element), $"seed {seed} ally {ally} {element}");
                        Assert.IsTrue(battle.Submit(ally, plays).Success);
                    }
                }
            }
            Assert.Greater(checkedCases, 0);
        }

        [Test]
        public void Heed_FocusPart_TargetsThatPart_AndOwnSignalIsIgnored()
        {
            var battle = FourParty(3);
            battle.StartTurn();
            var focus = new BattleSignal(0, SignalKind.FocusPart, partIndex: 1);
            for (int ally = 1; ally < 4; ally++)
                foreach (var play in BattleAI.ChoosePlays(battle, ally, focus).Where(p => p.Target.Side == BattleSide.Enemy && p.Target.Index >= 0))
                    Assert.AreEqual(1, play.Target.Part);
            // 제 신호는 부탁으로 듣지 않는다 (없을 때와 같다)
            var own = new BattleSignal(1, SignalKind.FocusPart, partIndex: 1);
            CollectionAssert.AreEqual(
                BattleAI.ChoosePlays(battle, 1).Select(p => p.InstanceId).ToList(),
                BattleAI.ChoosePlays(battle, 1, own).Select(p => p.InstanceId).ToList());
        }

        [Test]
        public void HpFloor_KeepsArthursStanding_AndArrangeChainGivesEveryoneTheElement()
        {
            var battle = FourParty(5, hpFloor: 1);
            for (int turn = 0; turn < 6 && battle.Outcome == BattleOutcome.Ongoing; turn++)
            {
                battle.StartTurn();
                Assert.IsTrue(battle.ArrangeChain(Element.Wind) || battle.Arthurs.Any(a => !a.Hand.Any()), "turn " + battle.Turn);
                foreach (var arthur in battle.Arthurs)
                    Assert.IsTrue(arthur.Hand.Any(c => c.Card.Element == Element.Wind && c.Card.Cost <= battle.Cost), $"turn {battle.Turn} {arthur.Name}");
                Assert.AreEqual(BattleRules.HandSize, battle.Arthurs[0].Hand.Count);
                battle.ResolveTurn();
                Assert.IsTrue(battle.Arthurs.All(a => a.Hp >= 1), "everyone stands, turn " + battle.Turn);
            }
        }

        private static int InHand(BattleSession battle, int arthurIndex, int cardId)
        {
            return battle.Arthurs[arthurIndex].Hand.First(c => c.Card.Id == cardId).InstanceId;
        }

        private static CardPlay Play(BattleSession battle, int arthurIndex, int cardId, TargetRef target)
        {
            return new CardPlay(InHand(battle, arthurIndex, cardId), target);
        }

        private static void SubmitOk(BattleSession battle, int arthurIndex, params CardPlay[] plays)
        {
            var result = battle.Submit(arthurIndex, plays);
            Assert.IsTrue(result.Success, result.Error);
        }

        private static int DamageTo(IEnumerable<BattleEvent> events, BattleSide side)
        {
            return events.Where(e => e.Type == BattleEventType.Damage && e.TargetSide == side).Sum(e => e.Value);
        }

        // ───────────── 코스트와 손패 ─────────────

        [Test]
        public void Cost_StartsAt3_GrowsByOne_CapsAt10()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, Deck()));

            var costs = new List<int>();
            for (int turn = 1; turn <= 9; turn++)
            {
                battle.StartTurn();
                costs.Add(battle.Cost);
                battle.ResolveTurn();
            }

            CollectionAssert.AreEqual(new[] { 3, 4, 5, 6, 7, 8, 9, 10, 10 }, costs);
        }

        [Test]
        public void Hand_StartsWithFive_AndDrawsOnePerTurn()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, Deck(Pellinore, Marose)));
            battle.StartTurn();
            Assert.AreEqual(5, battle.Arthurs[0].Hand.Count);

            SubmitOk(battle, 0, Play(battle, 0, Pellinore, TargetRef.Enemy(0)), Play(battle, 0, Marose, TargetRef.None));
            battle.ResolveTurn();
            Assert.AreEqual(3, battle.Arthurs[0].Hand.Count);

            battle.StartTurn();
            Assert.AreEqual(4, battle.Arthurs[0].Hand.Count);
        }

        [Test]
        public void Cards_CycleThroughDiscard_WhenDrawPileRunsOut()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, Deck()));

            for (int turn = 1; turn <= 8; turn++)
            {
                battle.StartTurn();
                var arthur = battle.Arthurs[0];
                Assert.AreEqual(BattleRules.DeckSize, arthur.Hand.Count + arthur.DrawPileCount + arthur.DiscardCount);
                Assert.That(arthur.Hand, Is.Not.Empty);

                SubmitOk(battle, 0, new CardPlay(arthur.Hand[0].InstanceId, TargetRef.Enemy(0)));
                battle.ResolveTurn();
            }
        }

        [Test]
        public void DrawEffect_AddsCardsNextTurn()
        {
            // 전사가 불꽃 숫돌을 쓰면 각성해서 다음 턴 드로우 +1.
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Warrior, Deck(Marose, Bagdemagus)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Marose, TargetRef.None), Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)));
            battle.ResolveTurn();

            battle.StartTurn();

            Assert.AreEqual(5, battle.Arthurs[0].Hand.Count); // 3장 + 기본 1장 + 드로우 1장
        }

        // ───────────── 제출 검증 ─────────────

        [Test]
        public void Submit_RejectsCardsOverTheTurnCost()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, Deck(Pellinore, Bagdemagus)));
            battle.StartTurn();

            var result = battle.Submit(0, new[]
            {
                Play(battle, 0, Pellinore, TargetRef.Enemy(0)),
                Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)),
            });

            Assert.IsFalse(result.Success);
            StringAssert.Contains("코스트", result.Error);
        }

        [Test]
        public void Submit_RejectsCardsNotInHand()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, Deck()));
            battle.StartTurn();
            int notInHand = battle.Arthurs[0].Hand.Max(c => c.InstanceId) + 1;

            Assert.IsFalse(battle.Submit(0, new[] { new CardPlay(notInHand, TargetRef.Enemy(0)) }).Success);
        }

        [Test]
        public void Submit_RequiresAnEnemyTarget_ForSingleTargetAttacks()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, Deck(Pellinore)));
            battle.StartTurn();

            Assert.IsFalse(battle.Submit(0, new[] { Play(battle, 0, Pellinore, TargetRef.None) }).Success);
        }

        [Test]
        public void HasSubmitted_TellsOnlyWhetherAnArthurHasChosen()
        {
            var battle = Battle(NoLuck, Dummy(),
                Arthur("A", Job.Guardian, Deck(Pellinore)),
                Arthur("B", Job.Guardian, Deck()));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Pellinore, TargetRef.Enemy(0)));

            Assert.IsTrue(battle.HasSubmitted(0));
            Assert.IsFalse(battle.HasSubmitted(1));

            battle.ResolveTurn();
            battle.StartTurn();
            Assert.IsFalse(battle.HasSubmitted(0));
        }

        [Test]
        public void Submit_CanBeChangedBeforeResolving()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, Deck(Pellinore, Marose)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Pellinore, TargetRef.Enemy(0)));
            SubmitOk(battle, 0, Play(battle, 0, Marose, TargetRef.None));

            var events = battle.ResolveTurn();

            Assert.AreEqual(0, DamageTo(events, BattleSide.Enemy));
        }

        // ───────────── 피해, 각성, 속성, 체인 ─────────────

        [Test]
        public void Damage_IsTheCardValue_WithoutAwakening()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, Deck(Bagdemagus)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)));

            Assert.AreEqual(341, DamageTo(battle.ResolveTurn(), BattleSide.Enemy));
        }

        [Test]
        public void Damage_UsesAwakenedSkill_WhenJobMatches()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Warrior, Deck(Bagdemagus)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)));

            var events = battle.ResolveTurn();

            Assert.AreEqual(558, DamageTo(events, BattleSide.Enemy));
            Assert.IsTrue(events.Single(e => e.Type == BattleEventType.CardPlayed).IsAwakened);
        }

        [TestCase(Element.Wind, 682)] // 화 → 풍: 200%
        [TestCase(Element.Ice, 171)]  // 빙 → 화: 화가 불리, 50%
        [TestCase(Element.Light, 341)]
        public void Damage_AppliesElementMultiplier(Element enemyElement, int expected)
        {
            var battle = Battle(NoLuck, Dummy(enemyElement), Arthur("A", Job.Guardian, Deck(Bagdemagus)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)));

            Assert.AreEqual(expected, DamageTo(battle.ResolveTurn(), BattleSide.Enemy));
        }

        [Test]
        public void Damage_Critical_IsOneAndAHalfTimes()
        {
            var battle = Battle(new FixedRandom(0.0), Dummy(), Arthur("A", Job.Guardian, Deck(Bagdemagus)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)));

            var damage = battle.ResolveTurn().Single(e => e.Type == BattleEventType.Damage);

            Assert.IsTrue(damage.IsCritical);
            Assert.AreEqual(512, damage.Value); // 341 × 1.5 = 511.5
        }

        [Test]
        public void Chain_TwoArthursSameElement_Multiplies1Point2()
        {
            var battle = Battle(NoLuck, Dummy(),
                Arthur("A", Job.Guardian, Deck(Bagdemagus)),
                Arthur("B", Job.Guardian, Deck(Lamorak)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)));
            SubmitOk(battle, 1, Play(battle, 1, Lamorak, TargetRef.Enemy(0)));

            var events = battle.ResolveTurn();

            Assert.AreEqual(2, events.Single(e => e.Type == BattleEventType.Chain).Chain);
            Assert.AreEqual(409 * 2, DamageTo(events, BattleSide.Enemy)); // 341 × 1.2 = 409.2
        }

        [Test]
        public void Chain_IsNotFormed_ByOneArthursOwnCards()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, Deck(Bagdemagus, Lamorak)));
            battle.StartTurn();
            battle.ResolveTurn();
            battle.StartTurn(); // 코스트 4
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)), Play(battle, 0, Lamorak, TargetRef.Enemy(0)));

            var events = battle.ResolveTurn();

            Assert.IsFalse(events.Any(e => e.Type == BattleEventType.Chain));
            Assert.AreEqual(341 * 2, DamageTo(events, BattleSide.Enemy));
        }

        [Test]
        public void Chain_CountMatchesRevealedCards_WhenTheFirstCardWinsTheBattle()
        {
            // 첫 카드에 적이 쓰러져도 둘째 카드는 공개된다: 「2체인」인데 카드가 한 장만 보이면 안 된다
            var battle = Battle(NoLuck, Dummy(maxHp: 100),
                Arthur("A", Job.Guardian, Deck(Bagdemagus)),
                Arthur("B", Job.Guardian, Deck(Lamorak)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)));
            SubmitOk(battle, 1, Play(battle, 1, Lamorak, TargetRef.Enemy(0)));

            var events = battle.ResolveTurn();

            var chain = events.Single(e => e.Type == BattleEventType.Chain);
            var played = events.Where(e => e.Type == BattleEventType.CardPlayed).ToList();
            Assert.AreEqual(2, chain.Chain);
            Assert.AreEqual(2, played.Count);
            Assert.AreEqual(chain.Chain, played.Where(p => p.Element == chain.Element).Select(p => p.ActorIndex).Distinct().Count());
            Assert.AreEqual(1, played.Count(p => p.Fizzled));
            Assert.AreEqual(1, events.Count(e => e.Type == BattleEventType.Damage));
            Assert.AreEqual(BattleOutcome.Victory, battle.Outcome);
        }

        [Test]
        public void Chain_EveryChainEvent_MatchesDistinctArthursOfThatElementAmongRevealedCards()
        {
            // 넷이 아무렇게나 낸 판을 여러 번: 체인 이벤트 수치 = 공개된 그 속성 카드의 서로 다른 아서 수, 체인 없는 속성은 2명 미만
            for (int seed = 1; seed <= 40; seed++)
            {
                var battle = FourParty(seed);
                for (int turn = 0; turn < 6 && battle.Outcome == BattleOutcome.Ongoing; turn++)
                {
                    battle.StartTurn();
                    foreach (var arthur in battle.Arthurs.Where(a => a.IsAlive))
                        battle.Submit(arthur.Index, BattleAI.ChoosePlays(battle, arthur.Index));
                    var events = battle.ResolveTurn();
                    var played = events.Where(e => e.Type == BattleEventType.CardPlayed).ToList();
                    int submitted = battle.Submissions.Values.Sum(p => p.Count);
                    Assert.AreEqual(submitted, played.Count, $"seed {seed} turn {battle.Turn}: 낸 카드가 모두 공개돼야 한다");
                    foreach (var group in played.GroupBy(p => p.Element))
                    {
                        int people = group.Select(p => p.ActorIndex).Distinct().Count();
                        var chain = events.Where(e => e.Type == BattleEventType.Chain && e.Element == group.Key).ToList();
                        if (people >= 2)
                            Assert.AreEqual(people, chain.Single().Chain, $"seed {seed} turn {battle.Turn} {group.Key}");
                        else
                            Assert.IsEmpty(chain, $"seed {seed} turn {battle.Turn} {group.Key}: 혼자 낸 속성은 체인이 아니다");
                        Assert.IsTrue(group.All(p => p.Chain == people), $"seed {seed} turn {battle.Turn} {group.Key}: 카드의 체인 수");
                    }
                }
            }
        }

        [Test]
        public void SupportCards_ResolveBeforeAttacks_EvenIfChosenLater()
        {
            // 수호자가 쓰면 불꽃 숫돌은 각성하지 않아 자신 물리 피해 +190.
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, Deck(Bagdemagus, Marose)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)), Play(battle, 0, Marose, TargetRef.None));

            Assert.AreEqual(341 + 190, DamageTo(battle.ResolveTurn(), BattleSide.Enemy));
        }

        [TestCase(100, 241)]
        [TestCase(1000, 1)] // 방어가 피해보다 커도 최소 1
        public void Damage_IsReducedByDefense_ToAMinimumOfOne(int defense, int expected)
        {
            var battle = Battle(NoLuck, Dummy(physicalDefense: defense), Arthur("A", Job.Guardian, Deck(Bagdemagus)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)));

            Assert.AreEqual(expected, DamageTo(battle.ResolveTurn(), BattleSide.Enemy));
        }

        [Test]
        public void AllEnemiesAwakening_HitsEveryEnemy()
        {
            // 영겁의 염검(코스트 5)은 전사가 쓰면 적 전체 4885.
            var battle = new BattleSession(new BattleSetup
            {
                Arthurs = new[] { Arthur("A", Job.Warrior, Deck(37)) },
                Enemies = new[] { Dummy(), Dummy() },
                Random = NoLuck,
                ShuffleDecks = false,
            });
            battle.StartTurn();
            battle.ResolveTurn();
            battle.StartTurn();
            battle.ResolveTurn();
            battle.StartTurn(); // 코스트 5
            SubmitOk(battle, 0, Play(battle, 0, 37, TargetRef.Enemy(0)));

            var damages = battle.ResolveTurn().Where(e => e.Type == BattleEventType.Damage).ToList();

            CollectionAssert.AreEquivalent(new[] { 0, 1 }, damages.Select(e => e.TargetIndex));
            Assert.That(damages.All(e => e.Value == 4885));
        }

        // ───────────── 적 행동, 부위, 디버프 ─────────────

        [Test]
        public void Enemy_AttacksTheTelegraphedArthur()
        {
            var brain = EveryTurn(EnemyAction.Attack("물기", StatType.Physical, 500));
            var battle = Battle(NoLuck, Dummy(brain: brain), Arthur("A", Job.Guardian, Deck()));
            battle.StartTurn();

            Assert.AreEqual(0, battle.Enemies[0].Intents.Single().TargetArthurIndex);
            battle.ResolveTurn();
            Assert.AreEqual(4500, battle.Arthurs[0].Hp);
        }

        [Test]
        public void DamageDown_ReducesEnemyAttack()
        {
            // 수호자가 쓰면 매캐한 연막탄이 각성: 적 3턴 물리 피해 −278.
            var brain = EveryTurn(EnemyAction.Attack("물기", StatType.Physical, 500));
            var battle = Battle(NoLuck, Dummy(brain: brain), Arthur("A", Job.Guardian, Deck(Dietrich)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Dietrich, TargetRef.Enemy(0)));
            battle.ResolveTurn();

            Assert.AreEqual(5000 - (500 - 278), battle.Arthurs[0].Hp);
        }

        [Test]
        public void DestroyingAPart_HitsTheBody_AndCancelsThatPartsAction()
        {
            var arm = new PartSetup { Name = "팔", MaxHp = 300 };
            var brain = EveryTurn(EnemyAction.Attack("팔 휘두르기", StatType.Physical, 500, sourcePart: 0));
            var battle = Battle(NoLuck, Dummy(maxHp: 10000, brain: brain, parts: arm), Arthur("A", Job.Guardian, Deck(Bagdemagus)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0, part: 0)));

            var events = battle.ResolveTurn();

            Assert.IsTrue(battle.Enemies[0].Parts[0].IsDestroyed);
            Assert.AreEqual(10000 - 341, battle.Enemies[0].Hp);
            Assert.IsTrue(events.Any(e => e.Type == BattleEventType.PartDestroyed));
            Assert.IsTrue(events.Any(e => e.Type == BattleEventType.EnemyActionCanceled));
            Assert.AreEqual(5000, battle.Arthurs[0].Hp);
        }

        [Test]
        public void Part_UsesItsOwnElementMultipliers()
        {
            // 아이스 드래곤의 팔: 화 25%.
            var arm = new PartSetup
            {
                Name = "팔",
                MaxHp = 10000,
                ElementMultipliers = new Dictionary<Element, double> { { Element.Fire, 0.25 } },
            };
            var battle = Battle(NoLuck, Dummy(Element.Ice, parts: arm), Arthur("A", Job.Guardian, Deck(Bagdemagus)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0, part: 0)));

            Assert.AreEqual(85, DamageTo(battle.ResolveTurn(), BattleSide.Enemy)); // 341 × 0.25 = 85.25
        }

        [Test]
        public void Stun_CancelsTheEnemysActionsThatTurn()
        {
            var brain = EveryTurn(EnemyAction.Attack("물기", StatType.Physical, 500));
            var battle = Battle(new FixedRandom(0.0), Dummy(brain: brain), Arthur("A", Job.Warrior, Deck(Achilles)));
            battle.StartTurn();
            battle.ResolveTurn();
            Assert.AreEqual(4500, battle.Arthurs[0].Hp);

            battle.StartTurn(); // 코스트 4
            SubmitOk(battle, 0, Play(battle, 0, Achilles, TargetRef.Enemy(0)));
            var events = battle.ResolveTurn();
            Assert.IsTrue(events.Any(e => e.Type == BattleEventType.Stunned));
            Assert.AreEqual(4500, battle.Arthurs[0].Hp);

            battle.StartTurn();
            battle.ResolveTurn();
            Assert.AreEqual(4000, battle.Arthurs[0].Hp);
        }

        [Test]
        public void Poison_TicksAtTurnEnd_IgnoringDefense()
        {
            // 마법사가 쓰면 맹독 병이 각성: 8턴 매 턴 독 307.
            var battle = Battle(NoLuck, Dummy(maxHp: 10000, physicalDefense: 1000), Arthur("A", Job.Mage, Deck(BlondIseult)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, BlondIseult, TargetRef.Enemy(0)));
            battle.ResolveTurn();
            Assert.AreEqual(10000 - 307, battle.Enemies[0].Hp);

            battle.StartTurn();
            battle.ResolveTurn();
            Assert.AreEqual(10000 - 307 * 2, battle.Enemies[0].Hp);
        }

        [Test]
        public void Heal_RestoresTheChosenAlly()
        {
            var brain = new PatternBrain(turn => turn == 1
                ? new[] { EnemyAction.Attack("브레스", StatType.Magic, 1000, targetsAll: true) }
                : Array.Empty<EnemyAction>());
            var battle = Battle(NoLuck, Dummy(brain: brain),
                Arthur("힐러", Job.Priest, Deck(Ebain), maxHp: 6000),
                Arthur("탱커", Job.Guardian, Deck(), maxHp: 6000));
            battle.StartTurn();
            battle.ResolveTurn();
            Assert.AreEqual(5000, battle.Arthurs[1].Hp);

            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Ebain, TargetRef.Ally(1)));
            battle.ResolveTurn();

            Assert.AreEqual(5000 + 839, battle.Arthurs[1].Hp);
            Assert.AreEqual(5000, battle.Arthurs[0].Hp);
        }

        // ───────────── 신호 ─────────────

        [Test]
        public void Signals_AreSharedDuringPlanning_AndClearedNextTurn()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Warrior, Deck()), Arthur("B", Job.Priest, Deck()));
            battle.StartTurn();

            Assert.IsTrue(battle.SendSignal(0, SignalKind.Attack).Success);
            Assert.IsTrue(battle.SendSignal(1, SignalKind.Chain, Element.Wind).Success);
            Assert.AreEqual(2, battle.Signals.Count);
            Assert.AreEqual(Element.Wind, battle.Signals[1].Element);

            battle.ResolveTurn();
            Assert.IsFalse(battle.SendSignal(0, SignalKind.Attack).Success);

            battle.StartTurn();
            Assert.That(battle.Signals, Is.Empty);
        }

        [Test]
        public void Signals_AreLimitedPerTurn()
        {
            var battle = Battle(NoLuck, Dummy(), Arthur("A", Job.Warrior, Deck()));
            battle.StartTurn();

            for (int i = 0; i < BattleRules.SignalsPerTurn; i++)
                Assert.IsTrue(battle.SendSignal(0, SignalKind.NeedHeal).Success);
            Assert.IsFalse(battle.SendSignal(0, SignalKind.NeedHeal).Success);
        }

        [Test]
        public void Signals_NeedAnElementForChain_AndALivePartForFocus()
        {
            var claw = new PartSetup { Name = "얼음 발톱", MaxHp = 100 };
            var battle = Battle(NoLuck, Dummy(parts: claw), Arthur("A", Job.Warrior, Deck()));
            battle.StartTurn();

            Assert.IsFalse(battle.SendSignal(0, SignalKind.Chain).Success);
            Assert.IsFalse(battle.SendSignal(0, SignalKind.FocusPart, partIndex: 3).Success);
            Assert.IsTrue(battle.SendSignal(0, SignalKind.FocusPart, partIndex: 0).Success);
        }

        // ───────────── 승패와 덱 규칙 ─────────────

        [Test]
        public void Victory_WhenAllEnemiesFall()
        {
            var battle = Battle(NoLuck, Dummy(maxHp: 300), Arthur("A", Job.Guardian, Deck(Bagdemagus)));
            battle.StartTurn();
            SubmitOk(battle, 0, Play(battle, 0, Bagdemagus, TargetRef.Enemy(0)));
            battle.ResolveTurn();

            Assert.AreEqual(BattleOutcome.Victory, battle.Outcome);
            Assert.AreEqual(BattlePhase.Ended, battle.Phase);
            Assert.Throws<InvalidOperationException>(() => battle.StartTurn());
        }

        [Test]
        public void Defeat_WhenAllArthursFall()
        {
            var brain = EveryTurn(EnemyAction.Attack("물기", StatType.Physical, 500));
            var battle = Battle(NoLuck, Dummy(brain: brain), Arthur("A", Job.Guardian, Deck(), maxHp: 400));
            battle.StartTurn();
            battle.ResolveTurn();

            Assert.AreEqual(BattleOutcome.Defeat, battle.Outcome);
        }

        [Test]
        public void Deck_MustHaveTenCards_WithUniqueNames()
        {
            var nine = Deck().Take(9).ToList();
            var duplicate = Deck(Pellinore).Take(9).Append(new DeckCard(Pellinore)).ToList();

            Assert.Throws<ArgumentException>(() => Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, nine)));
            Assert.Throws<ArgumentException>(() => Battle(NoLuck, Dummy(), Arthur("A", Job.Guardian, duplicate)));
        }
    }
}
