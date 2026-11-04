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
        }

        private RectTransform townGround, townOverlay, townGlow;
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
            TileImage(townGround, scene.BaseTile, 0, 0, map.Width, map.Height, Ui.Hex("#C9A877"));
            foreach (var g in scene.Grounds)
                TileImage(townGround, g.Tile, g.X * D, g.Y * D, g.W * D, g.H * D, Ui.Hex("#86B04A"));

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
                    townSortables.Add(new TownSortable { Rect = rt, Y = (p.Y + p.Z) * D });
            }

            // 저녁: 남색 막을 살짝 깔고, 창문·가로등 자리에 따뜻한 빛무리
            var overlay = Ui.Rect(lobbyWorld, "Evening").gameObject.AddComponent<Image>();
            overlay.rectTransform.Fill();
            overlay.color = Ui.Hex("#1C2A4C").WithAlpha(0.2f);
            overlay.raycastTarget = false;
            townOverlay = overlay.rectTransform;
            townGlow = Ui.Rect(lobbyWorld, "Glow").Fill();
            foreach (var light in scene.Lights)
            {
                var glow = Ui.Rect(townGlow, "Light").gameObject.AddComponent<Image>();
                glow.sprite = KitArt.Glow;
                glow.color = Ui.Hex(light.Color).WithAlpha(0.55f);
                glow.raycastTarget = false;
                glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = Vector2.zero;
                glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                glow.rectTransform.anchoredPosition = new Vector2(light.X * D, light.Y * D);
                glow.rectTransform.sizeDelta = Vector2.one * light.Size * D;
                townLights.Add((glow, light, light.X * 0.37f + light.Y * 0.11f));
            }

            BuildTownVignette();
            return true;
        }

        private Image TileImage(Transform parent, string tile, float x, float y, float w, float h, Color fallback)
        {
            var image = Ui.Rect(parent, "Tile_" + tile).gameObject.AddComponent<Image>();
            var rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            image.raycastTarget = false;
            var sprite = TownSprite(tile);
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Tiled;
                image.pixelsPerUnitMultiplier = 1f / TownScene.Dot; // 64도트 타일이 192px로
            }
            else
                image.color = fallback;
            return image;
        }

        /// <summary>화면 위아래를 조금 어둡게 (틸트시프트 느낌). HUD 맨 아래에 한 번만 둔다.</summary>
        private void BuildTownVignette()
        {
            if (lobbyHud == null || lobbyHud.Find("TownVignette") != null)
                return;
            var root = Ui.Rect(lobbyHud, "TownVignette").Fill();
            root.SetAsFirstSibling();
            var top = Ui.Scrim(root, "Top", Ui.Hex("#0B0E1A").WithAlpha(0.4f), Ui.Side.Top);
            top.rectTransform.Fill(0, 0.84f, 1, 1);
            top.raycastTarget = false;
            var bottom = Ui.Scrim(root, "Bottom", Ui.Hex("#0B0E1A").WithAlpha(0.35f), Ui.Side.Bottom);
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
