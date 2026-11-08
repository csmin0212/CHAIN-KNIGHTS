using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using NUnit.Framework;

namespace ChainKnights.Tests
{
    /// <summary>
    /// 난이도 곡선 표: 새 프로필(스타터 덱)로 모든 의뢰를 AI 넷이 돌려 승률 · 평균 턴 · 남은 HP를 찍는다.
    /// 평소 테스트에는 안 돌고(Explicit), `dotnet test Tools/CoreTests --filter Name~DifficultyCurve` 로 본다.
    /// </summary>
    public class DifficultyCurveTests
    {
        private static BattleSession Build(PlayerProfile profile, QuestDef quest, int seed)
        {
            var jobs = new[] { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };
            var arthurs = jobs.Select(job => new ArthurSetup
            {
                Name = job.ToString(), Job = job,
                MaxHp = ArthurStats.MaxHp(job, profile.BattleDeck(job)),
                PhysicalDefense = ArthurStats.Defense(job, profile.BattleDeck(job)),
                MagicDefense = ArthurStats.Defense(job, profile.BattleDeck(job)),
                Deck = profile.BattleDeck(job),
            }).ToList();
            var waves = quest.Waves();
            return new BattleSession(new BattleSetup
            {
                Arthurs = arthurs, Enemies = waves[0], NextWaves = waves.Skip(1).ToList(),
                Random = new SeededBattleRandom(seed),
            });
        }

        private static (double win, double turns, double hpLeft, double wipe) Run(PlayerProfile profile, QuestDef quest, int seeds, int maxTurns)
        {
            int wins = 0, turnSum = 0, wipes = 0; double hp = 0;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var battle = Build(profile, quest, seed);
                int turns = 0;
                while (battle.Outcome == BattleOutcome.Ongoing && turns < maxTurns)
                {
                    battle.StartTurn();
                    for (int i = 0; i < battle.Arthurs.Count; i++)
                        if (battle.Arthurs[i].IsAlive)
                            battle.Submit(i, BattleAI.ChoosePlays(battle, i));
                    battle.ResolveTurn();
                    turns++;
                }
                if (battle.Outcome == BattleOutcome.Victory) { wins++; turnSum += turns; }
                else if (battle.Outcome == BattleOutcome.Defeat) wipes++;
                hp += battle.Arthurs.Sum(a => Math.Max(0, a.Hp)) / (double)battle.Arthurs.Sum(a => a.MaxHp);
            }
            return (wins / (double)seeds, wins > 0 ? turnSum / (double)wins : 0, hp / seeds, wipes / (double)seeds);
        }

        [Test, Explicit]
        public void Table()
        {
            var profile = PlayerProfile.CreateNew();
            Assert.IsNull(DeckRules.ValidateAll(profile));
            var lines = new List<string> { "quest | win% | avg turns (wins) | party HP left | wipe% | note" };
            foreach (var quest in QuestCatalog.All)
            {
                var r = Run(profile, quest, 40, 30);
                lines.Add($"{quest.Id,-18} | {r.win * 100,4:0}% | {r.turns,5:0.0} | {r.hpLeft * 100,4:0}% | {r.wipe * 100,4:0}% | {quest.Kind} waves={quest.Waves().Count}");
            }
            foreach (var quest in QuestCatalog.Spars.Take(1))
            {
                var r = Run(profile, quest, 20, 30);
                lines.Add($"{quest.Id,-18} | {r.win * 100,4:0}% | {r.turns,5:0.0} | {r.hpLeft * 100,4:0}% | {r.wipe * 100,4:0}% | spar");
            }
            Console.WriteLine(string.Join("\n", lines));
            TestContext.Out.WriteLine(string.Join("\n", lines));
            System.IO.File.WriteAllLines(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ck_difficulty.txt"), lines);
        }
    }
}
