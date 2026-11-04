namespace ChainKnights.Core.Town
{
    /// <summary>
    /// 세계 확장 2 (2026-11-05 밤). 좌표는 도트, 원점 왼쪽 아래. 바깥 1280×720, 뒷골목 1280×480, 실내 768×360.
    /// 배치를 바꾸면 Tools/ArtPipeline/preview_town.py로 먼저 본다.
    ///   언덕길                                   요정 샘
    ///     │                                        │
    ///   농가 길 ─ 성문 밖 들판 ─ 숲길 ─ 요정 숲 ─ 숲 깊은 곳
    ///              │ (성문)      └ 옛 관문 ─(관문 통과)─ 산길 ─ 옛 성터 ─ 제단 고원 (레이드)
    ///   뒷골목 ─ 광장 ─ 길드 홀 · 여관 · 보급소 · 대장간 · 핍의 집
    ///     ├ 올가의 집
    ///     └ 할리 창고
    /// </summary>
    public static partial class TownScenes
    {
        // ───────────────────────── 산길 (옛 관문 너머, 아래서 위로 오른다) ─────────────────────────
        public static readonly TownScene MountainPass = new TownScene
        {
            BaseTile = "ground_dirt",
            Tint = "#1E2638", TintAlpha = 0.26f,
            Grounds =
            {
                Gs("ground_meadow", 0, 420, 420, 300, 18),
                Gs("ground_meadow", 860, 380, 420, 340, 18),
                Gs("ground_grass", 80, 60, 300, 200, 14),
                Gs("ground_grass", 980, 40, 260, 220, 14),
                Road("ground_cobble", 44, 640, 0, 620, 160, 700, 300, 600, 460, 660, 600, 640, 720),   // 옛 포장길, 갈지자
            },
            Props =
            {
                // 은둔자 오두막 (왼쪽 비탈)
                P("bld_house_c", HouseW, HouseH, 300, 400, block: HouseH),
                P("prop_crate", 16, 16, 380, 392, block: 12), P("prop_crate", 16, 16, 396, 392, block: 12), P("prop_barrel", 16, 24, 220, 392, block: 16),
                P("prop_signpost", 24, 40, 580, 70, block: 12),
                P("prop_lamppost", 16, 80, 690, 330, block: 8),
                P("field_golem_statue", 64, 96, 740, 470, block: 24),                    // 옛 길 표석
                // 오른쪽 벼랑 난간
                P("prop_wall_low", 64, 24, 900, 360, block: 16), P("prop_wall_low", 64, 24, 964, 360, block: 16), P("prop_wall_low", 64, 24, 1028, 360, block: 16), P("prop_wall_low", 64, 24, 1092, 360, block: 16), P("prop_wall_low", 64, 24, 1156, 360, block: 16), P("prop_wall_low", 64, 24, 1220, 360, block: 16),
                // 바위
                P("field_rock", 64, 48, 520, 120, block: 40), P("field_rock", 64, 48, 760, 110, block: 40), P("field_rock", 64, 48, 540, 260, block: 40), P("field_rock", 64, 48, 800, 250, block: 40),
                P("field_rock", 64, 48, 480, 380, block: 40), P("field_rock", 64, 48, 820, 420, block: 40), P("field_rock", 64, 48, 520, 540, block: 40), P("field_rock", 64, 48, 780, 560, block: 40),
                P("field_rock", 64, 48, 560, 660, block: 40), P("field_rock", 64, 48, 740, 680, block: 40), P("field_rock", 64, 48, 1000, 480, block: 40), P("field_rock", 64, 48, 160, 580, block: 40),
                // 드문 소나무
                P("field_tree_tall", 128, 160, 80, 640, block: 24), P("field_tree_tall", 128, 160, 200, 600, block: 24), P("field_tree_tall", 128, 160, 1120, 620, block: 24), P("field_tree_tall", 128, 160, 1230, 560, block: 24),
                P("field_tree_tall", 128, 160, 60, 300, block: 24), P("field_tree_tall", 128, 160, 1240, 300, block: 24), P("field_tree_tall", 128, 160, 120, 140, block: 24), P("field_tree_tall", 128, 160, 1160, 120, block: 24),
                P("prop_tree_small", 64, 96, 420, 620, block: 16), P("prop_tree_small", 64, 96, 900, 520, block: 16),
                P("prop_banner_pole", 16, 80, 570, 640, block: 8), P("prop_banner_pole", 16, 80, 710, 640, block: 8),
                P("prop_bush", 32, 32, 400, 300, block: 20), P("prop_bush", 32, 32, 900, 300, block: 20), P("prop_bush", 32, 32, 1000, 600, block: 20), P("prop_bush", 32, 32, 300, 620, block: 20), P("prop_bush", 32, 32, 860, 80, block: 20),
            },
            Blocks = { R(0, 0, 600, 8), R(680, 0, 600, 8), R(0, 712, 580, 8), R(700, 712, 580, 8), R(0, 0, 8, 720), R(1272, 0, 8, 720) },
            Lights = { L(690, 402, 48, flicker: true), L(265, 450, 30), L(335, 450, 30), L(740, 540, 36, "#9FB8FF") },
        };

        // ───────────────────────── 옛 성터 (산길 위, 옛 길드 터) ─────────────────────────
        public static readonly TownScene Ruins = new TownScene
        {
            BaseTile = "ground_dirt",
            Tint = "#2A2238", TintAlpha = 0.28f,
            Grounds =
            {
                Gs("ground_cobble", 300, 200, 680, 360, 24),            // 무너진 안뜰 포장
                Gs("ground_meadow", 0, 560, 1280, 160, 16),
                Gs("ground_grass", 0, 0, 260, 200, 14), Gs("ground_grass", 1000, 0, 280, 220, 14),
                Road("ground_cobble", 44, 640, 0, 640, 200),
                Road("ground_cobble", 40, 640, 560, 640, 720),
            },
            Props =
            {
                P("decal_compass", 192, 112, 640, 330, decal: true),
                // 무너진 성벽 (위). 가운데는 제단 고원으로 오르는 틈
                P("prop_wall_plain", 192, 88, 160, 560, block: 88, z: 1), P("prop_wall_plain", 128, 88, 420, 560, block: 88, z: 1),
                P("prop_wall_plain", 128, 88, 860, 560, block: 88, z: 1), P("prop_wall_plain", 192, 88, 1120, 560, block: 88, z: 1),
                // 홀로 선 기둥
                P("prop_wall_plain", 64, 88, 300, 240, block: 88), P("prop_wall_plain", 64, 88, 980, 240, block: 88), P("prop_wall_plain", 64, 88, 300, 480, block: 88), P("prop_wall_plain", 64, 88, 980, 480, block: 88),
                P("field_golem_statue", 64, 96, 520, 470, block: 24), P("field_golem_statue", 64, 96, 760, 470, block: 24),
                // 학자의 야영
                P("prop_bench", 48, 32, 360, 290, block: 16), P("prop_crate", 16, 16, 420, 300, block: 12), P("prop_crate", 16, 16, 436, 300, block: 12), P("prop_barrel", 16, 24, 400, 316, block: 16),
                P("prop_lamppost", 16, 80, 330, 330, block: 8), P("prop_banner_pole", 16, 80, 460, 330, block: 8),
                // 바위
                P("field_rock", 64, 48, 160, 120, block: 40), P("field_rock", 64, 48, 1100, 140, block: 40), P("field_rock", 64, 48, 240, 400, block: 40), P("field_rock", 64, 48, 1040, 380, block: 40),
                P("field_rock", 64, 48, 100, 500, block: 40), P("field_rock", 64, 48, 1180, 480, block: 40), P("field_rock", 64, 48, 520, 580, block: 40), P("field_rock", 64, 48, 760, 580, block: 40),
                // 위 소나무, 아래 모퉁이 나무
                P("field_tree_tall", 128, 160, 60, 640, block: 24), P("field_tree_tall", 128, 160, 200, 680, block: 24), P("field_tree_tall", 128, 160, 340, 640, block: 24),
                P("field_tree_tall", 128, 160, 940, 660, block: 24), P("field_tree_tall", 128, 160, 1080, 640, block: 24), P("field_tree_tall", 128, 160, 1220, 680, block: 24),
                P("prop_tree_round", 96, 128, 120, 40, block: 24), P("prop_tree_round", 96, 128, 1160, 60, block: 24),
                P("prop_bush", 32, 32, 260, 180, block: 20), P("prop_bush", 32, 32, 1020, 200, block: 20), P("prop_bush", 32, 32, 580, 610, block: 20), P("prop_bush", 32, 32, 720, 610, block: 20),
            },
            Blocks = { R(0, 0, 600, 8), R(680, 0, 600, 8), R(0, 712, 580, 8), R(700, 712, 580, 8), R(0, 0, 8, 720), R(1272, 0, 8, 720) },
            Lights = { L(330, 402, 48, flicker: true), L(520, 500, 40, "#9FB8FF"), L(760, 500, 40, "#9FB8FF"), L(640, 386, 70, "#9FB8FF", flicker: true) },
        };

        // ───────────────────────── 제단 고원 (산 꼭대기, 레이드 입구) ─────────────────────────
        public static readonly TownScene Summit = new TownScene
        {
            BaseTile = "ground_meadow",
            Tint = "#1C2C44", TintAlpha = 0.3f,
            Grounds =
            {
                Gs("ground_grass_flowers", 380, 220, 520, 320, 20),
                Gs("ground_cobble", 500, 280, 280, 200, 12),            // 제단 바닥
                Road("ground_cobble", 40, 640, 0, 640, 290),
                Gs("ground_grass", 0, 0, 300, 260, 16), Gs("ground_grass", 980, 0, 300, 260, 16),
            },
            Props =
            {
                P("decal_compass", 192, 112, 640, 330, decal: true),
                P("field_golem_statue", 64, 96, 520, 420, block: 24), P("field_golem_statue", 64, 96, 760, 420, block: 24),
                P("field_golem_statue", 64, 96, 500, 250, block: 24), P("field_golem_statue", 64, 96, 780, 250, block: 24),
                P("prop_banner_pole", 16, 80, 560, 470, block: 8), P("prop_banner_pole", 16, 80, 720, 470, block: 8),
                // 전망 난간과 벤치 (위)
                P("prop_wall_low", 64, 24, 400, 600, block: 16), P("prop_wall_low", 64, 24, 464, 600, block: 16), P("prop_wall_low", 64, 24, 528, 600, block: 16), P("prop_wall_low", 64, 24, 592, 600, block: 16),
                P("prop_wall_low", 64, 24, 656, 600, block: 16), P("prop_wall_low", 64, 24, 720, 600, block: 16), P("prop_wall_low", 64, 24, 784, 600, block: 16), P("prop_wall_low", 64, 24, 848, 600, block: 16),
                P("prop_bench", 48, 32, 640, 580, block: 16),
                // 벼랑 바위
                P("field_rock", 64, 48, 200, 640, block: 40), P("field_rock", 64, 48, 360, 680, block: 40), P("field_rock", 64, 48, 520, 660, block: 40), P("field_rock", 64, 48, 760, 660, block: 40),
                P("field_rock", 64, 48, 920, 680, block: 40), P("field_rock", 64, 48, 1080, 640, block: 40), P("field_rock", 64, 48, 1200, 600, block: 40),
                P("field_rock", 64, 48, 80, 420, block: 40), P("field_rock", 64, 48, 1200, 420, block: 40), P("field_rock", 64, 48, 120, 200, block: 40), P("field_rock", 64, 48, 1160, 200, block: 40),
                P("field_tree_tall", 128, 160, 60, 680, block: 24), P("field_tree_tall", 128, 160, 1220, 690, block: 24), P("field_tree_tall", 128, 160, 40, 60, block: 24), P("field_tree_tall", 128, 160, 1240, 40, block: 24),
                P("prop_tree_small", 64, 96, 300, 560, block: 16), P("prop_tree_small", 64, 96, 980, 560, block: 16),
                P("prop_bush", 32, 32, 420, 180, block: 20), P("prop_bush", 32, 32, 860, 180, block: 20), P("prop_bush", 32, 32, 300, 380, block: 20), P("prop_bush", 32, 32, 980, 380, block: 20),
            },
            Blocks = { R(0, 0, 600, 8), R(680, 0, 600, 8), R(0, 712, 1280, 8), R(0, 0, 8, 720), R(1272, 0, 8, 720) },
            Lights = { L(640, 386, 130, "#BFF0C8", flicker: true), L(520, 450, 36, "#9FB8FF"), L(760, 450, 36, "#9FB8FF"), L(500, 280, 36, "#9FB8FF"), L(780, 280, 36, "#9FB8FF") },
        };

        // ───────────────────────── 뒷골목 (광장 오른쪽, 좁고 길다) ─────────────────────────
        public static readonly TownScene Alley = new TownScene
        {
            W = 1280, H = 480,
            BaseTile = "ground_cobble",
            Tint = "#1A1E2C", TintAlpha = 0.3f,
            Grounds =
            {
                Gs("ground_grass", 1100, 300, 180, 180, 10),
                Gs("ground_grass", 700, 30, 160, 70, 8), Gs("ground_grass", 300, 40, 120, 60, 8),
            },
            Props =
            {
                // 뒷담 (위) · 낮은 담 (아래)
                P("prop_wall_town", 176, 88, 88, 392, block: 88, z: 1), P("prop_wall_town", 176, 88, 264, 392, block: 88, z: 1), P("prop_wall_town", 176, 88, 440, 392, block: 88, z: 1), P("prop_wall_town", 176, 88, 616, 392, block: 88, z: 1),
                P("prop_wall_town", 176, 88, 792, 392, block: 88, z: 1), P("prop_wall_town", 176, 88, 968, 392, block: 88, z: 1), P("prop_wall_town", 176, 88, 1144, 392, block: 88, z: 1),
                P("prop_wall_low", 64, 24, 32, 0, block: 24), P("prop_wall_low", 64, 24, 96, 0, block: 24), P("prop_wall_low", 64, 24, 160, 0, block: 24), P("prop_wall_low", 64, 24, 224, 0, block: 24), P("prop_wall_low", 64, 24, 288, 0, block: 24),
                P("prop_wall_low", 64, 24, 352, 0, block: 24), P("prop_wall_low", 64, 24, 416, 0, block: 24), P("prop_wall_low", 64, 24, 480, 0, block: 24), P("prop_wall_low", 64, 24, 544, 0, block: 24), P("prop_wall_low", 64, 24, 608, 0, block: 24),
                P("prop_wall_low", 64, 24, 672, 0, block: 24), P("prop_wall_low", 64, 24, 736, 0, block: 24), P("prop_wall_low", 64, 24, 800, 0, block: 24), P("prop_wall_low", 64, 24, 864, 0, block: 24), P("prop_wall_low", 64, 24, 928, 0, block: 24),
                P("prop_wall_low", 64, 24, 992, 0, block: 24), P("prop_wall_low", 64, 24, 1056, 0, block: 24), P("prop_wall_low", 64, 24, 1120, 0, block: 24), P("prop_wall_low", 64, 24, 1184, 0, block: 24), P("prop_wall_low", 64, 24, 1248, 0, block: 24),
                // 올가의 집 · 할리 창고
                P("bld_house_a", HouseW, HouseH, 330, 300, block: HouseH),
                P("bld_supply", SupplyW, SupplyH, 880, 300, block: SupplyH),
                P("prop_flowerpot", 16, 24, 270, 296, block: 12), P("prop_flowerpot", 16, 24, 390, 296, block: 12),
                // 상자 · 통
                P("prop_crate", 16, 16, 180, 120, block: 12), P("prop_crate", 16, 16, 196, 120, block: 12), P("prop_crate", 16, 16, 188, 136, block: 12),
                P("prop_crate", 16, 16, 520, 80, block: 12), P("prop_crate", 16, 16, 536, 80, block: 12), P("prop_barrel", 16, 24, 560, 70, block: 16),
                P("prop_crate", 16, 16, 1000, 240, block: 12), P("prop_crate", 16, 16, 1016, 240, block: 12), P("prop_crate", 16, 16, 1030, 256, block: 12),
                P("prop_barrel", 16, 24, 60, 300, block: 16), P("prop_barrel", 16, 24, 76, 300, block: 16),
                P("prop_bench", 48, 32, 440, 120, block: 16), P("prop_bench", 48, 32, 760, 240, block: 16),
                P("prop_lamppost", 16, 80, 620, 250, block: 8), P("prop_lamppost", 16, 80, 1150, 150, block: 8),
                P("prop_crate", 16, 16, 800, 296, block: 12), P("prop_crate", 16, 16, 816, 296, block: 12), P("prop_barrel", 16, 24, 960, 296, block: 16), P("prop_barrel", 16, 24, 976, 296, block: 16),
                P("prop_flowerpot", 16, 24, 340, 30, block: 12), P("prop_flowerpot", 16, 24, 700, 30, block: 12), P("prop_bush", 32, 32, 880, 40, block: 20), P("prop_bush", 32, 32, 120, 40, block: 20),
                P("prop_signpost", 24, 40, 100, 220, block: 12),
                P("prop_tree_small", 64, 96, 1180, 350, block: 16), P("prop_bush", 32, 32, 1120, 320, block: 20), P("prop_bush", 32, 32, 1230, 300, block: 20),
            },
            Blocks = { R(0, 0, 8, 200), R(0, 300, 8, 180), R(1272, 0, 8, 480) },
            Lights = { L(620, 322, 48, flicker: true), L(1150, 222, 48, flicker: true), L(295, 352, 30), L(365, 352, 30), L(840, 352, 30), L(920, 352, 30) },
        };

        // ───────────────────────── 올가의 집 (뒷골목) ─────────────────────────
        public static readonly TownScene OlgaHouse = new TownScene
        {
            W = 768, H = 360, Tint = "#2A1E14", TintAlpha = 0.16f,
            BaseTile = "in_floor_wood",
            Grounds = { G("in_floor_stone", 0, 0, 768, 40) },
            Props =
            {
                P("in_carpet", 96, 64, 384, 150, decal: true),
                P("in_wall_back", 256, 96, 128, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 384, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 640, 264, block: 100, z: 200),
                P("in_fireplace", 80, 80, 120, 268, z: 50),
                P("in_bookshelf", 64, 80, 560, 268, z: 50), P("in_bookshelf", 64, 80, 624, 268, z: 50),
                P("in_table", 64, 48, 384, 190, block: 30), P("in_chair", 16, 24, 358, 182, block: 12), P("in_chair", 16, 24, 410, 182, block: 12),
                P("in_chair", 16, 24, 200, 250, block: 12),
                P("in_plant", 16, 32, 24, 230, block: 12), P("in_plant", 16, 32, 744, 230, block: 12),
                P("prop_barrel", 16, 24, 700, 100, block: 16), P("prop_crate", 16, 16, 60, 120, block: 12),
            },
            Lights = { L(120, 304, 70, "#FF9A4A", flicker: true), L(384, 190, 26, "#FFE2B0") },
        };

        // ───────────────────────── 할리 창고 (뒷골목) ─────────────────────────
        public static readonly TownScene Storehouse = new TownScene
        {
            W = 768, H = 360, Tint = "#1E1A14", TintAlpha = 0.22f,
            BaseTile = "in_floor_stone",
            Props =
            {
                P("in_wall_back", 256, 96, 128, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 384, 264, block: 100, z: 200), P("in_wall_back", 256, 96, 640, 264, block: 100, z: 200),
                P("in_board", 96, 64, 384, 272, z: 50),
                P("in_desk", 128, 64, 480, 226, block: 40),                 // 장부 책상
                // 상자 더미
                P("prop_crate", 16, 16, 100, 230, block: 12), P("prop_crate", 16, 16, 116, 230, block: 12), P("prop_crate", 16, 16, 132, 230, block: 12), P("prop_crate", 16, 16, 108, 246, block: 12), P("prop_crate", 16, 16, 124, 246, block: 12), P("prop_crate", 16, 16, 116, 262, block: 12),
                P("prop_crate", 16, 16, 640, 230, block: 12), P("prop_crate", 16, 16, 656, 230, block: 12), P("prop_crate", 16, 16, 672, 230, block: 12), P("prop_crate", 16, 16, 648, 246, block: 12), P("prop_crate", 16, 16, 664, 246, block: 12),
                P("prop_barrel", 16, 24, 300, 236, block: 16), P("prop_barrel", 16, 24, 316, 236, block: 16), P("prop_barrel", 16, 24, 332, 236, block: 16),
                P("prop_crate", 16, 16, 200, 90, block: 12), P("prop_crate", 16, 16, 216, 90, block: 12), P("prop_barrel", 16, 24, 700, 80, block: 16), P("prop_barrel", 16, 24, 716, 80, block: 16),
                P("prop_crate", 16, 16, 60, 150, block: 12),
            },
            Lights = { L(480, 262, 40, "#FFD9A0"), L(200, 300, 50, "#FFD9A0") },
        };

        // ───────────────────────── 언덕길 (농가 길 북쪽, 언덕 위 나무) ─────────────────────────
        public static readonly TownScene Hill = new TownScene
        {
            BaseTile = "ground_meadow",
            Grounds =
            {
                Gs("ground_grass_flowers", 300, 380, 400, 220, 18),
                Gs("ground_grass_flowers", 800, 120, 300, 200, 16),
                Gs("ground_grass", 0, 600, 1280, 120, 14),
                Gs("ground_cobble", 540, 520, 200, 120, 10),            // 언덕 위 쉼터
                Road("ground_dirt", 46, 900, 0, 880, 160, 760, 300, 640, 420, 640, 520),
            },
            Props =
            {
                // 언덕 위 나무와 벤치, 난간
                P("prop_tree_round", 96, 128, 640, 600, block: 24),
                P("prop_bench", 48, 32, 580, 540, block: 16), P("prop_bench", 48, 32, 700, 540, block: 16),
                P("prop_wall_low", 64, 24, 448, 500, block: 16), P("prop_wall_low", 64, 24, 512, 500, block: 16), P("prop_wall_low", 64, 24, 768, 500, block: 16), P("prop_wall_low", 64, 24, 832, 500, block: 16),
                // 사냥꾼 야영 (오른쪽)
                P("prop_fence", 48, 24, 1000, 300, block: 16), P("prop_fence", 48, 24, 1048, 300, block: 16),
                P("prop_crate", 16, 16, 1030, 330, block: 12), P("prop_crate", 16, 16, 1046, 330, block: 12), P("prop_barrel", 16, 24, 1070, 340, block: 16), P("prop_banner_pole", 16, 80, 990, 340, block: 8),
                P("prop_signpost", 24, 40, 860, 60, block: 12),
                P("prop_lamppost", 16, 80, 940, 80, block: 8),
                // 바위
                P("field_rock", 64, 48, 200, 200, block: 40), P("field_rock", 64, 48, 1150, 500, block: 40), P("field_rock", 64, 48, 400, 80, block: 40), P("field_rock", 64, 48, 1100, 60, block: 40), P("field_rock", 64, 48, 160, 520, block: 40),
                // 나무
                P("field_tree_tall", 128, 160, 80, 680, block: 24), P("field_tree_tall", 128, 160, 260, 640, block: 24), P("field_tree_tall", 128, 160, 1020, 660, block: 24), P("field_tree_tall", 128, 160, 1200, 640, block: 24),
                P("field_tree_tall", 128, 160, 60, 100, block: 24), P("field_tree_tall", 128, 160, 1240, 160, block: 24),
                P("prop_tree_round", 96, 128, 240, 420, block: 24), P("prop_tree_round", 96, 128, 1120, 380, block: 24), P("prop_tree_round", 96, 128, 420, 180, block: 24),
                P("prop_tree_small", 64, 96, 820, 600, block: 16), P("prop_tree_small", 64, 96, 300, 300, block: 16),
                P("prop_bush", 32, 32, 560, 220, block: 20), P("prop_bush", 32, 32, 760, 460, block: 20), P("prop_bush", 32, 32, 960, 520, block: 20), P("prop_bush", 32, 32, 200, 350, block: 20), P("prop_bush", 32, 32, 1100, 250, block: 20),
            },
            Blocks = { R(0, 0, 860, 8), R(940, 0, 340, 8), R(0, 712, 1280, 8), R(0, 0, 8, 720), R(1272, 0, 8, 720) },
            Lights = { L(940, 152, 48, flicker: true) },
        };

        // ───────────────────────── 요정 샘 (숲 깊은 곳 동쪽) ─────────────────────────
        public static readonly TownScene Spring = new TownScene
        {
            BaseTile = "ground_grass_flowers",
            Tint = "#1A2C3A", TintAlpha = 0.26f,
            Grounds =
            {
                Gs("ground_meadow", 0, 600, 1280, 120, 16),
                Gs("ground_meadow", 0, 0, 1280, 110, 16),
                Gs("ground_grass", 460, 240, 360, 260, 18),            // 샘 둘레 빈터
                Road("ground_dirt", 40, 0, 385, 200, 380, 400, 360, 560, 350),
            },
            Props =
            {
                P("prop_fountain", 96, 80, 640, 330, block: 44),                  // 샘
                P("prop_bush", 32, 32, 560, 290, block: 20), P("prop_bush", 32, 32, 730, 290, block: 20), P("prop_bush", 32, 32, 555, 430, block: 20), P("prop_bush", 32, 32, 725, 430, block: 20),
                P("prop_signpost", 24, 40, 260, 340, block: 12),
                // 나무 고리
                P("prop_tree_round", 96, 128, 300, 600, block: 24), P("prop_tree_round", 96, 128, 500, 660, block: 24), P("prop_tree_round", 96, 128, 800, 640, block: 24), P("prop_tree_round", 96, 128, 1000, 600, block: 24),
                P("prop_tree_round", 96, 128, 1150, 520, block: 24), P("prop_tree_round", 96, 128, 1180, 160, block: 24), P("prop_tree_round", 96, 128, 1050, 60, block: 24), P("prop_tree_round", 96, 128, 820, 20, block: 24),
                P("prop_tree_round", 96, 128, 560, 40, block: 24), P("prop_tree_round", 96, 128, 320, 80, block: 24), P("prop_tree_round", 96, 128, 150, 180, block: 24), P("prop_tree_round", 96, 128, 120, 520, block: 24),
                P("prop_tree_round", 96, 128, 60, 640, block: 24), P("prop_tree_round", 96, 128, 1230, 660, block: 24), P("prop_tree_round", 96, 128, 1240, 20, block: 24),
                P("prop_tree_small", 64, 96, 420, 250, block: 16), P("prop_tree_small", 64, 96, 880, 260, block: 16), P("prop_tree_small", 64, 96, 220, 440, block: 16), P("prop_tree_small", 64, 96, 1000, 400, block: 16),
                P("prop_bush", 32, 32, 380, 520, block: 20), P("prop_bush", 32, 32, 900, 540, block: 20), P("prop_bush", 32, 32, 640, 150, block: 20), P("prop_bush", 32, 32, 260, 240, block: 20), P("prop_bush", 32, 32, 1080, 300, block: 20),
                P("field_rock", 64, 48, 1120, 440, block: 40), P("field_rock", 64, 48, 200, 60, block: 40),
            },
            Blocks = { R(0, 0, 8, 350), R(0, 420, 8, 300), R(0, 712, 1280, 8), R(0, 0, 1280, 8), R(1272, 0, 8, 720) },
            Lights = { L(640, 370, 110, "#BFF0C8", flicker: true), L(560, 300, 30, "#CFF5D0"), L(730, 300, 30, "#CFF5D0"), L(640, 470, 40, "#CFF5D0", flicker: true) },
        };
    }
}
