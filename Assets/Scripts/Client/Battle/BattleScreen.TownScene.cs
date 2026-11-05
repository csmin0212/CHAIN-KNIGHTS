using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Town;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 도트 조각으로 마을을 짠다 (에셋_광장_HD2D.md): 바닥 타일을 깔고, 건물·소품을 기준점에 세우고, 사람과 함께 앞뒤(Y)로 정렬한다.
    /// 그 위에 저녁 색과 창문·가로등 빛무리를 얹고, 화면 위아래를 살짝 어둡게 해 HD-2D 느낌을 낸다. 1도트 = 화면 3px.
    /// 맵 데이터는 Core.Town.TownScenes, 막힌 곳은 TownScene.Blocked가 InsideFloor에 붙는다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private sealed class TownSortable
        {
            public RectTransform Rect;
            public float Y;
            /// <summary>내가 뒤에 서면 반투명해지는 것 (나무 우듬지·지붕). 쯔꾸르식: 사람이 가려지지 않는다.</summary>
            public Image Image;
            public bool Fade;
            public float X, Bottom, W, H, BaseAlpha = 1f;
        }

        private RectTransform townGround, townOverlay, townGlow;
        private TimeOfDay townTime = TimeOfDay.Evening;
        /// <summary>빛무리 기본 진하기 (시간대별). 일렁임은 이 값 둘레에서.</summary>
        private float townGlowAlpha = 0.55f;

        /// <summary>
        /// 시간대별 보기: 낮은 막이 거의 없고 바깥 등불이 꺼진다, 저녁은 지금 그대로, 밤은 짙은 남색 막에 등불이 크고 밝다.
        /// 실내는 낮에도 등불을 켜 두고 밤 막은 바깥보다 옅다 (창이 없어도 방 안은 밝다).
        /// </summary>
        private static (Color tint, float glow, float glowScale, float vignette) TownLook(TownScene scene, TimeOfDay time)
        {
            var tint = Ui.Hex(scene.Tint);
            switch (time)
            {
                case TimeOfDay.Day:
                    return scene.Indoor
                        ? (tint.WithAlpha(scene.TintAlpha * 0.5f), 0.35f, 1f, 0.3f)
                        : (Ui.Hex("#FFE9C0").WithAlpha(0.05f), 0f, 1f, 0.28f);
                case TimeOfDay.Night:
                    // 선형 색공간이라 알파가 눈에는 절반쯤으로 보인다: 바깥 0.68이 체감 절반 어둡기 (낮 194 → 밤 ~110)
                    return scene.Indoor
                        ? (tint.WithAlpha(Mathf.Min(0.62f, scene.TintAlpha * 2.6f)), 0.7f, 1.15f, 0.5f)
                        : (Ui.Hex("#060B22").WithAlpha(0.68f), 0.9f, 1.4f, 0.55f);
                default:
                    return (tint.WithAlpha(scene.TintAlpha), 0.55f, 1f, 0.4f);
            }
        }
        private readonly List<TownSortable> townSortables = new List<TownSortable>();
        private readonly List<(Image image, TownLight light, float phase)> townLights = new List<(Image, TownLight, float)>();

        private static Sprite TownSprite(string key)
        {
            var sprite = Art.Get("Town/" + key);
            if (sprite != null && sprite.texture != null && sprite.texture.filterMode != FilterMode.Point)
                sprite.texture.filterMode = FilterMode.Point;
            return sprite;
        }

        /// <summary>맵에 도트 장면이 있으면 그것으로 월드를 채우고 true. 없으면 false (한 장 그림을 쓴다).</summary>
        private bool BuildTownScene(TownMap map)
        {
            var scene = map.Scene;
            if (scene == null)
                return false;
            const float D = TownScene.Dot;
            townSortables.Clear();
            townLights.Clear();

            townGround = Ui.Rect(lobbyWorld, "Ground").Fill();
            BuildTownGround(townGround, scene, Mathf.RoundToInt(map.Width / D), Mathf.RoundToInt(map.Height / D));

            foreach (var p in scene.Props)
            {
                var sprite = TownSprite(p.Key);
                var rt = Ui.Rect(p.Decal ? townGround : lobbyWorld, "Prop_" + p.Key);
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0);
                rt.sizeDelta = new Vector2(p.W * D, p.H * D);
                rt.anchoredPosition = new Vector2(p.X * D, p.Y * D);
                var image = rt.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                if (sprite != null)
                {
                    image.sprite = sprite;
                    image.preserveAspect = false;
                    if (p.Key == "prop_wall_plain")
                    {
                        image.type = Image.Type.Tiled;
                        image.pixelsPerUnitMultiplier = 1f / D;
                    }
                }
                else
                {
                    // 그림이 아직 없는 것: 어두운 상자에 이름
                    image.color = Ui.Hex("#2B3550").WithAlpha(0.8f);
                    var tag = Ui.Label(rt, p.Key, Ui.Caption, Ui.Dim, TextAnchor.MiddleCenter);
                    tag.rectTransform.Fill();
                    tag.raycastTarget = false;
                }
                if (!p.Decal)
                    townSortables.Add(new TownSortable
                    {
                        Rect = rt, Y = (p.Y + p.Z) * D, Image = image, BaseAlpha = image.color.a,
                        Fade = sprite != null && p.H >= 60 && p.Z < 100, X = p.X * D, Bottom = p.Y * D, W = p.W * D, H = p.H * D,
                    });
            }

            // 시간대 막(낮·저녁·밤)을 깔고, 창문·가로등 자리에 따뜻한 빛무리
            townTime = TownProgress.TimeOfDay(profile);
            var look = TownLook(scene, townTime);
            townGlowAlpha = look.glow;
            var overlay = Ui.Rect(lobbyWorld, "Evening").gameObject.AddComponent<Image>();
            overlay.rectTransform.Fill();
            overlay.color = look.tint;
            overlay.raycastTarget = false;
            townOverlay = overlay.rectTransform;
            townGlow = Ui.Rect(lobbyWorld, "Glow").Fill();
            foreach (var light in scene.Lights)
            {
                var glow = Ui.Rect(townGlow, "Light").gameObject.AddComponent<Image>();
                glow.sprite = KitArt.Glow;
                glow.color = Ui.Hex(light.Color).WithAlpha(look.glow);
                glow.raycastTarget = false;
                glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = Vector2.zero;
                glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                glow.rectTransform.anchoredPosition = new Vector2(light.X * D, light.Y * D);
                glow.rectTransform.sizeDelta = Vector2.one * light.Size * D * look.glowScale;
                glow.gameObject.SetActive(look.glow > 0.01f);
                townLights.Add((glow, light, light.X * 0.37f + light.Y * 0.11f));
            }

            BuildTownVignette(look.vignette);
            return true;
        }

        // ───────────────────────── 바닥 (도트 해상도로 한 장 합성) ─────────────────────────
        // Tools/ArtPipeline/preview_town.py와 한 줄씩 같은 규칙. 미리보기에서 본 그대로 게임에 나와야 한다.

        private static readonly Dictionary<string, Color32[]> tilePixels = new Dictionary<string, Color32[]>();

        private static Color32[] TilePixels(string key)
        {
            if (tilePixels.TryGetValue(key, out var cached))
                return cached;
            Color32[] pixels = null;
            var sprite = TownSprite(key);
            if (sprite != null && sprite.texture != null)
            {
                var texture = sprite.texture;
                var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
                var was = RenderTexture.active;
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
                pixels = copy.GetPixels32();
                Destroy(copy);
            }
            tilePixels[key] = pixels;
            return pixels;
        }

        private static float Hash01(int x, int y, int seed)
        {
            uint h = unchecked((uint)(x * 374761393) + (uint)(y * 668265263) + (uint)(seed * 144665));
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            h ^= h >> 16;
            return (h & 0xFFFF) / 65535f;
        }

        private static float GroundNoise(int x, int y, int seed, int cell)
        {
            int gx = FloorDiv(x, cell), gy = FloorDiv(y, cell);
            float fx = (x - gx * cell) / (float)cell, fy = (y - gy * cell) / (float)cell;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float a = Hash01(gx, gy, seed), b = Hash01(gx + 1, gy, seed), c = Hash01(gx, gy + 1, seed), d = Hash01(gx + 1, gy + 1, seed);
            return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
        }

        private static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        private static float GroundEdge(int x, int y, int seed, float amp)
            => (GroundNoise(x, y, seed, 12) - 0.5f) * 2 * amp + (GroundNoise(x, y, seed + 7, 4) - 0.5f) * amp * 0.5f;

        private static float SegDist2(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float l2 = vx * vx + vy * vy;
            float t = l2 == 0 ? 0 : Mathf.Clamp01(((px - ax) * vx + (py - ay) * vy) / l2);
            float dx = px - (ax + vx * t), dy = py - (ay + vy * t);
            return dx * dx + dy * dy;
        }

        private static int GroundIndexAt(TownScene scene, int x, int y)
        {
            int index = -1;
            for (int i = 0; i < scene.Grounds.Count; i++)
            {
                var g = scene.Grounds[i];
                int seed = 1000 + i * 17;
                if (g.Points != null)
                {
                    float half = g.Width / 2 + GroundEdge(x, y, seed, g.Width * 0.18f);
                    for (int j = 0; j + 3 < g.Points.Length; j += 2)
                        if (SegDist2(x, y, g.Points[j], g.Points[j + 1], g.Points[j + 2], g.Points[j + 3]) <= half * half)
                        {
                            index = i;
                            break;
                        }
                }
                else if (g.Edge > 0)
                {
                    float e = GroundEdge(x, y, seed, g.Edge);
                    if (g.X + e <= x && x < g.X + g.W - e && g.Y - e <= y && y < g.Y + g.H + e)
                        index = i;
                }
                else if (g.X <= x && x < g.X + g.W && g.Y <= y && y < g.Y + g.H)
                    index = i;
            }
            return index;
        }

        /// <summary>바닥 전체를 도트 해상도(1280×720)의 텍스처 한 장으로 합성해 3배로 세운다. 타일은 64도트 격자에 맞춰 반복.</summary>
        private void BuildTownGround(RectTransform parent, TownScene scene, int w, int h)
        {
            var keys = new List<string> { scene.BaseTile };
            foreach (var g in scene.Grounds) keys.Add(g.Tile);
            var tiles = keys.Select(TilePixels).ToList();
            var fallback = new Color32(201, 168, 119, 255);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int tileRow = 63 - ((h - 1 - y) % 64); // 그림 위에서 세는 행 → 텍스처 아래에서 세는 행
                for (int x = 0; x < w; x++)
                {
                    int gi = GroundIndexAt(scene, x, y);
                    var tile = tiles[gi + 1];
                    pixels[y * w + x] = tile == null ? fallback : tile[tileRow * 64 + x % 64];
                }
            }
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var image = Ui.Rect(parent, "GroundTexture").gameObject.AddComponent<Image>();
            image.sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            image.rectTransform.Fill();
            image.raycastTarget = false;
        }

        /// <summary>화면 위아래를 조금 어둡게 (틸트시프트 느낌). HUD 맨 아래에 한 번만 둔다.</summary>
        private void BuildTownVignette(float strength = 0.4f)
        {
            if (lobbyHud == null)
                return;
            var old = lobbyHud.Find("TownVignette");
            if (old != null)
                Destroy(old.gameObject);
            var root = Ui.Rect(lobbyHud, "TownVignette").Fill();
            root.SetAsFirstSibling();
            var top = Ui.Scrim(root, "Top", Ui.Hex("#0B0E1A").WithAlpha(strength), Ui.Side.Top);
            top.rectTransform.Fill(0, 0.84f, 1, 1);
            top.raycastTarget = false;
            var bottom = Ui.Scrim(root, "Bottom", Ui.Hex("#0B0E1A").WithAlpha(strength * 0.875f), Ui.Side.Bottom);
            bottom.rectTransform.Fill(0, 0, 1, 0.14f);
            bottom.raycastTarget = false;
        }

        private bool TownBlocked(Vector2 p)
        {
            var scene = townMap?.Scene;
            return scene != null && scene.Blocked(p.x / TownScene.Dot, p.y / TownScene.Dot);
        }

        /// <summary>
        /// 앞뒤 정렬: 기준점 y가 큰 것(뒤)부터 작은 것(앞) 순으로 그린다. 소품·사람·상자를 한 줄로 세우고,
        /// 길 표식·저녁 막·빛무리는 늘 맨 위.
        /// </summary>
        private void SortTownScene()
        {
            if (townMap?.Scene == null || lobbyWorld == null)
                return;
            var order = new List<(float y, RectTransform a, RectTransform b)>(townSortables.Count + lobbyActors.Count + lobbyThings.Count);
            foreach (var s in townSortables)
                if (s.Rect != null) order.Add((s.Y, s.Rect, null));
            foreach (var t in lobbyThings)
                if (t.Root != null) order.Add((t.Thing.Y, t.Root, null));
            foreach (var actor in lobbyActors)
                if (actor.Root != null) order.Add((actor.Pos.y, actor.Shadow, actor.Root));
            foreach (var item in order.OrderByDescending(o => o.y))
            {
                if (item.a != null) item.a.SetAsLastSibling();
                if (item.b != null) item.b.SetAsLastSibling();
            }
            foreach (var poi in lobbyPois)
                if (poi.Marker != null) poi.Marker.SetAsLastSibling();
            if (townOverlay != null) townOverlay.SetAsLastSibling();
            if (townGlow != null) townGlow.SetAsLastSibling();

            // 내 아바타가 우듬지·지붕 뒤에 서면 그 조각만 반투명 (가려진 채로 걷지 않게)
            if (lobbyMe != null)
            {
                var me = lobbyMe.Pos;
                float step = Time.unscaledDeltaTime * 4f;
                foreach (var s in townSortables)
                {
                    if (!s.Fade || s.Image == null) continue;
                    bool behind = me.y > s.Bottom && me.y < s.Bottom + s.H && Mathf.Abs(me.x - s.X) < s.W * 0.5f + AvatarW * 0.25f;
                    float target = (behind ? 0.42f : 1f) * s.BaseAlpha;
                    var c = s.Image.color;
                    if (Mathf.Approximately(c.a, target)) continue;
                    c.a = Mathf.MoveTowards(c.a, target, step);
                    s.Image.color = c;
                }
            }

            // 가로등·화덕은 살짝 일렁인다
            float now = Time.unscaledTime;
            foreach (var (image, light, phase) in townLights)
            {
                if (image == null || !light.Flicker) continue;
                float k = 1f + Mathf.Sin(now * 7.3f + phase) * 0.06f + Mathf.Sin(now * 2.1f + phase * 1.7f) * 0.05f;
                image.rectTransform.localScale = Vector3.one * k;
            }
        }
    }
}
