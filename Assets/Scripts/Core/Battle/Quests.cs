using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;

namespace ChainKnights.Core.Battle
{
    public enum QuestKind
    {
        /// <summary>지역 퀘스트. 세 번째가 기사 보스.</summary>
        Normal,
        /// <summary>재료 던전. 항상 열려 있고 난이도 3단계.</summary>
        Dungeon,
        /// <summary>레이드 보스.</summary>
        Raid,
        /// <summary>마을 NPC와의 대련 (가렌 고유). 1무리, 짧고 보상 작음. All에는 들어가지 않는다.</summary>
        Spar,
    }

    /// <summary>퀘스트 보상. 보스는 처음 깰 때 카드를 떨군다.</summary>
    public sealed class QuestReward
    {
        public int Gold;
        public int Materials;
        public int Tokens;
        public int Renown;
        /// <summary>처음 깼을 때만 주는 카드 번호 (0이면 없음). 이미 가졌으면 명성으로 바뀐다.</summary>
        public int DropCardId;
    }

    /// <summary>지역: 퀘스트 3개가 순서대로 열리고, 셋째가 기사 보스.</summary>
    public sealed class Region
    {
        public string Id;
        /// <summary>문자열 테이블 키 (region.*). 언어를 바꾸면 Name이 따라 바뀐다.</summary>
        public string NameKey;
        public string Name => L.T(NameKey);
        public string Background;
        public string BackgroundFallback;
        public IReadOnlyList<QuestDef> Quests;
    }

    /// <summary>퀘스트 하나. Waves는 순서대로 나오는 적 무리.</summary>
    public sealed class QuestDef
    {
        public string Id;
        public QuestKind Kind;
        public string RegionId;
        /// <summary>이름과 설명은 보여줄 때 문자열 테이블에서 만든다 (언어 전환).</summary>
        public Func<string> NameFn;
        public Func<string> DescriptionFn;
        public string Name => NameFn();
        public string Description => DescriptionFn();
        public string Background;
        /// <summary>Background 그림이 아직 없을 때 빌려 쓰는 그림. 에셋 목록 A-2의 "지금은" 칸.</summary>
        public string BackgroundFallback;
        public string Music;
        /// <summary>랭크 키 (rank.bronze / silver / gold). 도장에 쓴다.</summary>
        public string RankKey;
        public string Rank => L.T(RankKey);
        public Func<IReadOnlyList<IReadOnlyList<EnemySetup>>> Waves;
        public QuestReward Reward;
        /// <summary>먼저 깨야 하는 퀘스트 번호 (null이면 바로 열림).</summary>
        public string Requires;
        /// <summary>보스 퀘스트인지 (지역 셋째).</summary>
        public bool IsBoss;
        /// <summary>결과 평가의 「n턴 안에 끝내기」. 정찰·소탕 6, 기사 보스 9, 상급 던전 9, 레이드 12. S+는 그 절반.</summary>
        public int TurnGoal = ResultGrade.TurnGoal;
    }

    /// <summary>
    /// 퀘스트 목록. 기획서 7장: 지역 3개 × 퀘스트 3개(셋째는 기사 보스), 재료 던전 2개 × 난이도 3, 레이드 × 난이도 3.
    /// 수치는 DifficultyCurveTests(스타터 덱 AI 넷, 의뢰마다 40판)로 맞췄다:
    /// 첫 전투 「구골 정찰」은 안내용이라 3턴 전후·거의 무피해, 그 뒤 정찰·소탕 4~7턴·최저 HP 82~94%, 기사 보스 6~8턴·최저 HP 47~69%.
    /// 잡몹 HP 2,000~5,600 · 공격 300~1,100, 기사 보스 HP 3.2만~4.4만 · 공격 1,700~2,100 · 방어 80~100 · 3턴마다 전체 공격. 표는 Docs/기획서.md 7장.
    /// </summary>
    public static class QuestCatalog
    {
        public static readonly IReadOnlyList<Region> Regions;
        public static readonly IReadOnlyList<QuestDef> Dungeons;
        public static readonly IReadOnlyList<QuestDef> Raids;
        public static readonly IReadOnlyList<QuestDef> All;
        /// <summary>대련 의뢰 (마을 NPC). 게시판·진행 수에는 세지 않는다.</summary>
        public static readonly IReadOnlyList<QuestDef> Spars;

        static QuestCatalog()
        {
            var regions = new List<Region>
            {
                // scout: 정찰(1번째) 잡몹, sweep: 소탕(2번째)과 보스전 1웨이브 잡몹. 시작의 대지 정찰은 첫 전투 안내용이라 그대로 둔다.
                MakeRegion("start", "Backgrounds/bg_field_start", null, Element.Fire, Element.Wind,
                    scout: (2000, 300), sweep: (3000, 700), boss: ("bors", 25, Element.Fire, 32000, 1700, 80)),
                MakeRegion("coast", "Backgrounds/bg_field_coast", "Backgrounds/bg_field_forest", Element.Ice, Element.Light,
                    scout: (4200, 750), sweep: (4200, 950), boss: ("nadezhda", 67, Element.Ice, 40000, 1900, 100)),
                MakeRegion("peak", "Backgrounds/bg_field_ruins", null, Element.Wind, Element.Dark,
                    scout: (5600, 900), sweep: (5200, 1100), boss: ("lamorak", 101, Element.Wind, 44000, 2100, 100)),
            };
            // 지역은 앞 지역의 보스를 깨야 열린다.
            for (int i = 1; i < regions.Count; i++)
                ((QuestDef)regions[i].Quests[0]).Requires = regions[i - 1].Quests[2].Id;
            Regions = regions;

            // 재료 던전: 초급은 바로, 중급은 첫 지역 보스, 상급은 둘째 지역 보스를 깬 뒤.
            var dungeons = new List<QuestDef>();
            foreach (var (tier, requires, scale) in new[] { (1, (string)null, 1), (2, "start-3", 2), (3, "coast-3", 4) })
            {
                dungeons.Add(Dungeon("exp", tier, requires, scale, Element.Wind, materials: true));
                dungeons.Add(Dungeon("gold", tier, requires, scale, Element.Light, materials: false));
            }
            Dungeons = dungeons;

            Raids = new List<QuestDef>
            {
                Raid(RaidDifficulty.Medium, "quest.tier2", 2, 30),
                Raid(RaidDifficulty.Hard, "quest.tier3", 5, 80),
                Raid(RaidDifficulty.Extreme, "quest.tierExtreme", 10, 200),
            };

            All = Regions.SelectMany(r => r.Quests).Concat(Dungeons).Concat(Raids).ToList();
            Spars = new List<QuestDef>
            {
                Spar("born", Element.Fire, 3500, 220),
                Spar("ines", Element.Wind, 3000, 260),
                Spar("hunter", Element.Ice, 3200, 240),
            };
        }

        public static QuestDef Get(string id) => All.FirstOrDefault(q => q.Id == id) ?? Spars.FirstOrDefault(q => q.Id == id);

        private static QuestDef Spar(string npcKey, Element element, int hp, int power)
        {
            return new QuestDef
            {
                Id = "spar-" + npcKey, Kind = QuestKind.Spar, NameFn = () => L.F("quest.spar", L.T("town.npc." + npcKey)), RankKey = "rank.bronze",
                DescriptionFn = () => L.T("quest.sparDesc"),
                Background = "Backgrounds/bg_spar_gate", BackgroundFallback = "Backgrounds/bg_field_start", Music = "bgm_battle",
                Waves = () => new[] { (IReadOnlyList<EnemySetup>)new[] { Encounters.Sparring(L.T("town.npc." + npcKey), element, hp, power, "Characters/npc_" + npcKey + "_full") } },
                Reward = new QuestReward { Gold = 200, Materials = 1, Renown = 5 },
            };
        }

        public static Region RegionOf(QuestDef quest) => Regions.FirstOrDefault(r => r.Id == quest.RegionId);

        /// <summary>깬 퀘스트 목록으로 이 퀘스트가 열렸는지.</summary>
        public static bool IsUnlocked(QuestDef quest, ICollection<string> cleared)
        {
            return quest.Requires == null || cleared.Contains(quest.Requires);
        }

        /// <summary>다음에 할 만한 퀘스트: 열렸지만 아직 안 깬 지역 퀘스트 중 첫 번째. 다 깼으면 null.</summary>
        public static QuestDef NextNormal(ICollection<string> cleared)
        {
            return Regions.SelectMany(r => r.Quests).FirstOrDefault(q => IsUnlocked(q, cleared) && !cleared.Contains(q.Id));
        }

        private static Region MakeRegion(string id, string background, string fallback, Element a, Element b,
            (int hp, int power) scout, (int hp, int power) sweep, (string key, int cardId, Element element, int hp, int power, int defense) boss)
        {
            var quests = new List<QuestDef>();
            int hpBase = scout.hp, powerBase = scout.power;
            string Id(int n) => $"{id}-{n}";
            string Name() => L.T("region." + id);
            string BossName() => L.T("boss." + boss.key);
            string bossSingle = "boss." + boss.key + "Single", bossAll = "boss." + boss.key + "All";
            // 1: 작은 무리 2웨이브, 2: 3웨이브, 3: 잡몹 1웨이브 + 기사 보스
            quests.Add(new QuestDef
            {
                Id = Id(1), Kind = QuestKind.Normal, RegionId = id, NameFn = () => L.F("quest.scout", Name()), RankKey = "rank.bronze",
                DescriptionFn = () => L.F("quest.scoutDesc", ElementName(a), ElementName(b)),
                Background = background, BackgroundFallback = fallback, Music = "bgm_battle",
                Waves = () => new[]
                {
                    (IReadOnlyList<EnemySetup>)new[] { Encounters.Golem(a, hpBase, powerBase), Encounters.Golem(b, hpBase, powerBase) },
                    // 첫 지역(첫 전투)은 2웨이브에 요정 하나: 세 번째 속성과 마법 공격이 한 번 보인다
                    id == "start"
                        ? new[] { Encounters.Golem(a, hpBase, powerBase), Encounters.Fairy(L.T("enemy.chiari"), Element.Light, hpBase * 3 / 4, powerBase / 2), Encounters.Golem(b, hpBase, powerBase) }
                        : new[] { Encounters.Golem(a, hpBase, powerBase), Encounters.Golem(b, hpBase, powerBase), Encounters.Golem(a, hpBase, powerBase) },
                },
                Reward = new QuestReward { Gold = 300 + hpBase / 10, Materials = 2, Renown = 20 },
            });
            quests.Add(new QuestDef
            {
                Id = Id(2), Kind = QuestKind.Normal, RegionId = id, NameFn = () => L.F("quest.sweep", Name()), RankKey = "rank.bronze",
                DescriptionFn = () => L.T("quest.sweepDesc"),
                Background = background, BackgroundFallback = fallback, Music = "bgm_battle", Requires = Id(1),
                Waves = () => new[]
                {
                    (IReadOnlyList<EnemySetup>)new[] { Encounters.Golem(b, sweep.hp, sweep.power), Encounters.Golem(b, sweep.hp, sweep.power) },
                    new[] { Encounters.Golem(a, sweep.hp, sweep.power), Encounters.Golem(b, sweep.hp, sweep.power), Encounters.Golem(a, sweep.hp, sweep.power) },
                    // 마지막 무리는 단단하다 (HP 1.5배, 공격 +30%)
                    new[] { Encounters.Golem(a, sweep.hp * 3 / 2, sweep.power * 13 / 10), Encounters.Golem(b, sweep.hp * 3 / 2, sweep.power * 13 / 10) },
                },
                Reward = new QuestReward { Gold = 500 + hpBase / 10, Materials = 3, Tokens = 1, Renown = 40 },
            });
            quests.Add(new QuestDef
            {
                Id = Id(3), Kind = QuestKind.Normal, RegionId = id, NameFn = () => L.F("quest.boss", Name(), BossName()), RankKey = "rank.silver", IsBoss = true,
                DescriptionFn = () => L.F("quest.bossDesc", BossName(), L.T(bossAll)),
                Background = background, BackgroundFallback = fallback, Music = "bgm_boss", Requires = Id(2), TurnGoal = 9,
                Waves = () => new[]
                {
                    (IReadOnlyList<EnemySetup>)new[] { Encounters.Golem(a, sweep.hp, sweep.power), Encounters.Golem(b, sweep.hp, sweep.power) },
                    new[] { Encounters.Knight(BossName(), boss.element, boss.hp, boss.power, L.T(bossSingle), L.T(bossAll), boss.defense, "Enemies/enemy_knight_" + boss.key) },
                },
                Reward = new QuestReward { Gold = 1500, Materials = 5, Tokens = 3, Renown = 100, DropCardId = boss.cardId },
            });
            return new Region { Id = id, NameKey = "region." + id, Background = background, BackgroundFallback = fallback, Quests = quests };
        }

        private static QuestDef Dungeon(string id, int tier, string requires, int scale, Element element, bool materials)
        {
            string nameKey = materials ? "quest.expDungeon" : "quest.goldDungeon";
            string enemyKey = materials ? "enemy.chiari" : "enemy.goldFairy";
            string tierKey = "quest.tier" + tier;
            // 재료 던전: HP가 높고 공격이 약하다. 빨리 잡는 것이 목표. 난이도가 오르면 HP와 보상이 함께 오른다.
            int hp = 5000 * scale, power = 150 + 100 * tier;
            int count = tier >= 3 ? 3 : 2;
            return new QuestDef
            {
                Id = $"dungeon-{id}-{tier}", Kind = QuestKind.Dungeon, NameFn = () => L.F("quest.dungeonName", L.T(nameKey), L.T(tierKey)), RankKey = tier >= 3 ? "rank.silver" : "rank.bronze", Requires = requires,
                TurnGoal = tier >= 3 ? 9 : ResultGrade.TurnGoal,
                DescriptionFn = () => L.T(materials ? "quest.expDesc" : "quest.goldDesc") + L.F("quest.dungeonTail", hp),
                Background = materials ? "Backgrounds/bg_dungeon_fairy_wood" : "Backgrounds/bg_dungeon_gold_hollow", BackgroundFallback = "Backgrounds/bg_field_forest", Music = "bgm_battle",
                Waves = () => new[] { (IReadOnlyList<EnemySetup>)Enumerable.Range(0, count).Select(_ => Encounters.Fairy(L.T(enemyKey), element, hp, power, materials ? "Enemies/enemy_chiari_fairy" : "Enemies/enemy_gold_fairy")).ToList() },
                Reward = materials ? new QuestReward { Materials = 4 * scale + 2, Renown = 10 * tier } : new QuestReward { Gold = 800 * scale + 400, Renown = 10 * tier },
            };
        }

        private static QuestDef Raid(RaidDifficulty difficulty, string tierKey, int tokens, int renown)
        {
            return new QuestDef
            {
                Id = $"raid-{difficulty.ToString().ToLowerInvariant()}", Kind = QuestKind.Raid, NameFn = () => L.F("quest.raid", L.T(tierKey)), RankKey = "rank.gold",
                DescriptionFn = () => L.T(difficulty == RaidDifficulty.Medium ? "quest.raidMediumDesc" : "quest.raidHardDesc"),
                Background = "Backgrounds/bg_raid_ice_cave", Music = "bgm_boss", TurnGoal = 12,
                Requires = difficulty == RaidDifficulty.Medium ? "start-3" : difficulty == RaidDifficulty.Hard ? "raid-medium" : "raid-hard",
                Waves = () => new[] { (IReadOnlyList<EnemySetup>)new[] { Encounters.Glacies(difficulty) } },
                Reward = new QuestReward { Tokens = tokens, Materials = 4, Renown = renown, DropCardId = difficulty == RaidDifficulty.Medium ? 69 : 75 },
            };
        }

        private static string ElementName(Element element) => CardText.ElementName(element);
    }
}
