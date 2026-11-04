using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;

namespace ChainKnights.Core.Town
{
    /// <summary>마을 맵 하나. 좌표는 그림 픽셀(원점 왼쪽 아래). 화면은 Scale배로 그린다.</summary>
    public sealed class TownMap
    {
        public string Id;
        public string NameKey;
        public string Background;
        public float Width, Height, Scale;
        public float SpawnX, SpawnY;
        public string Music = "bgm_lobby";
        /// <summary>걸을 수 있는 다각형 (x, y 쌍).</summary>
        public float[] Floor;
        public List<TownExit> Exits = new List<TownExit>();
        /// <summary>도트 조각으로 짜는 장면 (TownScenes). 있으면 Background 대신 쓴다.</summary>
        public TownScene Scene;
    }

    public sealed class TownExit
    {
        public float X, Y, W, H;
        public string ToMap;
        public float ArriveX, ArriveY;
        public int ArriveFacing;
        public bool Contains(float x, float y) => x >= X && x <= X + W && y >= Y && y <= Y + H;
    }

    public enum TownActionKind { Talk, Quest, Observe, Trade, Hero }

    /// <summary>NPC 앞에서 고를 수 있는 일 하나 (옥토패스의 패스 액션 자리).</summary>
    public sealed class TownAction
    {
        public TownActionKind Kind;
        public string Key;
        /// <summary>Hero 종류면 이 직업의 대표만 쓸 수 있다.</summary>
        public Job? Hero;
        public string LabelKey;
    }

    public sealed class TownNpc
    {
        public string Key;
        public string NameKey;
        public string RoleKey;
        public string Map;
        public float X, Y;
        public int Facing;
        /// <summary>도트 시트 키 (Lobby/npc_{SpriteKey}) · 전신 일러스트 키 (Characters/npc_{ArtKey}_full).</summary>
        public string SpriteKey, ArtKey;
        public List<TownAction> Actions = new List<TownAction>();
        public string Name => Text.L.T(NameKey);
        public string Role => Text.L.T(RoleKey);
    }

    /// <summary>NPC가 대화로 주는 의뢰: 기존 QuestDef 하나 + 보고 보상.</summary>
    public sealed class TownQuest
    {
        public string Id;
        public string Npc;
        public string QuestId;
        /// <summary>앞서 끝나야 하는 TownQuest (없으면 null).</summary>
        public string After;
        public int RewardGold, RewardMaterials, RewardTokens;
        public string OfferNode => Id + ".offer";
        public string WaitNode => Id + ".wait";
        public string ReportNode => Id + ".report";
    }

    public enum TownThingKind { Chest, Egg }

    /// <summary>맵에 놓인 상자나 이스터에그.</summary>
    public sealed class TownThing
    {
        public TownThingKind Kind;
        public string Key;
        public string Map;
        public float X, Y;
        public int Gold, Materials, Tokens, CardId;
        /// <summary>대화 노드 (이스터에그). 없으면 보상 토스트만.</summary>
        public string Node;
        /// <summary>true면 가까이 가기 전엔 반짝이지 않는다 (탐문으로 드러난다).</summary>
        public bool Hidden;
    }

    /// <summary>저장에 남는 마을 진행. PlayerProfile.TownFlags 문자열 목록 위에서 동작한다.</summary>
    public static class TownProgress
    {
        public static bool Has(PlayerProfile p, string flag) => p.TownFlags.Contains(flag);

        public static void Set(PlayerProfile p, string flag)
        {
            if (!p.TownFlags.Contains(flag))
                p.TownFlags.Add(flag);
        }

        public static bool Accepted(PlayerProfile p, TownQuest q) => Has(p, "q:" + q.Id + ":accepted");
        public static bool Reported(PlayerProfile p, TownQuest q) => Has(p, "q:" + q.Id + ":done");
        public static bool Cleared(PlayerProfile p, TownQuest q) => p.HasCleared(q.QuestId);
        public static bool ChestOpened(PlayerProfile p, TownThing t) => Has(p, "chest:" + t.Key);
        public static int EggCount(PlayerProfile p, TownThing t) => p.TownFlags.Count(f => f == "egg:" + t.Key);
        public static bool Hinted(PlayerProfile p, string map) => Has(p, "hint:" + map);

        /// <summary>이 NPC가 지금 줄 수 있는 의뢰 단계. 없으면 null.</summary>
        public static TownQuest CurrentQuest(PlayerProfile p, string npc)
        {
            foreach (var q in TownData.Quests.Where(q => q.Npc == npc))
            {
                if (Reported(p, q))
                    continue;
                if (q.After != null)
                {
                    var before = TownData.Quests.First(x => x.Id == q.After);
                    if (!Reported(p, before))
                        return null;
                }
                return q;
            }
            return null;
        }

        /// <summary>머리 위 표식: "!" 의뢰 줄/받을 것 있음, "?" 대표 고유 행동 가능, "…" 잡담뿐.</summary>
        public static string Marker(PlayerProfile p, TownNpc npc, Job hero)
        {
            var q = CurrentQuest(p, npc.Key);
            if (q != null && (!Accepted(p, q) || Cleared(p, q)))
                return "!";
            if (npc.Actions.Any(a => a.Kind == TownActionKind.Hero && a.Hero == hero))
                return "?";
            return "…";
        }
    }

    /// <summary>마을 데이터: 맵, NPC, 의뢰 줄기, 상자와 이스터에그. 대사는 TownScript.</summary>
    public static class TownData
    {
        // 좌표는 px (도트×3). 두 맵 모두 1280×720도트 = 3840×2160px, 바닥은 가장자리 12도트를 뺀 사각형이고 건물·소품은 TownScene이 막는다.
        public static readonly IReadOnlyList<TownMap> Maps = new[]
        {
            new TownMap
            {
                Id = "plaza", NameKey = "lobby.title", Background = "Backgrounds/map_village", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 690, Scene = TownScenes.Plaza,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                // 성문 아치 (오른쪽) → 들판 성문 앞
                Exits = { new TownExit { X = 3390, Y = 750, W = 180, H = 150, ToMap = "field", ArriveX = 630, ArriveY = 1320, ArriveFacing = 2 } },
            },
            new TownMap
            {
                Id = "field", NameKey = "town.map.field", Background = "Backgrounds/map_field_start", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 630, SpawnY = 1320, Music = "bgm_lobby", Scene = TownScenes.Field,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                // 성문 아치 (왼쪽) → 광장 성문 앞
                Exits = { new TownExit { X = 0, Y = 1260, W = 330, H = 180, ToMap = "plaza", ArriveX = 3480, ArriveY = 690, ArriveFacing = 0 } },
            },
        };

        private static TownAction Talk() => new TownAction { Kind = TownActionKind.Talk, Key = "talk", LabelKey = "town.act.talk" };
        private static TownAction Observe() => new TownAction { Kind = TownActionKind.Observe, Key = "observe", LabelKey = "town.act.observe" };
        private static TownAction Hero(Job job, string key) => new TownAction { Kind = TownActionKind.Hero, Key = key, Hero = job, LabelKey = "town.act." + key };

        public static readonly IReadOnlyList<TownNpc> Npcs = new[]
        {
            new TownNpc { Key = "clerk", NameKey = "town.npc.clerk", RoleKey = "lobby.clerkSub", Map = "plaza", X = 2040, Y = 1170, Facing = 0, SpriteKey = "clerk", ArtKey = "clerk",
                Actions = { Talk(), Observe() } },
            new TownNpc { Key = "harley", NameKey = "town.npc.harley", RoleKey = "town.role.harley", Map = "plaza", X = 1080, Y = 870, Facing = 2, SpriteKey = "harley", ArtKey = "harley",
                Actions = { Talk(), new TownAction { Kind = TownActionKind.Trade, Key = "trade", LabelKey = "town.act.trade" }, Observe(), Hero(Job.Guardian, "haggle") } },
            new TownNpc { Key = "olga", NameKey = "town.npc.olga", RoleKey = "town.role.olga", Map = "plaza", X = 2700, Y = 990, Facing = 1, SpriteKey = "olga", ArtKey = "olga",
                Actions = { Talk(), Observe(), Hero(Job.Priest, "comfort"), Hero(Job.Mage, "inquire") } },
            new TownNpc { Key = "pip", NameKey = "town.npc.pip", RoleKey = "town.role.pip", Map = "plaza", X = 2280, Y = 600, Facing = 2, SpriteKey = "pip", ArtKey = "pip",
                Actions = { Talk(), Observe(), Hero(Job.Priest, "comfort") } },
            new TownNpc { Key = "born", NameKey = "town.npc.born", RoleKey = "town.role.born", Map = "field", X = 780, Y = 1200, Facing = 0, SpriteKey = "born", ArtKey = "born",
                Actions = { Talk(), Observe(), Hero(Job.Warrior, "spar") } },
            new TownNpc { Key = "ines", NameKey = "town.npc.ines", RoleKey = "town.role.ines", Map = "field", X = 3000, Y = 900, Facing = 1, SpriteKey = "ines", ArtKey = "ines",
                Actions = { Talk(), Observe(), Hero(Job.Warrior, "spar"), Hero(Job.Mage, "inquire") } },
        };

        public static TownNpc Npc(string key) => Npcs.FirstOrDefault(n => n.Key == key);
        public static TownMap Map(string id) => Maps.FirstOrDefault(m => m.Id == id);

        /// <summary>v1 의뢰 줄기: 보른(순찰 → 소탕) → 이네스(재료 던전) → 마르그리트(기사 보어스).</summary>
        public static readonly IReadOnlyList<TownQuest> Quests = new[]
        {
            new TownQuest { Id = "born-1", Npc = "born", QuestId = "start-1", RewardGold = 200, RewardMaterials = 1 },
            new TownQuest { Id = "born-2", Npc = "born", QuestId = "start-2", After = "born-1", RewardGold = 300, RewardTokens = 1 },
            new TownQuest { Id = "ines-1", Npc = "ines", QuestId = "dungeon-exp-1", After = "born-2", RewardMaterials = 3 },
            new TownQuest { Id = "clerk-boss", Npc = "clerk", QuestId = "start-3", After = "ines-1", RewardTokens = 2, RewardGold = 500 },
        };

        public static TownQuest Quest(string id) => Quests.FirstOrDefault(q => q.Id == id);

        public static readonly IReadOnlyList<TownThing> Things = new[]
        {
            new TownThing { Kind = TownThingKind.Chest, Key = "plaza-1", Map = "plaza", X = 3690, Y = 1680, Gold = 300 },
            new TownThing { Kind = TownThingKind.Chest, Key = "plaza-2", Map = "plaza", X = 990, Y = 450, Materials = 3, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "field-1", Map = "field", X = 510, Y = 1680, Gold = 500 },
            new TownThing { Kind = TownThingKind.Chest, Key = "field-2", Map = "field", X = 3690, Y = 300, Tokens = 1, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "field-3", Map = "field", X = 1950, Y = 360, Gold = 200, Materials = 2 },
            new TownThing { Kind = TownThingKind.Chest, Key = "field-4", Map = "field", X = 1260, Y = 1770, CardId = 222, Hidden = true },
            new TownThing { Kind = TownThingKind.Egg, Key = "cat", Map = "plaza", X = 3480, Y = 1410, Node = "egg.cat" },
            new TownThing { Kind = TownThingKind.Egg, Key = "compass", Map = "plaza", X = 1920, Y = 870, Node = "egg.compass" },
            new TownThing { Kind = TownThingKind.Egg, Key = "statue", Map = "field", X = 2580, Y = 1500, Node = "egg.statue" },
        };
    }
}
