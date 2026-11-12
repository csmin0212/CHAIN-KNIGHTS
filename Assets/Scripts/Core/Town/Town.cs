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

    public enum TownActionKind { Talk, Quest, Observe, Trade, Hero, Rest }

    /// <summary>마을의 시간대. 이긴 전투 수와 여관에서 쉰 횟수를 더해 낮 → 저녁 → 밤으로 돈다.</summary>
    public enum TimeOfDay { Day, Evening, Night }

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

        /// <summary>마을 이야기(이스터에그) 몇 개를 봤는지.</summary>
        public static int EggsFound(PlayerProfile p) => TownData.Things.Count(t => t.Kind == TownThingKind.Egg && EggCount(p, t) > 0);
        public static int EggsAll => TownData.Things.Count(t => t.Kind == TownThingKind.Egg);
        /// <summary>이만큼 보면 촌장이 마을 이야기를 들려준다 (표식 eggs:story).</summary>
        public const int EggStoryNeed = 8;
        public static bool StoryUnlocked(PlayerProfile p) => EggsFound(p) >= EggStoryNeed;

        /// <summary>시간대: 이긴 전투 한 번, 여관에서 한 번 쉴 때마다 한 칸 돈다. 새 모험가는 낮.</summary>
        public static TimeOfDay TimeOfDay(PlayerProfile p) => (TimeOfDay)(((p.BattlesWon + p.RestCount) % 3 + 3) % 3);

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

        /// <summary>머리 위 표식: "!" 의뢰 줄/받을 것 있음, "?" 대표 고유 행동 가능, "~" 아직 안 들은 반응이 있음, "…" 잡담뿐.</summary>
        public static string Marker(PlayerProfile p, TownNpc npc, Job hero)
        {
            var q = CurrentQuest(p, npc.Key);
            if (q != null && (!Accepted(p, q) || Cleared(p, q)))
                return "!";
            // 아직 안 들은 반응(「{npc}.if.{표식}」)이 있으면 말을 걸어 볼 만하다 (의뢰 「!」와는 다른 표식)
            if (TownScript.PendingReaction(npc, p) != null)
                return "~";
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
                Exits =
                {
                    // 아래 성문 아치 → 들판 성문 앞
                    new TownExit { X = 1824, Y = 0, W = 192, H = 108, ToMap = "field", ArriveX = 1920, ArriveY = 1770, ArriveFacing = 0 },
                    // 건물 문 → 실내 입구 (문 앞 띠에 닿으면)
                    new TownExit { X = 1836, Y = 1365, W = 168, H = 45, ToMap = "hall", ArriveX = 1152, ArriveY = 120, ArriveFacing = 3 },
                    new TownExit { X = 2916, Y = 1365, W = 168, H = 45, ToMap = "inn", ArriveX = 1152, ArriveY = 120, ArriveFacing = 3 },
                    new TownExit { X = 816, Y = 1365, W = 168, H = 45, ToMap = "supply", ArriveX = 1152, ArriveY = 120, ArriveFacing = 3 },
                    new TownExit { X = 3426, Y = 285, W = 168, H = 45, ToMap = "smithy", ArriveX = 1152, ArriveY = 120, ArriveFacing = 3 },
                    new TownExit { X = 186, Y = 825, W = 168, H = 45, ToMap = "house", ArriveX = 1152, ArriveY = 120, ArriveFacing = 3 },
                    // 오른쪽 가장자리 (분수 정원과 여관 사이) → 뒷골목
                    new TownExit { X = 3732, Y = 1245, W = 108, H = 180, ToMap = "alley", ArriveX = 210, ArriveY = 750, ArriveFacing = 2 },
                },
            },
            new TownMap
            {
                Id = "field", NameKey = "town.map.field", Background = "Backgrounds/map_field_start", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 1770, Music = "bgm_lobby", Scene = TownScenes.Field,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits =
                {
                    // 위 성문 아치 → 광장 성문 앞
                    new TownExit { X = 1824, Y = 1896, W = 192, H = 120, ToMap = "plaza", ArriveX = 1920, ArriveY = 330, ArriveFacing = 3 },
                    // 서쪽 길 → 농가, 동쪽 길 → 숲길
                    new TownExit { X = 0, Y = 900, W = 108, H = 210, ToMap = "farm", ArriveX = 3630, ArriveY = 1000, ArriveFacing = 1 },
                    new TownExit { X = 3732, Y = 690, W = 108, H = 210, ToMap = "forest", ArriveX = 210, ArriveY = 900, ArriveFacing = 2 },
                },
            },
            new TownMap
            {
                Id = "hall", NameKey = "town.map.hall", Background = "", Width = 2304, Height = 1080, Scale = 1f,
                SpawnX = 1152, SpawnY = 120, Music = "bgm_lobby", Scene = TownScenes.Hall,
                Floor = new float[] { 36, 0, 2268, 0, 2268, 1044, 36, 1044 },
                // 아래 가운데 문 → 광장 길드 홀 앞
                Exits = { new TownExit { X = 1056, Y = 0, W = 192, H = 60, ToMap = "plaza", ArriveX = 1920, ArriveY = 1320, ArriveFacing = 0 } },
            },
            // ── 바깥 (각 3840×2160) ──
            new TownMap
            {
                Id = "farm", NameKey = "town.map.farm", Background = "", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 1000, Scene = TownScenes.Farm,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits =
                {
                    new TownExit { X = 3732, Y = 930, W = 108, H = 200, ToMap = "field", ArriveX = 210, ArriveY = 1000, ArriveFacing = 2 },
                    new TownExit { X = 2640, Y = 2052, W = 180, H = 108, ToMap = "hill", ArriveX = 2700, ArriveY = 240, ArriveFacing = 3 },
                },
            },
            new TownMap
            {
                Id = "forest", NameKey = "town.map.forest", Background = "", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 1080, Scene = TownScenes.ForestRoad,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits =
                {
                    new TownExit { X = 0, Y = 840, W = 108, H = 240, ToMap = "field", ArriveX = 3630, ArriveY = 800, ArriveFacing = 1 },
                    new TownExit { X = 3732, Y = 1080, W = 108, H = 240, ToMap = "fairy", ArriveX = 210, ArriveY = 1140, ArriveFacing = 2 },
                    new TownExit { X = 1740, Y = 0, W = 360, H = 108, ToMap = "gate", ArriveX = 1050, ArriveY = 1980, ArriveFacing = 0 },
                },
            },
            new TownMap
            {
                Id = "fairy", NameKey = "town.map.fairy", Background = "", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 1200, Scene = TownScenes.FairyWood,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits =
                {
                    new TownExit { X = 0, Y = 1080, W = 108, H = 240, ToMap = "forest", ArriveX = 3630, ArriveY = 1140, ArriveFacing = 1 },
                    new TownExit { X = 3732, Y = 990, W = 108, H = 210, ToMap = "deep", ArriveX = 210, ArriveY = 1000, ArriveFacing = 2 },
                },
            },
            new TownMap
            {
                Id = "deep", NameKey = "town.map.deep", Background = "", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 900, Scene = TownScenes.DeepWood,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits =
                {
                    new TownExit { X = 0, Y = 900, W = 108, H = 240, ToMap = "fairy", ArriveX = 3630, ArriveY = 1100, ArriveFacing = 1 },
                    new TownExit { X = 3732, Y = 1050, W = 108, H = 210, ToMap = "spring", ArriveX = 210, ArriveY = 1155, ArriveFacing = 2 },
                },
            },
            new TownMap
            {
                Id = "gate", NameKey = "town.map.gate", Background = "", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 900, Scene = TownScenes.OldGate,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits =
                {
                    new TownExit { X = 900, Y = 2052, W = 300, H = 108, ToMap = "forest", ArriveX = 1920, ArriveY = 300, ArriveFacing = 3 },
                    // 관문 아치를 지나면 산길
                    new TownExit { X = 1824, Y = 1560, W = 192, H = 60, ToMap = "pass", ArriveX = 1920, ArriveY = 240, ArriveFacing = 3 },
                },
            },
            // ── 실내 (각 2304×1080, 아래 가운데 문으로 나간다) ──
            new TownMap
            {
                Id = "inn", NameKey = "town.map.inn", Background = "", Width = 2304, Height = 1080, Scale = 1f,
                SpawnX = 1152, SpawnY = 120, Music = "bgm_lobby", Scene = TownScenes.Inn,
                Floor = new float[] { 36, 0, 2268, 0, 2268, 1044, 36, 1044 },
                Exits = { new TownExit { X = 1056, Y = 0, W = 192, H = 60, ToMap = "plaza", ArriveX = 3000, ArriveY = 1320, ArriveFacing = 0 } },
            },
            new TownMap
            {
                Id = "supply", NameKey = "town.map.supply", Background = "", Width = 2304, Height = 1080, Scale = 1f,
                SpawnX = 1152, SpawnY = 120, Music = "bgm_lobby", Scene = TownScenes.Supply,
                Floor = new float[] { 36, 0, 2268, 0, 2268, 1044, 36, 1044 },
                Exits = { new TownExit { X = 1056, Y = 0, W = 192, H = 60, ToMap = "plaza", ArriveX = 900, ArriveY = 1320, ArriveFacing = 0 } },
            },
            new TownMap
            {
                Id = "smithy", NameKey = "town.map.smithy", Background = "", Width = 2304, Height = 1080, Scale = 1f,
                SpawnX = 1152, SpawnY = 120, Music = "bgm_lobby", Scene = TownScenes.Smithy,
                Floor = new float[] { 36, 0, 2268, 0, 2268, 1044, 36, 1044 },
                Exits = { new TownExit { X = 1056, Y = 0, W = 192, H = 60, ToMap = "plaza", ArriveX = 3510, ArriveY = 270, ArriveFacing = 0 } },
            },
            new TownMap
            {
                Id = "house", NameKey = "town.map.house", Background = "", Width = 2304, Height = 1080, Scale = 1f,
                SpawnX = 1152, SpawnY = 120, Music = "bgm_lobby", Scene = TownScenes.PipHouse,
                Floor = new float[] { 36, 0, 2268, 0, 2268, 1044, 36, 1044 },
                Exits = { new TownExit { X = 1056, Y = 0, W = 192, H = 60, ToMap = "plaza", ArriveX = 270, ArriveY = 790, ArriveFacing = 0 } },
            },
            // ── 확장 2: 산 (관문 너머) ──
            new TownMap
            {
                Id = "pass", NameKey = "town.map.pass", Background = "", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 300, Scene = TownScenes.MountainPass,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits =
                {
                    new TownExit { X = 1800, Y = 0, W = 240, H = 108, ToMap = "gate", ArriveX = 1920, ArriveY = 1470, ArriveFacing = 0 },
                    new TownExit { X = 1740, Y = 2052, W = 360, H = 108, ToMap = "ruins", ArriveX = 1920, ArriveY = 240, ArriveFacing = 3 },
                },
            },
            new TownMap
            {
                Id = "ruins", NameKey = "town.map.ruins", Background = "", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 300, Scene = TownScenes.Ruins,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits =
                {
                    new TownExit { X = 1800, Y = 0, W = 240, H = 108, ToMap = "pass", ArriveX = 1920, ArriveY = 1980, ArriveFacing = 0 },
                    new TownExit { X = 1740, Y = 2052, W = 360, H = 108, ToMap = "summit", ArriveX = 1920, ArriveY = 240, ArriveFacing = 3 },
                },
            },
            new TownMap
            {
                Id = "summit", NameKey = "town.map.summit", Background = "", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 300, Scene = TownScenes.Summit,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits = { new TownExit { X = 1800, Y = 0, W = 240, H = 108, ToMap = "ruins", ArriveX = 1920, ArriveY = 1980, ArriveFacing = 0 } },
            },
            // ── 확장 2: 마을 뒤 ──
            new TownMap
            {
                Id = "alley", NameKey = "town.map.alley", Background = "", Width = 3840, Height = 1440, Scale = 1f,
                SpawnX = 600, SpawnY = 600, Music = "bgm_lobby", Scene = TownScenes.Alley,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 1404, 36, 1404 },
                Exits =
                {
                    new TownExit { X = 0, Y = 600, W = 108, H = 300, ToMap = "plaza", ArriveX = 3600, ArriveY = 1335, ArriveFacing = 1 },
                    new TownExit { X = 906, Y = 855, W = 168, H = 45, ToMap = "olgahouse", ArriveX = 1152, ArriveY = 120, ArriveFacing = 3 },
                    new TownExit { X = 2556, Y = 855, W = 168, H = 45, ToMap = "storehouse", ArriveX = 1152, ArriveY = 120, ArriveFacing = 3 },
                },
            },
            new TownMap
            {
                Id = "olgahouse", NameKey = "town.map.olgahouse", Background = "", Width = 2304, Height = 1080, Scale = 1f,
                SpawnX = 1152, SpawnY = 120, Music = "bgm_lobby", Scene = TownScenes.OlgaHouse,
                Floor = new float[] { 36, 0, 2268, 0, 2268, 1044, 36, 1044 },
                Exits = { new TownExit { X = 1056, Y = 0, W = 192, H = 60, ToMap = "alley", ArriveX = 990, ArriveY = 840, ArriveFacing = 0 } },
            },
            new TownMap
            {
                Id = "storehouse", NameKey = "town.map.storehouse", Background = "", Width = 2304, Height = 1080, Scale = 1f,
                SpawnX = 1152, SpawnY = 120, Music = "bgm_lobby", Scene = TownScenes.Storehouse,
                Floor = new float[] { 36, 0, 2268, 0, 2268, 1044, 36, 1044 },
                Exits = { new TownExit { X = 1056, Y = 0, W = 192, H = 60, ToMap = "alley", ArriveX = 2640, ArriveY = 840, ArriveFacing = 0 } },
            },
            // ── 확장 2: 언덕 · 샘 ──
            new TownMap
            {
                Id = "hill", NameKey = "town.map.hill", Background = "", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 2700, SpawnY = 300, Scene = TownScenes.Hill,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits = { new TownExit { X = 2580, Y = 0, W = 240, H = 108, ToMap = "farm", ArriveX = 2700, ArriveY = 1980, ArriveFacing = 0 } },
            },
            new TownMap
            {
                Id = "spring", NameKey = "town.map.spring", Background = "", Width = 3840, Height = 2160, Scale = 1f,
                SpawnX = 1920, SpawnY = 900, Scene = TownScenes.Spring,
                Floor = new float[] { 36, 36, 3804, 36, 3804, 2124, 36, 2124 },
                Exits = { new TownExit { X = 0, Y = 1050, W = 108, H = 210, ToMap = "deep", ArriveX = 3600, ArriveY = 1155, ArriveFacing = 1 } },
            },
        };

        private static TownAction Talk() => new TownAction { Kind = TownActionKind.Talk, Key = "talk", LabelKey = "town.act.talk" };
        private static TownAction Observe() => new TownAction { Kind = TownActionKind.Observe, Key = "observe", LabelKey = "town.act.observe" };
        private static TownAction Rest() => new TownAction { Kind = TownActionKind.Rest, Key = "rest", LabelKey = "town.act.rest" };
        private static TownAction Hero(Job job, string key) => new TownAction { Kind = TownActionKind.Hero, Key = key, Hero = job, LabelKey = "town.act." + key };

        public static readonly IReadOnlyList<TownNpc> Npcs = new[]
        {
            new TownNpc { Key = "clerk", NameKey = "town.npc.clerk", RoleKey = "lobby.clerkSub", Map = "hall", X = 1152, Y = 786, Facing = 0, SpriteKey = "clerk", ArtKey = "clerk",
                Actions = { Talk(), Observe() } },
            new TownNpc { Key = "harley", NameKey = "town.npc.harley", RoleKey = "town.role.harley", Map = "plaza", X = 1410, Y = 990, Facing = 0, SpriteKey = "harley", ArtKey = "harley",
                Actions = { Talk(), new TownAction { Kind = TownActionKind.Trade, Key = "trade", LabelKey = "town.act.trade" }, Observe(), Hero(Job.Guardian, "haggle") } },
            new TownNpc { Key = "olga", NameKey = "town.npc.olga", RoleKey = "town.role.olga", Map = "plaza", X = 3180, Y = 1200, Facing = 1, SpriteKey = "olga", ArtKey = "olga",
                Actions = { Talk(), Observe(), Hero(Job.Priest, "comfort"), Hero(Job.Mage, "inquire") } },
            // 프롤로그: 산을 넘어온 피난민. 셀린의 아침은 이 사람 앞에서 시작한다
            new TownNpc { Key = "granny", NameKey = "town.npc.granny", RoleKey = "town.role.granny", Map = "plaza", X = 960, Y = 640, Facing = 1, SpriteKey = "granny", ArtKey = "granny",
                Actions = { Talk(), Observe() } },
            new TownNpc { Key = "pip", NameKey = "town.npc.pip", RoleKey = "town.role.pip", Map = "plaza", X = 1680, Y = 660, Facing = 2, SpriteKey = "pip", ArtKey = "pip",
                Actions = { Talk(), Observe(), Hero(Job.Priest, "comfort") } },
            new TownNpc { Key = "born", NameKey = "town.npc.born", RoleKey = "town.role.born", Map = "field", X = 2100, Y = 1740, Facing = 0, SpriteKey = "born", ArtKey = "born",
                Actions = { Talk(), Observe(), Hero(Job.Warrior, "spar") } },
            new TownNpc { Key = "ines", NameKey = "town.npc.ines", RoleKey = "town.role.ines", Map = "field", X = 3300, Y = 990, Facing = 1, SpriteKey = "ines", ArtKey = "ines",
                Actions = { Talk(), Observe(), Hero(Job.Warrior, "spar"), Hero(Job.Mage, "inquire") } },
            // 2일차: 마을 사람들 (도트·그림은 공용 townsfolk, 색만 다르다)
            new TownNpc { Key = "farmer", NameKey = "town.npc.farmer", RoleKey = "town.role.farmer", Map = "farm", X = 990, Y = 660, Facing = 0, SpriteKey = "townsfolk", ArtKey = "townsfolk", Actions = { Talk(), Observe() } },
            new TownNpc { Key = "guard", NameKey = "town.npc.guard", RoleKey = "town.role.guard", Map = "gate", X = 1560, Y = 900, Facing = 0, SpriteKey = "townsfolk", ArtKey = "townsfolk", Actions = { Talk(), Observe() } },
            new TownNpc { Key = "innkeeper", NameKey = "town.npc.innkeeper", RoleKey = "town.role.innkeeper", Map = "inn", X = 600, Y = 786, Facing = 0, SpriteKey = "townsfolk", ArtKey = "townsfolk", Actions = { Talk(), Rest(), Observe() } },
            new TownNpc { Key = "shopkeeper", NameKey = "town.npc.shopkeeper", RoleKey = "town.role.shopkeeper", Map = "supply", X = 1152, Y = 786, Facing = 0, SpriteKey = "townsfolk", ArtKey = "townsfolk", Actions = { Talk(), Observe() } },
            new TownNpc { Key = "smith", NameKey = "town.npc.smith", RoleKey = "town.role.smith", Map = "smithy", X = 1152, Y = 786, Facing = 0, SpriteKey = "townsfolk", ArtKey = "townsfolk", Actions = { Talk(), Observe() } },
            // 3일차: 산 · 언덕 사람들
            new TownNpc { Key = "hermit", NameKey = "town.npc.hermit", RoleKey = "town.role.hermit", Map = "pass", X = 900, Y = 1140, Facing = 0, SpriteKey = "townsfolk", ArtKey = "townsfolk", Actions = { Talk(), Observe(), Hero(Job.Priest, "comfort") } },
            new TownNpc { Key = "scholar", NameKey = "town.npc.scholar", RoleKey = "town.role.scholar", Map = "ruins", X = 1200, Y = 810, Facing = 2, SpriteKey = "townsfolk", ArtKey = "townsfolk", Actions = { Talk(), Observe(), Hero(Job.Mage, "inquire") } },
            new TownNpc { Key = "hunter", NameKey = "town.npc.hunter", RoleKey = "town.role.hunter", Map = "hill", X = 3000, Y = 780, Facing = 1, SpriteKey = "townsfolk", ArtKey = "townsfolk", Actions = { Talk(), Observe(), Hero(Job.Warrior, "spar") } },
        };

        public static TownNpc Npc(string key) => Npcs.FirstOrDefault(n => n.Key == key);
        public static TownMap Map(string id) => Maps.FirstOrDefault(m => m.Id == id);

        /// <summary>v1 의뢰 줄기: 보른(순찰 → 소탕) → 이네스(재료 던전) → 마르그리트(기사 보어스).</summary>
        public static readonly IReadOnlyList<TownQuest> Quests = new[]
        {
            // 프롤로그 (설계_프롤로그.md): 보른의 쪽지 「길목 정찰」을 게시판 앞에서 넷이 잡고, 접수는 마르그리트가 한다.
            // 귀환 보고 때 born-1도 끝난 것으로 찍는다 (보른의 다음은 본진 소탕). 예전 저장은 born-1이 끝났으면 clerk-0도 끝난 것으로 본다.
            new TownQuest { Id = "clerk-0", Npc = "clerk", QuestId = "start-1", RewardGold = 200, RewardMaterials = 1 },
            new TownQuest { Id = "born-1", Npc = "born", QuestId = "start-1", After = "clerk-0", RewardGold = 200, RewardMaterials = 1 },
            new TownQuest { Id = "born-2", Npc = "born", QuestId = "start-2", After = "born-1", RewardGold = 300, RewardTokens = 1 },
            new TownQuest { Id = "ines-1", Npc = "ines", QuestId = "dungeon-exp-1", After = "born-2", RewardMaterials = 3 },
            new TownQuest { Id = "clerk-boss", Npc = "clerk", QuestId = "start-3", After = "ines-1", RewardTokens = 2, RewardGold = 500 },
            // 곁가지: 마을 사람 의뢰 (같은 전투를 다른 사정으로)
            new TownQuest { Id = "farmer-1", Npc = "farmer", QuestId = "start-2", After = "born-1", RewardGold = 150, RewardMaterials = 1 },
            new TownQuest { Id = "smith-1", Npc = "smith", QuestId = "dungeon-gold-1", After = "ines-1", RewardMaterials = 2 },
            new TownQuest { Id = "innkeeper-1", Npc = "innkeeper", QuestId = "coast-1", After = "clerk-boss", RewardGold = 400, RewardTokens = 1 },
            // 산 줄기: 은둔자(고봉 정찰) → 학자(고봉 소탕). 언덕: 사냥꾼(경험 던전 중급)
            new TownQuest { Id = "hermit-1", Npc = "hermit", QuestId = "peak-1", After = "clerk-boss", RewardGold = 300, RewardMaterials = 2 },
            new TownQuest { Id = "scholar-1", Npc = "scholar", QuestId = "peak-2", After = "hermit-1", RewardTokens = 1, RewardMaterials = 2 },
            new TownQuest { Id = "hunter-1", Npc = "hunter", QuestId = "dungeon-exp-2", After = "ines-1", RewardGold = 300, RewardMaterials = 2 },
            // 두 번째 줄기: 끝낸 사람에게 다음 의뢰가 이어진다 (마을이 계속 돈다)
            new TownQuest { Id = "innkeeper-2", Npc = "innkeeper", QuestId = "coast-2", After = "innkeeper-1", RewardGold = 500, RewardTokens = 1 },
            new TownQuest { Id = "guard-1", Npc = "guard", QuestId = "coast-3", After = "innkeeper-2", RewardGold = 600, RewardTokens = 2 },
            new TownQuest { Id = "smith-2", Npc = "smith", QuestId = "dungeon-gold-2", After = "smith-1", RewardMaterials = 3 },
            new TownQuest { Id = "scholar-2", Npc = "scholar", QuestId = "peak-3", After = "scholar-1", RewardGold = 800, RewardTokens = 2 },
            new TownQuest { Id = "harley-1", Npc = "harley", QuestId = "raid-medium", After = "clerk-boss", RewardGold = 400, RewardMaterials = 4 },
            new TownQuest { Id = "olga-1", Npc = "olga", QuestId = "dungeon-exp-3", After = "clerk-boss", RewardGold = 300, RewardMaterials = 3 },
        };

        public static TownQuest Quest(string id) => Quests.FirstOrDefault(q => q.Id == id);

        public static readonly IReadOnlyList<TownThing> Things = new[]
        {
            new TownThing { Kind = TownThingKind.Chest, Key = "plaza-1", Map = "plaza", X = 3600, Y = 1800, Gold = 300 },
            new TownThing { Kind = TownThingKind.Chest, Key = "plaza-2", Map = "plaza", X = 990, Y = 900, Materials = 3, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "field-1", Map = "field", X = 600, Y = 1680, Gold = 500 },
            new TownThing { Kind = TownThingKind.Chest, Key = "field-2", Map = "field", X = 3450, Y = 180, Tokens = 1, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "field-3", Map = "field", X = 1560, Y = 420, Gold = 200, Materials = 2 },
            new TownThing { Kind = TownThingKind.Chest, Key = "field-4", Map = "field", X = 990, Y = 1320, CardId = 222, Hidden = true },
            new TownThing { Kind = TownThingKind.Egg, Key = "cat", Map = "plaza", X = 3180, Y = 690, Node = "egg.cat" },
            new TownThing { Kind = TownThingKind.Egg, Key = "compass", Map = "plaza", X = 1920, Y = 900, Node = "egg.compass" },
            new TownThing { Kind = TownThingKind.Egg, Key = "statue", Map = "field", X = 2490, Y = 270, Node = "egg.statue" },
            // 새 맵
            new TownThing { Kind = TownThingKind.Chest, Key = "farm-1", Map = "farm", X = 3300, Y = 300, Gold = 250 },
            new TownThing { Kind = TownThingKind.Chest, Key = "forest-1", Map = "forest", X = 3300, Y = 1500, Materials = 2, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "fairy-1", Map = "fairy", X = 2700, Y = 1500, Gold = 400 },
            new TownThing { Kind = TownThingKind.Chest, Key = "fairy-2", Map = "fairy", X = 480, Y = 1860, Materials = 3, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "gate-1", Map = "gate", X = 3450, Y = 450, Tokens = 1, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "deep-1", Map = "deep", X = 1020, Y = 480, Tokens = 2, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "deep-2", Map = "deep", X = 3300, Y = 1380, CardId = 45, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "house-1", Map = "house", X = 300, Y = 420, Gold = 120, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "smithy-1", Map = "smithy", X = 2160, Y = 450, Materials = 2 },
            new TownThing { Kind = TownThingKind.Egg, Key = "oldsign", Map = "forest", X = 2070, Y = 960, Node = "egg.oldsign" },
            new TownThing { Kind = TownThingKind.Egg, Key = "altar", Map = "deep", X = 1920, Y = 1050, Node = "egg.altar" },
            new TownThing { Kind = TownThingKind.Egg, Key = "letter", Map = "house", X = 1800, Y = 790, Node = "egg.letter" },
            // 확장 2
            new TownThing { Kind = TownThingKind.Chest, Key = "pass-1", Map = "pass", X = 3000, Y = 600, Materials = 2, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "ruins-1", Map = "ruins", X = 3300, Y = 1560, Tokens = 2, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "summit-1", Map = "summit", X = 600, Y = 1200, Tokens = 2, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "alley-1", Map = "alley", X = 1680, Y = 390, Gold = 180, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "olgahouse-1", Map = "olgahouse", X = 300, Y = 500, Gold = 200, Hidden = true },
            new TownThing { Kind = TownThingKind.Chest, Key = "storehouse-1", Map = "storehouse", X = 1800, Y = 480, Materials = 3 },
            new TownThing { Kind = TownThingKind.Chest, Key = "hill-1", Map = "hill", X = 480, Y = 1320, Gold = 300 },
            new TownThing { Kind = TownThingKind.Chest, Key = "spring-1", Map = "spring", X = 3180, Y = 1410, Tokens = 1, Hidden = true },
            new TownThing { Kind = TownThingKind.Egg, Key = "stele", Map = "ruins", X = 2940, Y = 690, Node = "egg.stele" },
            new TownThing { Kind = TownThingKind.Egg, Key = "view", Map = "summit", X = 1920, Y = 1700, Node = "egg.view" },
            new TownThing { Kind = TownThingKind.Egg, Key = "poster", Map = "alley", X = 2100, Y = 1125, Node = "egg.poster" },
            new TownThing { Kind = TownThingKind.Egg, Key = "cane", Map = "olgahouse", X = 1920, Y = 780, Node = "egg.cane" },
            new TownThing { Kind = TownThingKind.Egg, Key = "ledger", Map = "storehouse", X = 1440, Y = 660, Node = "egg.ledger" },
            new TownThing { Kind = TownThingKind.Egg, Key = "spring", Map = "spring", X = 1920, Y = 930, Node = "egg.spring" },
        };
    }
}
