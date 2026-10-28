using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Cards;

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
        public string Name;
        public string Background;
        public IReadOnlyList<QuestDef> Quests;
    }

    /// <summary>퀘스트 하나. Waves는 순서대로 나오는 적 무리.</summary>
    public sealed class QuestDef
    {
        public string Id;
        public QuestKind Kind;
        public string RegionId;
        public string Name;
        public string Description;
        public string Background;
        public string Music;
        /// <summary>랭크 글자 (동·은·금). 도장에 쓴다.</summary>
        public string Rank;
        public Func<IReadOnlyList<IReadOnlyList<EnemySetup>>> Waves;
        public QuestReward Reward;
        /// <summary>먼저 깨야 하는 퀘스트 번호 (null이면 바로 열림).</summary>
        public string Requires;
        /// <summary>보스 퀘스트인지 (지역 셋째).</summary>
        public bool IsBoss;
    }

    /// <summary>
    /// 퀘스트 목록. 기획서 7장: 지역 3개 × 퀘스트 3개(셋째는 기사 보스), 재료 던전 2개 × 난이도 3, 레이드 × 난이도 3.
    /// 잡몹 HP 2,000~4,000 · 공격 300~500, 기사 보스 HP 10,000~15,000 · 공격 600~900 · 3턴마다 전체 공격.
    /// </summary>
    public static class QuestCatalog
    {
        public static readonly IReadOnlyList<Region> Regions;
        public static readonly IReadOnlyList<QuestDef> Dungeons;
        public static readonly IReadOnlyList<QuestDef> Raids;
        public static readonly IReadOnlyList<QuestDef> All;

        static QuestCatalog()
        {
            var regions = new List<Region>
            {
                MakeRegion("start", "시작의 대지", "Backgrounds/bg_field_start", Element.Fire, Element.Wind,
                    hpBase: 2000, powerBase: 300, boss: ("보어스", 25, Element.Fire, 10000, 600, "보어스의 도끼", "불꽃 선풍")),
                MakeRegion("coast", "꿈과 현실의 해안", "Backgrounds/bg_field_forest", Element.Ice, Element.Light,
                    hpBase: 3000, powerBase: 400, boss: ("나제즈다", 67, Element.Ice, 12500, 750, "서리 창", "얼음 파도")),
                MakeRegion("peak", "산 너머의 시련", "Backgrounds/bg_field_ruins", Element.Wind, Element.Dark,
                    hpBase: 4000, powerBase: 500, boss: ("라모락", 101, Element.Wind, 15000, 900, "쌍검 난무", "바람 가르기")),
            };
            // 지역은 앞 지역의 보스를 깨야 열린다.
            for (int i = 1; i < regions.Count; i++)
                ((QuestDef)regions[i].Quests[0]).Requires = regions[i - 1].Quests[2].Id;
            Regions = regions;

            // 재료 던전: 초급은 바로, 중급은 첫 지역 보스, 상급은 둘째 지역 보스를 깬 뒤.
            var dungeons = new List<QuestDef>();
            foreach (var (tier, label, requires, scale) in new[] { (1, "초급", (string)null, 1), (2, "중급", "start-3", 2), (3, "상급", "coast-3", 4) })
            {
                dungeons.Add(Dungeon("exp", tier, label, requires, scale, "경험치 던전", "치아리 요정", Element.Wind, materials: true));
                dungeons.Add(Dungeon("gold", tier, label, requires, scale, "골드 던전", "환금 요정", Element.Light, materials: false));
            }
            Dungeons = dungeons;

            Raids = new List<QuestDef>
            {
                Raid(RaidDifficulty.Medium, "중급", 2, 30),
                Raid(RaidDifficulty.Hard, "상급", 5, 80),
                Raid(RaidDifficulty.Extreme, "최상급", 10, 200),
            };

            All = Regions.SelectMany(r => r.Quests).Concat(Dungeons).Concat(Raids).ToList();
        }

        public static QuestDef Get(string id) => All.FirstOrDefault(q => q.Id == id);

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

        private static Region MakeRegion(string id, string name, string background, Element a, Element b, int hpBase, int powerBase,
            (string name, int cardId, Element element, int hp, int power, string single, string all) boss)
        {
            var quests = new List<QuestDef>();
            string Id(int n) => $"{id}-{n}";
            // 1: 작은 무리 2웨이브, 2: 3웨이브, 3: 잡몹 1웨이브 + 기사 보스
            quests.Add(new QuestDef
            {
                Id = Id(1), Kind = QuestKind.Normal, RegionId = id, Name = $"{name} · 구골 정찰", Rank = "동",
                Description = $"{ElementName(a)}·{ElementName(b)} 구골이 길목에 나타났다. 2웨이브. 체인 연습에 알맞다.",
                Background = background, Music = "bgm_battle",
                Waves = () => new[]
                {
                    (IReadOnlyList<EnemySetup>)new[] { Encounters.Golem(a, hpBase, powerBase), Encounters.Golem(b, hpBase, powerBase) },
                    new[] { Encounters.Golem(a, hpBase, powerBase), Encounters.Golem(b, hpBase, powerBase), Encounters.Golem(a, hpBase, powerBase) },
                },
                Reward = new QuestReward { Gold = 300 + hpBase / 10, Materials = 2, Renown = 20 },
            });
            quests.Add(new QuestDef
            {
                Id = Id(2), Kind = QuestKind.Normal, RegionId = id, Name = $"{name} · 구골 소탕", Rank = "동",
                Description = "구골 무리의 본진. 3웨이브, 마지막 웨이브는 단단하다.",
                Background = background, Music = "bgm_battle", Requires = Id(1),
                Waves = () => new[]
                {
                    (IReadOnlyList<EnemySetup>)new[] { Encounters.Golem(b, hpBase, powerBase), Encounters.Golem(b, hpBase, powerBase) },
                    new[] { Encounters.Golem(a, hpBase, powerBase), Encounters.Golem(b, hpBase, powerBase), Encounters.Golem(a, hpBase, powerBase) },
                    new[] { Encounters.Golem(a, hpBase + 1000, powerBase + 100), Encounters.Golem(b, hpBase + 1000, powerBase + 100) },
                },
                Reward = new QuestReward { Gold = 500 + hpBase / 10, Materials = 3, Tokens = 1, Renown = 40 },
            });
            quests.Add(new QuestDef
            {
                Id = Id(3), Kind = QuestKind.Normal, RegionId = id, Name = $"{name} · 기사 {boss.name}", Rank = "은", IsBoss = true,
                Description = $"구골을 거느린 기사 {boss.name}. 3턴마다 전체 공격 「{boss.all}」. 처음 쓰러뜨리면 전리품 카드를 얻는다.",
                Background = background, Music = "bgm_boss", Requires = Id(2),
                Waves = () => new[]
                {
                    (IReadOnlyList<EnemySetup>)new[] { Encounters.Golem(a, hpBase, powerBase), Encounters.Golem(b, hpBase, powerBase) },
                    new[] { Encounters.Knight(boss.name, boss.element, boss.hp, boss.power, boss.single, boss.all) },
                },
                Reward = new QuestReward { Gold = 1500, Materials = 5, Tokens = 3, Renown = 100, DropCardId = boss.cardId },
            });
            return new Region { Id = id, Name = name, Background = background, Quests = quests };
        }

        private static QuestDef Dungeon(string id, int tier, string label, string requires, int scale, string name, string enemyName, Element element, bool materials)
        {
            // 재료 던전: HP가 높고 공격이 약하다. 빨리 잡는 것이 목표. 난이도가 오르면 HP와 보상이 함께 오른다.
            int hp = 5000 * scale, power = 120 + 60 * tier;
            int count = tier >= 3 ? 3 : 2;
            return new QuestDef
            {
                Id = $"dungeon-{id}-{tier}", Kind = QuestKind.Dungeon, Name = $"{name} · {label}", Rank = tier >= 3 ? "은" : "동", Requires = requires,
                Description = (materials ? "치아리 요정을 잡으면 강화 재료를 떨군다." : "환금 요정은 골드를 떨군다.") + $" 요정은 공격이 약하지만 HP가 많다 ({hp:N0}). 빨리 잡을수록 좋다.",
                Background = "Backgrounds/bg_field_forest", Music = "bgm_battle",
                Waves = () => new[] { (IReadOnlyList<EnemySetup>)Enumerable.Range(0, count).Select(_ => Encounters.Fairy(enemyName, element, hp, power)).ToList() },
                Reward = materials ? new QuestReward { Materials = 4 * scale + 2, Renown = 10 * tier } : new QuestReward { Gold = 800 * scale + 400, Renown = 10 * tier },
            };
        }

        private static QuestDef Raid(RaidDifficulty difficulty, string label, int tokens, int renown)
        {
            return new QuestDef
            {
                Id = $"raid-{difficulty.ToString().ToLowerInvariant()}", Kind = QuestKind.Raid, Name = $"빙결룡 글라키에스 · {label}", Rank = "금",
                Description = difficulty == RaidDifficulty.Medium
                    ? "본체와 얼음 발톱. 3턴 안에 발톱을 부수면 편하다. 전체 공격 「빙결 브레스」는 3의 배수 턴."
                    : "발톱과 서리 날개. 짝수 턴에 날개가 발톱을 강화한다. 날개를 먼저 부수면 패턴이 끊긴다.",
                Background = "Backgrounds/bg_raid_ice_cave", Music = "bgm_boss",
                Requires = difficulty == RaidDifficulty.Medium ? "start-3" : difficulty == RaidDifficulty.Hard ? "raid-medium" : "raid-hard",
                Waves = () => new[] { (IReadOnlyList<EnemySetup>)new[] { Encounters.Glacies(difficulty) } },
                Reward = new QuestReward { Tokens = tokens, Materials = 4, Renown = renown, DropCardId = difficulty == RaidDifficulty.Medium ? 69 : 75 },
            };
        }

        private static string ElementName(Element element) => CardText.ElementName(element);
    }
}
