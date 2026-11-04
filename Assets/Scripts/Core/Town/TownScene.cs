using System.Collections.Generic;

namespace ChainKnights.Core.Town
{
    /// <summary>
    /// 바닥 한 구역 (도트 단위, 원점 왼쪽 아래). 사각형(X·Y·W·H)이거나, Points가 있으면 폭 Width의 길(폴리라인).
    /// Edge가 0보다 크면 가장자리를 노이즈로 그만큼 깎아 자연스럽게 잇는다. 뒤에 적힌 구역이 앞의 것을 덮는다.
    /// </summary>
    public sealed class TownGround
    {
        public string Tile;
        public float X, Y, W, H;
        public float Edge;
        public float Width;
        public float[] Points;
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
        /// <summary>맵 크기 (도트). TownMap.Width/Height = W·H × Dot.</summary>
        public float W = 1280, H = 720;
        /// <summary>저녁 막 색과 진하기 (바깥은 남색, 실내는 따뜻한 갈색).</summary>
        public string Tint = "#1C2A4C";
        public float TintAlpha = 0.2f;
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
        /// <summary>가장자리를 edge 도트만큼 노이즈로 깎은 구역.</summary>
        private static TownGround Gs(string tile, float x, float y, float w, float h, float edge) => new TownGround { Tile = tile, X = x, Y = y, W = w, H = h, Edge = edge };
        /// <summary>폭 width의 길: 점들을 잇는 폴리라인 (x, y 쌍). 가장자리는 폭의 18%만큼 일렁인다.</summary>
        private static TownGround Road(string tile, float width, params float[] points) => new TownGround { Tile = tile, Width = width, Points = points };
        private static TownRect R(float x, float y, float w, float h) => new TownRect { X = x, Y = y, W = w, H = h };
        private static TownLight L(float x, float y, float size = 40, string color = "#FFD27A", bool flicker = false)
            => new TownLight { X = x, Y = y, Size = size, Color = color, Flicker = flicker };

        // 건물 그림 크기 (도트): 에셋_광장_HD2D.md 4절
        private const float HallW = 320, HallH = 256, InnW = 224, InnH = 208, SupplyW = 192, SupplyH = 176, HouseW = 160, HouseH = 160, SmithyW = 192, SmithyH = 176, GateW = 256, GateH = 192;

        // ───────────────────────── 브렌 마을 광장 ─────────────────────────
        // 성벽으로 둘러싸인 돌바닥 광장. 아래쪽 가운데가 성문(들판으로), 위쪽에 길드 홀, 양옆에 보급소·여관, 왼쪽에 집 세 채, 오른쪽 아래 대장간.
        // 풀은 울타리 친 정원 두 곳과 북쪽 가장자리에만 (가장자리는 노이즈로 깎는다). 건물은 모두 돌바닥 위에 선다.
        public static readonly TownScene Plaza = new TownScene
        {
            BaseTile = "ground_cobble",
            Grounds =
            {
                Gs("ground_grass", 0, 668, 1280, 60, 10),
                Gs("ground_grass_flowers", 200, 200, 180, 150, 8),   // 왼쪽 정원 (우물·나무)
                Gs("ground_grass", 1040, 250, 200, 160, 8),          // 오른쪽 정원 (분수)
            },
            Props =
            {
                // 바닥 무늬
                P("decal_compass", 192, 112, 640, 262, decal: true),
                // 성벽 (아래 가장자리) + 성문. 벽은 성문보다 뒤에 그린다
                P("prop_wall_town", 176, 88, 88, 0, block: 88, z: 1), P("prop_wall_town", 176, 88, 264, 0, block: 88, z: 1), P("prop_wall_town", 176, 88, 440, 0, block: 88, z: 1),
                P("prop_wall_town", 176, 88, 840, 0, block: 88, z: 1), P("prop_wall_town", 176, 88, 1016, 0, block: 88, z: 1), P("prop_wall_town", 176, 88, 1192, 0, block: 88, z: 1),
                P("bld_gate", GateW, GateH, 640, 0),
                // 건물 (정면이 아래를 본다). 그림 전체를 막는다: 지붕 뒤로 들어가 가려지는 일이 없게 (쯔꾸르식)
                P("bld_guild_hall", HallW, HallH, 640, 470, block: HallH),
                P("bld_supply", SupplyW, SupplyH, 300, 480, block: SupplyH),
                P("bld_inn", InnW, InnH, 1000, 480, block: InnH),
                P("bld_house_c", HouseW, HouseH, 90, 500, block: HouseH),
                P("bld_house_a", HouseW, HouseH, 90, 300, block: HouseH),
                P("bld_house_b", HouseW, HouseH, 110, 110, block: HouseH),
                P("bld_smithy", SmithyW, SmithyH, 1170, 120, block: SmithyH),
                // 정원: 울타리 · 우물 · 분수 · 나무
                P("prop_fence", 48, 24, 214, 192, block: 16), P("prop_fence", 48, 24, 262, 192, block: 16), P("prop_fence", 48, 24, 334, 192, block: 16),
                P("prop_well", 64, 64, 300, 260, block: 36),
                P("prop_tree_round", 96, 128, 240, 300, block: 24),
                P("prop_bush", 32, 32, 350, 230, block: 20), P("prop_bush", 32, 32, 215, 330, block: 20),
                P("prop_fence", 48, 24, 1064, 242, block: 16), P("prop_fence", 48, 24, 1112, 242, block: 16), P("prop_fence", 48, 24, 1196, 242, block: 16),
                P("prop_fountain", 96, 80, 1140, 300, block: 44),
                P("prop_tree_small", 64, 96, 1080, 380, block: 16),
                P("prop_bush", 32, 32, 1210, 380, block: 20), P("prop_bush", 32, 32, 1060, 280, block: 20),
                // 노점 줄 (길드 홀 왼쪽 앞)
                P("prop_stall_red", 64, 64, 400, 390, block: 40), P("prop_stall_blue", 64, 64, 470, 390, block: 40), P("prop_stall_green", 64, 64, 540, 390, block: 40),
                // 의뢰 게시판 (길드 홀 오른쪽 앞), 벤치, 가로등, 표지판
                P("prop_quest_board", 64, 64, 900, 420, block: 24),
                P("prop_bench", 48, 32, 500, 150, block: 16), P("prop_bench", 48, 32, 780, 150, block: 16),
                P("prop_lamppost", 16, 80, 560, 452, block: 8), P("prop_lamppost", 16, 80, 720, 452, block: 8),
                P("prop_lamppost", 16, 80, 560, 120, block: 8), P("prop_lamppost", 16, 80, 720, 120, block: 8),
                P("prop_lamppost", 16, 80, 1000, 440, block: 8), P("prop_lamppost", 16, 80, 300, 440, block: 8),
                P("prop_signpost", 24, 40, 700, 110, block: 12),
                P("prop_banner_pole", 16, 80, 1120, 470, block: 8),
                // 가게 앞 소품
                P("prop_flowerpot", 16, 24, 960, 476, block: 12), P("prop_flowerpot", 16, 24, 1040, 476, block: 12),
                P("prop_flowerpot", 16, 24, 262, 476, block: 12), P("prop_flowerpot", 16, 24, 340, 476, block: 12),
                P("prop_barrel", 16, 24, 1082, 136, block: 16), P("prop_barrel", 16, 24, 1098, 136, block: 16), P("prop_crate", 16, 16, 1110, 150, block: 12),
                // 북쪽 가장자리 나무
                P("prop_tree_round", 96, 128, 200, 680, block: 24), P("prop_tree_round", 96, 128, 860, 690, block: 24), P("prop_tree_round", 96, 128, 1230, 690, block: 24),
                P("prop_tree_small", 64, 96, 440, 690, block: 16),
            },
            Blocks =
            {
                // 성문: 양쪽 탑만 막고 가운데 아치는 들판으로 가는 출구
                R(512, 0, 96, 192),
                R(672, 0, 96, 192),
            },
            Lights =
            {
                // 가로등
                L(560, 524, 48, flicker: true), L(720, 524, 48, flicker: true), L(560, 192, 48, flicker: true), L(720, 192, 48, flicker: true), L(1000, 512, 48, flicker: true), L(300, 512, 48, flicker: true),
                // 길드 홀 창문
                L(545, 530, 36), L(600, 530, 36), L(690, 530, 36), L(745, 530, 36), L(548, 614, 32), L(732, 614, 32), L(640, 626, 30),
                // 여관·보급소·집·대장간
                L(950, 552, 34), L(1050, 552, 34), L(958, 622, 30), L(1042, 622, 30),
                L(260, 552, 32), L(340, 552, 32),
                L(70, 570, 28), L(130, 570, 28), L(60, 370, 28), L(120, 370, 28), L(80, 180, 28), L(140, 180, 28),
                L(1170, 170, 70, "#FF9A4A", flicker: true),
                // 성문 횃불
                L(600, 110, 36, flicker: true), L(680, 110, 36, flicker: true),
            },
        };

        // ───────────────────────── 성문 밖 들판 ─────────────────────────
        // 위쪽 가장자리가 마을 성벽(가운데 성문 = 광장으로), 흙길이 성문에서 내려와 오른쪽으로 굽이친다. 양옆·아래는 숲 가장자리.
        public static readonly TownScene Field = new TownScene
        {
            BaseTile = "ground_meadow",
            Grounds =
            {
                Gs("ground_grass_flowers", 150, 380, 260, 170, 12),
                Gs("ground_grass", 900, 420, 300, 180, 12),
                Gs("ground_grass_flowers", 300, 80, 300, 160, 12),
                Road("ground_dirt", 60, 640, 650, 640, 520, 560, 430, 520, 330, 600, 250, 760, 230, 900, 300, 1040, 310, 1200, 260),
                Road("ground_dirt", 44, 760, 230, 820, 170),
                Gs("ground_cobble", 790, 96, 80, 72, 4),                // 구골 동상 받침 자리
            },
            Props =
            {
                // 성벽 + 성문 (위 가장자리)
                P("prop_wall_town", 176, 88, 88, 632, block: 88, z: 1), P("prop_wall_town", 176, 88, 264, 632, block: 88, z: 1), P("prop_wall_town", 176, 88, 440, 632, block: 88, z: 1),
                P("prop_wall_town", 176, 88, 840, 632, block: 88, z: 1), P("prop_wall_town", 176, 88, 1016, 632, block: 88, z: 1), P("prop_wall_town", 176, 88, 1192, 632, block: 88, z: 1),
                P("bld_gate", GateW, GateH, 640, 632),
                P("prop_lamppost", 16, 80, 596, 596, block: 8), P("prop_lamppost", 16, 80, 684, 596, block: 8),
                P("prop_fence", 48, 24, 500, 606, block: 16), P("prop_fence", 48, 24, 548, 606, block: 16), P("prop_fence", 48, 24, 732, 606, block: 16), P("prop_fence", 48, 24, 780, 606, block: 16),
                // 구골 동상, 표지판, 바위
                P("field_golem_statue", 64, 96, 830, 110, block: 28),
                P("prop_signpost", 24, 40, 740, 270, block: 12),
                P("field_rock", 64, 48, 420, 330, block: 40), P("field_rock", 64, 48, 700, 380, block: 40), P("field_rock", 64, 48, 1120, 420, block: 40),
                P("field_rock", 64, 48, 250, 250, block: 40), P("field_rock", 64, 48, 960, 150, block: 40),
                // 숲 가장자리: 왼쪽·오른쪽·아래
                P("field_tree_tall", 128, 160, 40, 560, block: 24), P("field_tree_tall", 128, 160, 70, 420, block: 24), P("field_tree_tall", 128, 160, 30, 280, block: 24),
                P("field_tree_tall", 128, 160, 60, 140, block: 24), P("field_tree_tall", 128, 160, 90, 10, block: 24),
                P("field_tree_tall", 128, 160, 1240, 560, block: 24), P("field_tree_tall", 128, 160, 1210, 420, block: 24), P("field_tree_tall", 128, 160, 1250, 280, block: 24),
                P("field_tree_tall", 128, 160, 1220, 140, block: 24), P("field_tree_tall", 128, 160, 1190, 20, block: 24),
                P("field_tree_tall", 128, 160, 220, 0, block: 24), P("field_tree_tall", 128, 160, 420, 8, block: 24), P("field_tree_tall", 128, 160, 620, 0, block: 24),
                P("field_tree_tall", 128, 160, 720, 0, block: 24), P("field_tree_tall", 128, 160, 1020, 0, block: 24),
                P("prop_tree_round", 96, 128, 300, 520, block: 24), P("prop_tree_round", 96, 128, 1000, 560, block: 24),
                P("prop_tree_round", 96, 128, 450, 200, block: 24), P("prop_tree_round", 96, 128, 1100, 110, block: 24),
                P("prop_tree_small", 64, 96, 560, 560, block: 16), P("prop_tree_small", 64, 96, 880, 440, block: 16),
                P("prop_bush", 32, 32, 600, 480, block: 20), P("prop_bush", 32, 32, 480, 380, block: 20), P("prop_bush", 32, 32, 680, 200, block: 20),
                P("prop_bush", 32, 32, 950, 340, block: 20), P("prop_bush", 32, 32, 1130, 300, block: 20), P("prop_bush", 32, 32, 350, 450, block: 20),
            },
            Blocks =
            {
                R(512, 632, 96, 192),
                R(672, 632, 96, 192),
                R(0, 0, 1280, 8),
            },
            Lights =
            {
                L(596, 668, 48, flicker: true), L(684, 668, 48, flicker: true), L(600, 742, 36, flicker: true), L(680, 742, 36, flicker: true),
            },
        };

        // ───────────────────────── 길드 홀 실내 ─────────────────────────
        // 무대처럼 뒷벽만 있다. 가운데 접수대(마르그리트), 오른쪽 벽에 의뢰 게시판과 벽난로, 왼쪽에 책장과 2층 계단. 아래 가운데 돌바닥이 문(광장으로).
        public static readonly TownScene Hall = new TownScene
        {
            W = 768, H = 360, Tint = "#2A1E14", TintAlpha = 0.16f,   // 한 화면(1920×1080)에 다 들어온다
            BaseTile = "in_floor_wood",
            Grounds =
            {
                G("in_floor_stone", 0, 0, 768, 56),
            },
            Props =
            {
                P("in_carpet", 96, 64, 384, 150, decal: true),
                // 뒷벽은 맨 뒤(z 200), 벽에 붙는 것은 그 다음(z 50): 사람은 늘 이것들 앞에 그려진다
                P("in_wall_back", 256, 96, 128, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 384, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 640, 264, block: 100, z: 200),
                P("in_stairs", 64, 80, 48, 268, z: 50),
                P("in_bookshelf", 64, 80, 120, 268, z: 50), P("in_bookshelf", 64, 80, 186, 268, z: 50),
                P("in_board", 96, 64, 600, 280, z: 50),
                P("in_fireplace", 80, 80, 704, 268, z: 50),
                // 접수대 (마르그리트는 그 뒤에 선다). 뒤로 돌아 들어갈 틈이 없게 벽까지 막는다
                P("in_desk", 128, 64, 384, 226, block: 40),
                // 탁자와 의자, 화분
                P("in_table", 64, 48, 200, 110, block: 30), P("in_chair", 16, 24, 174, 102, block: 12), P("in_chair", 16, 24, 226, 102, block: 12),
                P("in_table", 64, 48, 580, 110, block: 30), P("in_chair", 16, 24, 554, 102, block: 12), P("in_chair", 16, 24, 606, 102, block: 12),
                P("in_plant", 16, 32, 24, 230, block: 12), P("in_plant", 16, 32, 744, 230, block: 12), P("in_plant", 16, 32, 24, 70, block: 12), P("in_plant", 16, 32, 744, 70, block: 12),
            },
            Lights =
            {
                L(704, 304, 80, "#FF9A4A", flicker: true),
                L(384, 190, 110, "#FFD9A0", flicker: true),
                L(430, 262, 30), L(338, 262, 30),
                L(190, 110, 26, "#FFE2B0"), L(590, 110, 26, "#FFE2B0"),
            },
        };

    }
}
