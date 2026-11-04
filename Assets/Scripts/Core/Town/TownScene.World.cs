namespace ChainKnights.Core.Town
{
    /// <summary>
    /// 브렌 마을 바깥과 실내 (2026-11-05 확장). 좌표는 도트. 바깥 1280×720, 실내 768×360.
    /// 배치를 바꾸면 Tools/ArtPipeline/preview_town.py로 먼저 본다.
    /// 세계 지도:  농가 길 ─ 성문 밖 들판 ─ 숲길 ─ 요정 숲 ─ 숲 깊은 곳
    ///                        │ (성문)        └ 옛 관문
    ///                      광장 ─ 길드 홀 · 여관 · 보급소 · 대장간 · 핍의 집
    /// </summary>
    public static partial class TownScenes
    {
        // ───────────────────────── 농가 길 (들판 서쪽) ─────────────────────────
        public static readonly TownScene Farm = new TownScene
        {
            BaseTile = "ground_meadow",
            Grounds =
            {
                Gs("ground_grass", 0, 580, 1280, 140, 12),
                Gs("ground_grass_flowers", 170, 130, 290, 160, 6),    // 밭 (왼쪽)
                Gs("ground_grass_flowers", 540, 100, 250, 140, 6),    // 밭 (오른쪽)
                // 고랑: 흙 띠
                G("ground_dirt", 190, 150, 250, 10), G("ground_dirt", 190, 182, 250, 10), G("ground_dirt", 190, 214, 250, 10), G("ground_dirt", 190, 246, 250, 10),
                G("ground_dirt", 560, 118, 210, 10), G("ground_dirt", 560, 150, 210, 10), G("ground_dirt", 560, 182, 210, 10), G("ground_dirt", 560, 214, 210, 10),
                Road("ground_dirt", 56, 1280, 330, 980, 340, 760, 300, 560, 320, 400, 380, 330, 430),
                Road("ground_dirt", 44, 900, 300, 905, 720),            // 언덕길로 올라가는 샛길
            },
            Props =
            {
                P("bld_house_a", HouseW, HouseH, 300, 470, block: HouseH),
                P("bld_house_c", HouseW, HouseH, 780, 500, block: HouseH),
                P("prop_well", 64, 64, 560, 440, block: 36),
                P("prop_barrel", 16, 24, 392, 478, block: 16), P("prop_barrel", 16, 24, 408, 478, block: 16), P("prop_crate", 16, 16, 420, 490, block: 12),
                P("prop_crate", 16, 16, 860, 506, block: 12), P("prop_crate", 16, 16, 876, 506, block: 12),
                // 밭 울타리
                P("prop_fence", 48, 24, 190, 292, block: 16), P("prop_fence", 48, 24, 238, 292, block: 16), P("prop_fence", 48, 24, 286, 292, block: 16), P("prop_fence", 48, 24, 334, 292, block: 16), P("prop_fence", 48, 24, 382, 292, block: 16), P("prop_fence", 48, 24, 430, 292, block: 16),
                P("prop_fence", 48, 24, 190, 120, block: 16), P("prop_fence", 48, 24, 238, 120, block: 16), P("prop_fence", 48, 24, 286, 120, block: 16), P("prop_fence", 48, 24, 334, 120, block: 16), P("prop_fence", 48, 24, 382, 120, block: 16), P("prop_fence", 48, 24, 430, 120, block: 16),
                P("prop_fence", 48, 24, 560, 242, block: 16), P("prop_fence", 48, 24, 608, 242, block: 16), P("prop_fence", 48, 24, 656, 242, block: 16), P("prop_fence", 48, 24, 704, 242, block: 16), P("prop_fence", 48, 24, 752, 242, block: 16),
                P("prop_fence", 48, 24, 560, 92, block: 16), P("prop_fence", 48, 24, 608, 92, block: 16), P("prop_fence", 48, 24, 656, 92, block: 16), P("prop_fence", 48, 24, 704, 92, block: 16), P("prop_fence", 48, 24, 752, 92, block: 16),
                P("prop_signpost", 24, 40, 1160, 360, block: 12),
                P("prop_lamppost", 16, 80, 640, 390, block: 8),
                // 가장자리 나무
                P("prop_tree_round", 96, 128, 100, 630, block: 24), P("prop_tree_round", 96, 128, 480, 650, block: 24), P("prop_tree_round", 96, 128, 1000, 660, block: 24), P("prop_tree_round", 96, 128, 1230, 600, block: 24),
                P("field_tree_tall", 128, 160, 40, 420, block: 24), P("field_tree_tall", 128, 160, 60, 40, block: 24), P("field_tree_tall", 128, 160, 1220, 120, block: 24), P("field_tree_tall", 128, 160, 1000, 0, block: 24),
                P("prop_tree_small", 64, 96, 80, 250, block: 16), P("prop_tree_small", 64, 96, 940, 300, block: 16),
                P("prop_bush", 32, 32, 520, 560, block: 20), P("prop_bush", 32, 32, 980, 400, block: 20), P("prop_bush", 32, 32, 1120, 480, block: 20), P("prop_bush", 32, 32, 150, 470, block: 20), P("prop_bush", 32, 32, 860, 60, block: 20),
                P("field_rock", 64, 48, 1120, 190, block: 40), P("field_rock", 64, 48, 180, 40, block: 40),
            },
            Blocks = { R(0, 0, 8, 720), R(0, 712, 880, 8), R(940, 712, 340, 8), R(0, 0, 1280, 8) },
            Lights = { L(640, 462, 48, flicker: true), L(265, 520, 30), L(335, 520, 30), L(745, 550, 30), L(815, 550, 30) },
        };

        // ───────────────────────── 숲길 (들판 동쪽) ─────────────────────────
        public static readonly TownScene ForestRoad = new TownScene
        {
            BaseTile = "ground_meadow",
            Grounds =
            {
                Gs("ground_grass", 200, 440, 300, 140, 12),
                Gs("ground_grass", 760, 120, 320, 160, 12),
                Road("ground_dirt", 60, 0, 300, 200, 320, 400, 380, 640, 360, 880, 420, 1100, 400, 1280, 380),
                Road("ground_dirt", 50, 640, 360, 640, 180, 640, 0),
            },
            Props =
            {
                P("prop_signpost", 24, 40, 690, 330, block: 12),
                P("field_rock", 64, 48, 300, 480, block: 40), P("field_rock", 64, 48, 900, 250, block: 40), P("field_rock", 64, 48, 1050, 560, block: 40), P("field_rock", 64, 48, 480, 200, block: 40),
                // 위 소나무 줄
                P("field_tree_tall", 128, 160, 60, 600, block: 24), P("field_tree_tall", 128, 160, 220, 640, block: 24), P("field_tree_tall", 128, 160, 380, 600, block: 24), P("field_tree_tall", 128, 160, 540, 650, block: 24),
                P("field_tree_tall", 128, 160, 700, 610, block: 24), P("field_tree_tall", 128, 160, 860, 650, block: 24), P("field_tree_tall", 128, 160, 1020, 600, block: 24), P("field_tree_tall", 128, 160, 1180, 640, block: 24),
                P("field_tree_tall", 128, 160, 140, 500, block: 24), P("field_tree_tall", 128, 160, 940, 520, block: 24),
                // 아래 소나무 줄 (가운데는 옛 관문으로 내려가는 길)
                P("field_tree_tall", 128, 160, 60, 0, block: 24), P("field_tree_tall", 128, 160, 220, 10, block: 24), P("field_tree_tall", 128, 160, 380, 0, block: 24), P("field_tree_tall", 128, 160, 500, 20, block: 24),
                P("field_tree_tall", 128, 160, 780, 20, block: 24), P("field_tree_tall", 128, 160, 900, 0, block: 24), P("field_tree_tall", 128, 160, 1060, 10, block: 24), P("field_tree_tall", 128, 160, 1200, 0, block: 24),
                // 양옆 (길 높이는 비운다)
                P("field_tree_tall", 128, 160, 30, 420, block: 24), P("field_tree_tall", 128, 160, 40, 140, block: 24),
                P("field_tree_tall", 128, 160, 1240, 500, block: 24), P("field_tree_tall", 128, 160, 1240, 160, block: 24),
                P("prop_tree_round", 96, 128, 300, 180, block: 24), P("prop_tree_round", 96, 128, 1000, 180, block: 24), P("prop_tree_round", 96, 128, 820, 500, block: 24),
                P("prop_tree_small", 64, 96, 520, 450, block: 16), P("prop_tree_small", 64, 96, 1160, 300, block: 16),
                P("prop_bush", 32, 32, 250, 380, block: 20), P("prop_bush", 32, 32, 760, 300, block: 20), P("prop_bush", 32, 32, 580, 250, block: 20), P("prop_bush", 32, 32, 1120, 450, block: 20), P("prop_bush", 32, 32, 420, 300, block: 20),
            },
            Blocks = { R(0, 712, 1280, 8) },
            Lights = { },
        };

        // ───────────────────────── 요정 숲 (재료 던전 입구) ─────────────────────────
        public static readonly TownScene FairyWood = new TownScene
        {
            BaseTile = "ground_grass_flowers",
            Grounds =
            {
                Gs("ground_meadow", 0, 560, 1280, 160, 14),
                Gs("ground_meadow", 0, 0, 1280, 120, 14),
                Gs("ground_grass", 460, 240, 360, 260, 16),            // 가운데 빈터
                Road("ground_dirt", 46, 0, 380, 240, 380, 420, 420, 560, 380),
            },
            Props =
            {
                // 던전 입구: 등 둘, 깃발 둘, 울타리 조각
                P("prop_lamppost", 16, 80, 580, 470, block: 8), P("prop_lamppost", 16, 80, 700, 470, block: 8),
                P("prop_banner_pole", 16, 80, 540, 500, block: 8), P("prop_banner_pole", 16, 80, 740, 500, block: 8),
                P("prop_fence", 48, 24, 480, 496, block: 16), P("prop_fence", 48, 24, 800, 496, block: 16),
                // 나무 고리
                P("prop_tree_round", 96, 128, 300, 600, block: 24), P("prop_tree_round", 96, 128, 500, 660, block: 24), P("prop_tree_round", 96, 128, 800, 640, block: 24), P("prop_tree_round", 96, 128, 1000, 600, block: 24),
                P("prop_tree_round", 96, 128, 1150, 520, block: 24), P("prop_tree_round", 96, 128, 1180, 160, block: 24), P("prop_tree_round", 96, 128, 1050, 60, block: 24), P("prop_tree_round", 96, 128, 820, 20, block: 24),
                P("prop_tree_round", 96, 128, 560, 40, block: 24), P("prop_tree_round", 96, 128, 320, 80, block: 24), P("prop_tree_round", 96, 128, 150, 180, block: 24), P("prop_tree_round", 96, 128, 120, 520, block: 24),
                P("prop_tree_round", 96, 128, 60, 640, block: 24), P("prop_tree_round", 96, 128, 1230, 660, block: 24), P("prop_tree_round", 96, 128, 1240, 20, block: 24),
                P("prop_tree_small", 64, 96, 420, 250, block: 16), P("prop_tree_small", 64, 96, 880, 260, block: 16), P("prop_tree_small", 64, 96, 220, 440, block: 16), P("prop_tree_small", 64, 96, 1000, 400, block: 16),
                P("prop_bush", 32, 32, 380, 520, block: 20), P("prop_bush", 32, 32, 900, 540, block: 20), P("prop_bush", 32, 32, 640, 150, block: 20), P("prop_bush", 32, 32, 260, 300, block: 20), P("prop_bush", 32, 32, 1080, 300, block: 20), P("prop_bush", 32, 32, 700, 240, block: 20),
                P("field_rock", 64, 48, 1120, 440, block: 40), P("field_rock", 64, 48, 200, 60, block: 40),
            },
            Blocks = { R(0, 712, 1280, 8), R(0, 0, 1280, 8) },
            Lights = { L(580, 542, 56, "#BFF0C8", flicker: true), L(700, 542, 56, "#BFF0C8", flicker: true), L(640, 180, 90, "#CFF5D0", flicker: true) },
        };

        // ───────────────────────── 숲 깊은 곳 (옛 제단) ─────────────────────────
        public static readonly TownScene DeepWood = new TownScene
        {
            BaseTile = "ground_meadow",
            Tint = "#141C2E", TintAlpha = 0.32f,
            Grounds =
            {
                Gs("ground_grass", 480, 260, 320, 220, 18),
                Road("ground_dirt", 40, 0, 330, 180, 340, 340, 300, 480, 340),
                Road("ground_dirt", 40, 800, 360, 1000, 370, 1280, 385),   // 요정 샘으로
            },
            Props =
            {
                P("decal_compass", 192, 112, 640, 320, decal: true),
                P("prop_banner_pole", 16, 80, 540, 300, block: 8), P("prop_banner_pole", 16, 80, 740, 300, block: 8), P("prop_banner_pole", 16, 80, 540, 430, block: 8), P("prop_banner_pole", 16, 80, 740, 430, block: 8),
                P("field_rock", 64, 48, 400, 460, block: 40), P("field_rock", 64, 48, 880, 220, block: 40), P("field_rock", 64, 48, 300, 200, block: 40), P("field_rock", 64, 48, 960, 480, block: 40),
                // 빽빽한 소나무
                P("field_tree_tall", 128, 160, 60, 600, block: 24), P("field_tree_tall", 128, 160, 200, 560, block: 24), P("field_tree_tall", 128, 160, 340, 620, block: 24), P("field_tree_tall", 128, 160, 480, 580, block: 24),
                P("field_tree_tall", 128, 160, 620, 640, block: 24), P("field_tree_tall", 128, 160, 760, 590, block: 24), P("field_tree_tall", 128, 160, 900, 630, block: 24), P("field_tree_tall", 128, 160, 1040, 570, block: 24), P("field_tree_tall", 128, 160, 1180, 620, block: 24),
                P("field_tree_tall", 128, 160, 60, 0, block: 24), P("field_tree_tall", 128, 160, 200, 30, block: 24), P("field_tree_tall", 128, 160, 340, 0, block: 24), P("field_tree_tall", 128, 160, 480, 40, block: 24),
                P("field_tree_tall", 128, 160, 620, 0, block: 24), P("field_tree_tall", 128, 160, 760, 30, block: 24), P("field_tree_tall", 128, 160, 900, 0, block: 24), P("field_tree_tall", 128, 160, 1040, 40, block: 24), P("field_tree_tall", 128, 160, 1180, 0, block: 24),
                P("field_tree_tall", 128, 160, 40, 460, block: 24), P("field_tree_tall", 128, 160, 50, 160, block: 24),
                P("field_tree_tall", 128, 160, 1240, 480, block: 24), P("field_tree_tall", 128, 160, 1240, 150, block: 24),
                P("field_tree_tall", 128, 160, 250, 420, block: 24), P("field_tree_tall", 128, 160, 900, 440, block: 24), P("field_tree_tall", 128, 160, 1020, 120, block: 24), P("field_tree_tall", 128, 160, 240, 120, block: 24),
                P("prop_bush", 32, 32, 420, 220, block: 20), P("prop_bush", 32, 32, 860, 500, block: 20), P("prop_bush", 32, 32, 640, 520, block: 20), P("prop_bush", 32, 32, 150, 300, block: 20),
            },
            Blocks = { R(0, 712, 1280, 8), R(0, 0, 1280, 8), R(1272, 0, 8, 350), R(1272, 420, 8, 300) },
            Lights = { L(640, 376, 120, "#9FB8FF", flicker: true), L(540, 372, 30, "#9FB8FF"), L(740, 372, 30, "#9FB8FF") },
        };

        // ───────────────────────── 옛 관문 (기사 보어스) ─────────────────────────
        public static readonly TownScene OldGate = new TownScene
        {
            BaseTile = "ground_meadow",
            Tint = "#2A1E2E", TintAlpha = 0.24f,
            Grounds =
            {
                Gs("ground_dirt", 280, 180, 720, 400, 22),
                Gs("ground_cobble", 540, 420, 200, 150, 10),            // 관문 앞 옛 포장
                Road("ground_cobble", 40, 350, 720, 350, 600, 420, 520, 560, 480),   // 숲길에서 내려온 옛 길
                Gs("ground_cobble", 760, 230, 120, 80, 12), Gs("ground_cobble", 320, 240, 90, 70, 12),   // 무너진 포장 조각
            },
            Props =
            {
                // 무너진 성벽: 왼쪽 네 조각, 빈 틈, 관문, 오른쪽 세 조각, 그 뒤는 무너져 바위만
                P("prop_wall_plain", 256, 88, 160, 520, block: 88, z: 1),
                P("prop_wall_plain", 192, 88, 896, 520, block: 88, z: 1),
                P("bld_gate", GateW, GateH, 640, 520),
                P("field_rock", 64, 48, 1060, 540, block: 40), P("field_rock", 64, 48, 1130, 500, block: 40), P("field_rock", 64, 48, 1200, 560, block: 40), P("field_rock", 64, 48, 380, 560, block: 40),
                P("prop_banner_pole", 16, 80, 560, 470, block: 8), P("prop_banner_pole", 16, 80, 720, 470, block: 8),
                P("field_rock", 64, 48, 260, 300, block: 40), P("field_rock", 64, 48, 1020, 260, block: 40), P("field_rock", 64, 48, 460, 140, block: 40), P("field_rock", 64, 48, 860, 120, block: 40), P("field_rock", 64, 48, 640, 200, block: 40),
                P("prop_fence", 48, 24, 150, 420, block: 16), P("prop_fence", 48, 24, 1100, 400, block: 16),
                // 토벌대 야영: 울타리, 상자, 통, 깃발
                P("prop_fence", 48, 24, 420, 250, block: 16), P("prop_fence", 48, 24, 468, 250, block: 16), P("prop_fence", 48, 24, 516, 250, block: 16),
                P("prop_crate", 16, 16, 440, 290, block: 12), P("prop_crate", 16, 16, 456, 290, block: 12), P("prop_crate", 16, 16, 448, 306, block: 12),
                P("prop_barrel", 16, 24, 500, 300, block: 16), P("prop_barrel", 16, 24, 516, 300, block: 16),
                P("prop_banner_pole", 16, 80, 400, 300, block: 8),
                P("prop_lamppost", 16, 80, 560, 300, block: 8),
                P("field_rock", 64, 48, 820, 380, block: 40), P("field_rock", 64, 48, 940, 300, block: 40), P("field_rock", 64, 48, 700, 320, block: 40),
                P("prop_bush", 32, 32, 640, 420, block: 20), P("prop_bush", 32, 32, 880, 480, block: 20), P("prop_bush", 32, 32, 350, 360, block: 20),
                // 바깥 숲
                P("field_tree_tall", 128, 160, 60, 0, block: 24), P("field_tree_tall", 128, 160, 220, 20, block: 24), P("field_tree_tall", 128, 160, 380, 0, block: 24), P("field_tree_tall", 128, 160, 540, 30, block: 24),
                P("field_tree_tall", 128, 160, 740, 0, block: 24), P("field_tree_tall", 128, 160, 900, 20, block: 24), P("field_tree_tall", 128, 160, 1060, 0, block: 24), P("field_tree_tall", 128, 160, 1200, 30, block: 24),
                P("field_tree_tall", 128, 160, 40, 200, block: 24), P("field_tree_tall", 128, 160, 50, 380, block: 24), P("field_tree_tall", 128, 160, 1240, 200, block: 24), P("field_tree_tall", 128, 160, 1230, 380, block: 24),
                P("prop_tree_small", 64, 96, 180, 560, block: 16), P("prop_tree_small", 64, 96, 1150, 640, block: 16),
                P("prop_bush", 32, 32, 300, 460, block: 20), P("prop_bush", 32, 32, 980, 440, block: 20), P("prop_bush", 32, 32, 760, 160, block: 20), P("prop_bush", 32, 32, 520, 320, block: 20),
            },
            Blocks = { R(512, 520, 96, 200), R(672, 520, 96, 200), R(0, 0, 1280, 8), R(0, 0, 8, 720), R(1272, 0, 8, 720), R(1024, 600, 256, 120) },
            Lights = { L(600, 598, 40, "#FF9A4A", flicker: true), L(680, 598, 40, "#FF9A4A", flicker: true), L(560, 372, 48, flicker: true) },
        };

        // ───────────────────────── 실내: 여관 ─────────────────────────
        public static readonly TownScene Inn = new TownScene
        {
            W = 768, H = 360, Tint = "#2A1E14", TintAlpha = 0.16f,
            BaseTile = "in_floor_wood",
            Grounds = { G("in_floor_stone", 0, 0, 768, 48) },
            Props =
            {
                P("in_carpet", 96, 64, 384, 120, decal: true),
                P("in_wall_back", 256, 96, 128, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 384, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 640, 264, block: 100, z: 200),
                P("in_stairs", 64, 80, 48, 268, z: 50),
                P("in_bookshelf", 64, 80, 330, 268, z: 50),
                P("in_fireplace", 80, 80, 704, 268, z: 50),
                P("in_desk", 128, 64, 200, 226, block: 40),                 // 주인 카운터
                P("in_table", 64, 48, 460, 170, block: 30), P("in_chair", 16, 24, 434, 162, block: 12), P("in_chair", 16, 24, 486, 162, block: 12),
                P("in_table", 64, 48, 620, 150, block: 30), P("in_chair", 16, 24, 594, 142, block: 12), P("in_chair", 16, 24, 646, 142, block: 12),
                P("in_table", 64, 48, 540, 60, block: 30), P("in_chair", 16, 24, 514, 52, block: 12), P("in_chair", 16, 24, 566, 52, block: 12),
                P("prop_barrel", 16, 24, 276, 236, block: 16), P("prop_barrel", 16, 24, 292, 236, block: 16),
                P("in_plant", 16, 32, 24, 90, block: 12), P("in_plant", 16, 32, 744, 90, block: 12),
            },
            Lights = { L(704, 304, 80, "#FF9A4A", flicker: true), L(460, 170, 26, "#FFE2B0"), L(620, 150, 26, "#FFE2B0"), L(540, 60, 26, "#FFE2B0"), L(200, 262, 40, "#FFD9A0") },
        };

        // ───────────────────────── 실내: 보급소 ─────────────────────────
        public static readonly TownScene Supply = new TownScene
        {
            W = 768, H = 360, Tint = "#1E2230", TintAlpha = 0.14f,
            BaseTile = "in_floor_stone",
            Grounds = { G("in_floor_wood", 96, 56, 576, 200) },
            Props =
            {
                P("in_carpet", 96, 64, 384, 130, decal: true),
                P("in_wall_back", 256, 96, 128, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 384, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 640, 264, block: 100, z: 200),
                P("in_bookshelf", 64, 80, 100, 268, z: 50), P("in_bookshelf", 64, 80, 166, 268, z: 50), P("in_bookshelf", 64, 80, 600, 268, z: 50), P("in_bookshelf", 64, 80, 666, 268, z: 50),
                P("in_desk", 128, 64, 384, 226, block: 40),
                P("prop_crate", 16, 16, 640, 170, block: 12), P("prop_crate", 16, 16, 656, 170, block: 12), P("prop_crate", 16, 16, 648, 186, block: 12), P("prop_barrel", 16, 24, 700, 160, block: 16), P("prop_barrel", 16, 24, 716, 160, block: 16),
                P("prop_crate", 16, 16, 90, 150, block: 12), P("prop_barrel", 16, 24, 110, 150, block: 16),
                P("in_table", 64, 48, 200, 120, block: 30),
                P("in_plant", 16, 32, 24, 260, block: 12), P("in_plant", 16, 32, 744, 100, block: 12),
            },
            Lights = { L(384, 262, 60, "#FFD9A0", flicker: true), L(140, 320, 28, "#FFE2B0"), L(630, 320, 28, "#FFE2B0") },
        };

        // ───────────────────────── 실내: 대장간 ─────────────────────────
        public static readonly TownScene Smithy = new TownScene
        {
            W = 768, H = 360, Tint = "#2E1A12", TintAlpha = 0.2f,
            BaseTile = "in_floor_stone",
            Grounds = { },
            Props =
            {
                P("in_wall_back", 256, 96, 128, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 384, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 640, 264, block: 100, z: 200),
                P("in_fireplace", 80, 80, 600, 268, z: 50),                 // 화덕
                P("in_fireplace", 80, 80, 690, 268, z: 50),
                P("in_bookshelf", 64, 80, 120, 268, z: 50),                 // 공구 선반
                P("in_desk", 128, 64, 384, 226, block: 40),                 // 작업대
                P("prop_barrel", 16, 24, 230, 230, block: 16), P("prop_barrel", 16, 24, 246, 230, block: 16), P("prop_barrel", 16, 24, 238, 206, block: 16),
                P("prop_crate", 16, 16, 560, 150, block: 12), P("prop_crate", 16, 16, 576, 150, block: 12),
                P("in_table", 64, 48, 180, 120, block: 30), P("in_chair", 16, 24, 154, 112, block: 12),
                P("field_rock", 64, 48, 660, 120, block: 40),              // 숫돌
            },
            Lights = { L(600, 304, 110, "#FF8A3A", flicker: true), L(690, 304, 110, "#FF8A3A", flicker: true), L(384, 262, 40, "#FFD9A0") },
        };

        // ───────────────────────── 실내: 핍의 집 ─────────────────────────
        public static readonly TownScene PipHouse = new TownScene
        {
            W = 768, H = 360, Tint = "#2A1E14", TintAlpha = 0.16f,
            BaseTile = "in_floor_wood",
            Grounds = { G("in_floor_stone", 0, 0, 768, 40) },
            Props =
            {
                P("in_carpet", 96, 64, 384, 140, decal: true),
                P("in_wall_back", 256, 96, 128, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 384, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 640, 264, block: 100, z: 200),
                P("in_bookshelf", 64, 80, 600, 268, z: 50),
                P("in_fireplace", 80, 80, 120, 268, z: 50),
                P("in_table", 64, 48, 384, 200, block: 30), P("in_chair", 16, 24, 358, 192, block: 12), P("in_chair", 16, 24, 410, 192, block: 12),
                P("in_chair", 16, 24, 700, 240, block: 12),
                P("in_bookshelf", 64, 80, 520, 268, z: 50),
                P("in_carpet", 96, 64, 640, 70, decal: true),
                P("prop_crate", 16, 16, 60, 120, block: 12), P("prop_crate", 16, 16, 76, 120, block: 12), P("prop_barrel", 16, 24, 700, 120, block: 16),
                P("in_plant", 16, 32, 24, 230, block: 12), P("in_plant", 16, 32, 744, 100, block: 12),
            },
            Lights = { L(120, 304, 70, "#FF9A4A", flicker: true), L(384, 200, 26, "#FFE2B0") },
        };
    }
}
