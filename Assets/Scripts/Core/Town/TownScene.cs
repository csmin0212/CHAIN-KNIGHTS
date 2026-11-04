using System.Collections.Generic;

namespace ChainKnights.Core.Town
{
    /// <summary>바닥 한 구역: 타일 그림을 사각형에 깐다 (도트 단위, 원점 왼쪽 아래).</summary>
    public sealed class TownGround
    {
        public string Tile;
        public float X, Y, W, H;
    }

    /// <summary>
    /// 건물·소품 한 개. (X, Y)는 바닥에 닿는 기준점(그림 아래 가운데), W·H는 그림의 도트 크기.
    /// Block은 사람이 못 지나가는 띠의 높이(기준점에서 위로, 도트). Decal은 바닥 무늬처럼 맨 아래에 깔리는 것.
    /// </summary>
    public sealed class TownProp
    {
        public string Key;
        public float X, Y, W, H;
        public float Block;
        public bool Decal;
        /// <summary>앞뒤 정렬 보정 (양수면 더 뒤에).</summary>
        public float Z;
        public bool Blocks(float x, float y) => Block > 0 && x >= X - W / 2 && x <= X + W / 2 && y >= Y && y <= Y + Block;
    }

    /// <summary>사람이 못 지나가는 사각형 (도트).</summary>
    public sealed class TownRect
    {
        public float X, Y, W, H;
        public bool Contains(float x, float y) => x >= X && x <= X + W && y >= Y && y <= Y + H;
    }

    /// <summary>저녁에 켜지는 빛 한 점 (창문·가로등). Size는 빛무리 지름(도트).</summary>
    public sealed class TownLight
    {
        public float X, Y, Size;
        public string Color = "#FFD27A";
        public bool Flicker;
    }

    /// <summary>
    /// 도트 조각으로 짜는 맵 (에셋_광장_HD2D.md): 바닥 타일 + 건물·소품 + 막힌 곳 + 저녁 빛. 좌표는 모두 도트, 화면에는 Dot배(3)로 그린다.
    /// 그림 파일은 Art/Town/{Key}.png. 없으면 게임이 자리표시 상자를 그린다.
    /// </summary>
    public sealed class TownScene
    {
        public const float Dot = 3f;
        public string BaseTile;
        public List<TownGround> Grounds = new List<TownGround>();
        public List<TownProp> Props = new List<TownProp>();
        public List<TownRect> Blocks = new List<TownRect>();
        public List<TownLight> Lights = new List<TownLight>();

        public bool Blocked(float x, float y)
        {
            foreach (var p in Props)
                if (p.Blocks(x, y)) return true;
            foreach (var r in Blocks)
                if (r.Contains(x, y)) return true;
            return false;
        }
    }

    /// <summary>브렌 마을 광장과 성문 밖 들판 (각 1280×720도트 = 3840×2160px).</summary>
    public static class TownScenes
    {
        private static TownProp P(string key, float w, float h, float x, float y, float block = 0, bool decal = false, float z = 0)
            => new TownProp { Key = key, W = w, H = h, X = x, Y = y, Block = block, Decal = decal, Z = z };
        private static TownGround G(string tile, float x, float y, float w, float h) => new TownGround { Tile = tile, X = x, Y = y, W = w, H = h };
        private static TownRect R(float x, float y, float w, float h) => new TownRect { X = x, Y = y, W = w, H = h };
        private static TownLight L(float x, float y, float size = 40, string color = "#FFD27A", bool flicker = false)
            => new TownLight { X = x, Y = y, Size = size, Color = color, Flicker = flicker };

        // 건물 그림 크기 (도트): 에셋_광장_HD2D.md 4절
        private const float HallW = 320, HallH = 256, InnW = 224, InnH = 208, SupplyW = 192, SupplyH = 176, HouseW = 160, HouseH = 160, SmithyW = 192, SmithyH = 176, GateW = 256, GateH = 192;

        public static readonly TownScene Plaza = new TownScene
        {
            BaseTile = "ground_cobble",
            Grounds =
            {
                // 가장자리 풀밭, 성문으로 가는 흙길
                G("ground_grass_flowers", 0, 0, 200, 720),
                G("ground_grass", 0, 640, 1280, 80),
                G("ground_grass", 0, 0, 1280, 96),
                G("ground_grass_flowers", 1216, 0, 64, 720),
                G("ground_dirt", 1000, 236, 200, 64),
            },
            Props =
            {
                // 바닥 무늬
                P("decal_compass", 192, 112, 640, 244, decal: true),
                P("prop_stairs", 64, 32, 640, 432, decal: true),
                // 건물 (정면이 아래를 본다). 앞 벽 띠만 막는다
                P("bld_guild_hall", HallW, HallH, 640, 440, block: 96),
                P("bld_supply", SupplyW, SupplyH, 290, 448, block: 64),
                P("bld_inn", InnW, InnH, 1024, 460, block: 72),
                P("bld_house_c", HouseW, HouseH, 96, 560, block: 56),
                P("bld_house_a", HouseW, HouseH, 96, 220, block: 56),
                P("bld_house_b", HouseW, HouseH, 96, 40, block: 56),
                P("bld_smithy", SmithyW, SmithyH, 1150, 40, block: 64),
                P("bld_gate", GateW, GateH, 1160, 250),
                // 광장 가운데
                P("prop_fountain", 96, 80, 640, 108, block: 44),
                P("prop_well", 64, 64, 420, 300, block: 36),
                P("prop_quest_board", 64, 64, 820, 400, block: 24),
                P("prop_stall_red", 64, 64, 300, 330, block: 40),
                P("prop_stall_blue", 64, 64, 300, 250, block: 40),
                P("prop_stall_green", 64, 64, 380, 190, block: 40),
                P("prop_bench", 48, 32, 480, 210, block: 16),
                P("prop_bench", 48, 32, 800, 210, block: 16),
                P("prop_lamppost", 16, 80, 560, 420, block: 8),
                P("prop_lamppost", 16, 80, 720, 420, block: 8),
                P("prop_lamppost", 16, 80, 430, 130, block: 8),
                P("prop_lamppost", 16, 80, 850, 130, block: 8),
                P("prop_lamppost", 16, 80, 1000, 250, block: 8),
                P("prop_banner_pole", 16, 80, 1040, 330, block: 8),
                P("prop_banner_pole", 16, 80, 1040, 230, block: 8),
                P("prop_signpost", 24, 40, 980, 280, block: 12),
                // 보급소 앞 상자·통, 여관 앞 화분
                P("prop_barrel", 16, 24, 356, 440, block: 16),
                P("prop_barrel", 16, 24, 374, 440, block: 16),
                P("prop_crate", 16, 16, 340, 450, block: 12),
                P("prop_flowerpot", 16, 24, 1000, 456, block: 12),
                P("prop_flowerpot", 16, 24, 1048, 456, block: 12),
                // 나무·덤불·울타리 (풀밭 가장자리)
                P("prop_tree_round", 96, 128, 190, 650, block: 24),
                P("prop_tree_round", 96, 128, 870, 672, block: 24),
                P("prop_tree_round", 96, 128, 1230, 620, block: 24),
                P("prop_tree_round", 96, 128, 60, 470, block: 24),
                P("prop_tree_round", 96, 128, 470, 20, block: 24),
                P("prop_tree_round", 96, 128, 900, 16, block: 24),
                P("prop_tree_small", 64, 96, 1240, 120, block: 16),
                P("prop_tree_small", 64, 96, 210, 400, block: 16),
                P("prop_bush", 32, 32, 230, 600, block: 20),
                P("prop_bush", 32, 32, 215, 520, block: 20),
                P("prop_bush", 32, 32, 1200, 540, block: 20),
                P("prop_bush", 32, 32, 1236, 400, block: 20),
                P("prop_bush", 32, 32, 600, 96, block: 20),
                P("prop_bush", 32, 32, 700, 90, block: 20),
                P("prop_bush", 32, 32, 1060, 100, block: 20),
                P("prop_fence", 48, 24, 230, 110, block: 16),
                P("prop_fence", 48, 24, 278, 110, block: 16),
                P("prop_fence", 48, 24, 326, 110, block: 16),
                P("prop_fence", 48, 24, 1010, 104, block: 16),
                P("prop_wall_low", 64, 24, 540, 648, block: 16),
                P("prop_wall_low", 64, 24, 740, 648, block: 16),
            },
            Blocks =
            {
                // 성문: 양쪽 탑만 막고 가운데 아치는 통로 (출구)
                R(1032, 250, 96, 70),
                R(1192, 250, 96, 70),
            },
            Lights =
            {
                // 가로등
                L(560, 492, 48, flicker: true), L(720, 492, 48, flicker: true), L(430, 202, 48, flicker: true), L(850, 202, 48, flicker: true), L(1000, 322, 48, flicker: true),
                // 길드 홀 창문 (1층·2층)
                L(545, 500, 36), L(600, 500, 36), L(690, 500, 36), L(745, 500, 36), L(548, 584, 32), L(732, 584, 32), L(640, 596, 30),
                // 여관·보급소·집·대장간
                L(960, 520, 34), L(1090, 520, 34), L(968, 592, 30), L(1082, 592, 30),
                L(250, 520, 32), L(330, 520, 32),
                L(70, 610, 28), L(122, 610, 28), L(70, 270, 28), L(122, 270, 28), L(70, 90, 28), L(122, 90, 28),
                L(1150, 90, 70, "#FF9A4A", flicker: true),
            },
        };

        public static readonly TownScene Field = new TownScene
        {
            BaseTile = "ground_meadow",
            Grounds =
            {
                G("ground_grass", 0, 560, 1280, 160),
                G("ground_grass_flowers", 200, 120, 400, 180),
                G("ground_grass_flowers", 760, 60, 360, 200),
                // 성문에서 오른쪽으로 굽이치는 흙길
                G("ground_dirt", 0, 396, 520, 72),
                G("ground_dirt", 470, 300, 100, 230),
                G("ground_dirt", 540, 430, 740, 72),
                G("ground_dirt", 820, 180, 80, 260),
            },
            Props =
            {
                P("bld_gate", GateW, GateH, 60, 420),
                P("field_golem_statue", 64, 96, 860, 520, block: 28),
                P("prop_signpost", 24, 40, 560, 410, block: 12),
                P("field_rock", 64, 48, 350, 250, block: 40),
                P("field_rock", 64, 48, 960, 600, block: 40),
                P("field_rock", 64, 48, 1150, 200, block: 40),
                P("field_rock", 64, 48, 500, 520, block: 40),
                P("field_rock", 64, 48, 1060, 330, block: 40),
                // 숲 가장자리 (위·아래)
                P("field_tree_tall", 128, 160, 120, 620, block: 24),
                P("field_tree_tall", 128, 160, 280, 650, block: 24),
                P("field_tree_tall", 128, 160, 440, 610, block: 24),
                P("field_tree_tall", 128, 160, 620, 660, block: 24),
                P("field_tree_tall", 128, 160, 780, 620, block: 24),
                P("field_tree_tall", 128, 160, 980, 650, block: 24),
                P("field_tree_tall", 128, 160, 1140, 610, block: 24),
                P("field_tree_tall", 128, 160, 1250, 660, block: 24),
                P("field_tree_tall", 128, 160, 240, 0, block: 24),
                P("field_tree_tall", 128, 160, 560, 10, block: 24),
                P("field_tree_tall", 128, 160, 880, 0, block: 24),
                P("field_tree_tall", 128, 160, 1180, 10, block: 24),
                P("prop_tree_round", 96, 128, 420, 150, block: 24),
                P("prop_tree_round", 96, 128, 1000, 110, block: 24),
                P("prop_tree_small", 64, 96, 700, 560, block: 16),
                P("prop_tree_small", 64, 96, 1230, 440, block: 16),
                P("prop_bush", 32, 32, 300, 470, block: 20),
                P("prop_bush", 32, 32, 640, 300, block: 20),
                P("prop_bush", 32, 32, 760, 250, block: 20),
                P("prop_bush", 32, 32, 1100, 500, block: 20),
                P("prop_bush", 32, 32, 180, 200, block: 20),
                P("prop_fence", 48, 24, 200, 470, block: 16),
                P("prop_fence", 48, 24, 248, 470, block: 16),
                P("prop_fence", 48, 24, 200, 290, block: 16),
                P("prop_fence", 48, 24, 248, 290, block: 16),
                P("prop_lamppost", 16, 80, 200, 420, block: 8),
            },
            Blocks =
            {
                // 성문 양쪽 탑 (아치는 광장으로 가는 출구)
                R(-68, 420, 96, 70),
                R(92, 420, 96, 70),
                R(0, 0, 1280, 8),
            },
            Lights =
            {
                L(200, 492, 48, flicker: true), L(40, 520, 36, flicker: true), L(80, 520, 36, flicker: true),
            },
        };
    }
}
