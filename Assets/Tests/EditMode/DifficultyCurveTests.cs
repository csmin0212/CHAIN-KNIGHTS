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
    /// 난이도 곡선 표: 파티 세 가지(새 프로필 · 뽑기로 ★4까지 모은 파티 · ★5까지 다 가진 파티)로 모든 의뢰를 AI 넷이 돌려
    /// 승률 · 평균 턴 · 남은 HP · 쓰러진 사람이 나온 판 비율을 찍는다.
    /// 평소 테스트에는 안 돌고(Explicit), `dotnet test Tools/CoreTests --filter Name~DifficultyCurve` 로 본다.
    /// 결과는 %TEMP%\ck_difficulty.txt 에도 남는다.
    /// </summary>
    public class DifficultyCurveTests
    {
        private static readonly Job[] Jobs = { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };

        /// <summary>새 프로필: 스타터 카드(★1~2) 최대 레벨. 첫 지역을 도는 손님.</summary>
        private static PlayerProfile Fresh() => PlayerProfile.CreateNew();

        /// <summary>maxRarity성까지 모든 카드를 최대 레벨로 가진 프로필. 덱은 자동 편성(직업 각성 우선).</summary>
        private static PlayerProfile Collected(int maxRarity)
        {
            var profile = PlayerProfile.CreateNew();
            foreach (var card in CardCatalog.All.Where(c => c.Rarity <= maxRarity))
            {
                if (!profile.Owns(card.Id))
                    profile.AddCard(card.Id);
                profile.Find(card.Id).Level = card.MaxLevel;
            }
            foreach (var job in Jobs)
                profile.DeckFor(job).CardIds = DeckRules.AutoBuild(profile, job);
            return profile;
        }

        private static BattleSession Build(PlayerProfile profile, QuestDef quest, int seed)
        {
            var arthurs = Jobs.Select(job => new ArthurSetup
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

        private sealed class Row
        {
            public double Win, Turns, HpLeft, MinHp, Wipe, Down;
            public string Text(string label) => $"{label,-18} | {Win * 100,4:0}% | {Turns,5:0.0} | {HpLeft * 100,4:0}% | {MinHp * 100,4:0}% | {Down * 100,4:0}% | {Wipe * 100,4:0}%";
        }

        private static Row Run(PlayerProfile profile, QuestDef quest, int seeds, int maxTurns)
        {
            int wins = 0, turnSum = 0, wipes = 0, downs = 0; double hp = 0, minHp = 0;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var battle = Build(profile, quest, seed);
                int turns = 0;
                double low = 1.0;
                while (battle.Outcome == BattleOutcome.Ongoing && turns < maxTurns)
                {
                    battle.StartTurn();
                    for (int i = 0; i < battle.Arthurs.Count; i++)
                        if (battle.Arthurs[i].IsAlive)
                            battle.Submit(i, BattleAI.ChoosePlays(battle, i));
                    battle.ResolveTurn();
                    turns++;
                    // 가장 낮았던 순간 (회복 전): 긴장이 실제로 있었는지는 이 숫자가 말해 준다
                    low = Math.Min(low, battle.Arthurs.Sum(a => Math.Max(0, a.Hp)) / (double)battle.Arthurs.Sum(a => a.MaxHp));
                }
                minHp += low;
                if (battle.Outcome == BattleOutcome.Victory) { wins++; turnSum += turns; }
                else if (battle.Outcome == BattleOutcome.Defeat) wipes++;
                if (battle.Arthurs.Any(a => !a.IsAlive)) downs++;
                hp += battle.Arthurs.Sum(a => Math.Max(0, a.Hp)) / (double)battle.Arthurs.Sum(a => a.MaxHp);
            }
            return new Row
            {
                Win = wins / (double)seeds, Turns = wins > 0 ? turnSum / (double)wins : 0,
                HpLeft = hp / seeds, MinHp = minHp / seeds, Wipe = wipes / (double)seeds, Down = downs / (double)seeds,
            };
        }

        private static string PartyLine(string name, PlayerProfile profile)
        {
            return $"[{name}] " + string.Join("  ", Jobs.Select(j => $"{j} HP {ArthurStats.MaxHp(j, profile.BattleDeck(j))} DEF {ArthurStats.Defense(j, profile.BattleDeck(j))}"));
        }

        [Test, Explicit]
        public void Table()
        {
            var fresh = Fresh();
            var gacha = Collected(4);
            var full = Collected(5);
            foreach (var p in new[] { fresh, gacha, full })
                Assert.IsNull(DeckRules.ValidateAll(p));

            var lines = new List<string>
            {
                PartyLine("fresh  ★1~2 starter", fresh),
                PartyLine("gacha  ★4 collected", gacha),
                PartyLine("full   ★5 collected", full),
                "",
                "quest | win% | avg turns (wins) | party HP left | lowest HP | someone down% | wipe%",
                "── fresh (new profile) ──",
            };
            foreach (var quest in QuestCatalog.All)
                lines.Add(Run(fresh, quest, 40, 30).Text(quest.Id));
            foreach (var quest in QuestCatalog.Spars.Take(1))
                lines.Add(Run(fresh, quest, 20, 30).Text(quest.Id));

            lines.Add("── gacha (all cards up to ★4, max level) ──");
            foreach (var quest in QuestCatalog.Regions[2].Quests.Concat(QuestCatalog.Raids))
                lines.Add(Run(gacha, quest, 40, 30).Text(quest.Id));

            lines.Add("── full (every card, max level) ──");
            foreach (var quest in QuestCatalog.Raids)
                lines.Add(Run(full, quest, 40, 30).Text(quest.Id));

            Console.WriteLine(string.Join("\n", lines));
            TestContext.Out.WriteLine(string.Join("\n", lines));
            System.IO.File.WriteAllLines(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ck_difficulty.txt"), lines);
        }
    }
}
