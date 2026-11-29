using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using NUnit.Framework;

namespace ChainKnights.Core.Tests
{
    /// <summary>꿈의 보스 하얀 왕 (Encounters.WhiteKing, Docs/설계_꿈.md).</summary>
    public class WhiteKingTests
    {
        [Test]
        public void Pattern_SpearAndBlade_ThenGather_ThenWhiteBreathOnTurnThree()
        {
            var king = Encounters.WhiteKing();
            Assert.AreEqual(Encounters.WhiteKingArt, king.Art);
            Assert.AreEqual(2, king.Parts.Count);

            var turn1 = king.Brain.Decide(null, 1, null);
            Assert.IsTrue(turn1.Any(a => a.SourcePart == 0 && a.Kind == EnemyActionKind.Attack), "1턴: 창의 결정이 서리 창");
            Assert.IsFalse(turn1.Any(a => a.TargetsAll), "1턴엔 전원 공격 없음");

            var turn2 = king.Brain.Decide(null, 2, null);
            Assert.IsTrue(turn2.Any(a => a.SourcePart == 1 && a.Kind == EnemyActionKind.PowerUp), "2턴: 숨의 결정이 숨을 모은다");

            var turn3 = king.Brain.Decide(null, 3, null);
            Assert.AreEqual(1, turn3.Count);
            Assert.IsTrue(turn3[0].TargetsAll && turn3[0].Stat == StatType.Magic, "3턴: 흰 숨 (전원 마법)");
        }

        [Test]
        public void DreamBattle_ThreeTurns_NobodyFallsAndKingSurvives()
        {
            var jobs = new[] { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };
            var battle = new BattleSession(new BattleSetup
            {
                Arthurs = jobs.Select(job => new ArthurSetup { Name = job.ToString(), Job = job, MaxHp = 6000, PhysicalDefense = 100, MagicDefense = 100, Deck = StarterDecks.For(job, maxLevel: true) }).ToList(),
                Enemies = new[] { Encounters.WhiteKing() },
                Random = new SeededBattleRandom(7),
                ArthurHpFloor = 1,
            });
            for (int turn = 1; turn <= 3; turn++)
            {
                battle.StartTurn();
                for (int i = 0; i < battle.Arthurs.Count; i++)
                    battle.Submit(i, BattleAI.ChoosePlays(battle, i, null));
                battle.ResolveTurn();
            }
            Assert.IsTrue(battle.Arthurs.All(a => a.Hp >= 1), "꿈에선 아무도 쓰러지지 않는다");
            Assert.IsTrue(battle.Enemies[0].IsAlive, "3턴 안에 왕은 쓰러지지 않는다 (흰 숨에서 꿈이 끊긴다)");
        }
    }
}
