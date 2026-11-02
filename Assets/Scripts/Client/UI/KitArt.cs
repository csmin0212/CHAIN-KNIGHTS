using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChainKnights.Client.UI
{
    /// <summary>
    /// 리링크풍 부품이 쓰는 그림을 코드로 그린다: 선 아이콘, 길드 문장, 사라지는 그라데이션, 비스듬한 띠, 빛 점, 주화.
    /// 목업(Docs/UI_목업_리링크.html)의 SVG 좌표를 그대로 옮겨 적어서, 웹 목업과 같은 모양이 나온다.
    /// 모두 흰색으로 그리고 Image.color로 물들인다 (주화만 제 색).
    /// </summary>
    public static class KitArt
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>SVG처럼 선과 채움을 모아 두는 붓. 좌표는 viewBox 단위, y는 아래로.</summary>
        public sealed class Pen
        {
            internal readonly List<(Vector2 a, Vector2 b, float width, float alpha)> Segments = new List<(Vector2, Vector2, float, float)>();
            internal readonly List<(Vector2[] points, float alpha)> Fills = new List<(Vector2[], float)>();
            private float width = 2f;

            public Pen Width(float value)
            {
                width = value;
                return this;
            }

            /// <summary>꺾은선. 좌표를 x, y, x, y… 순서로.</summary>
            public Pen Line(params float[] xy)
            {
                for (int i = 2; i + 1 < xy.Length; i += 2)
                    Segments.Add((new Vector2(xy[i - 2], xy[i - 1]), new Vector2(xy[i], xy[i + 1]), width, 1f));
                return this;
            }

            public Pen Path(IList<Vector2> points, bool closed = false)
            {
                for (int i = 1; i < points.Count; i++)
                    Segments.Add((points[i - 1], points[i], width, 1f));
                if (closed && points.Count > 2)
                    Segments.Add((points[points.Count - 1], points[0], width, 1f));
                return this;
            }

            public Pen Circle(float cx, float cy, float r)
            {
                var points = new List<Vector2>();
                for (int i = 0; i < 64; i++)
                {
                    float angle = i / 64f * Mathf.PI * 2;
                    points.Add(new Vector2(cx + r * Mathf.Cos(angle), cy + r * Mathf.Sin(angle)));
                }
                return Path(points, closed: true);
            }

            public Pen RoundRect(float x, float y, float w, float h, float r)
            {
                var points = new List<Vector2>();
                void Corner(float cx, float cy, float from)
                {
                    for (int i = 0; i <= 6; i++)
                    {
                        float angle = (from + i * 15) * Mathf.Deg2Rad;
                        points.Add(new Vector2(cx + r * Mathf.Cos(angle), cy + r * Mathf.Sin(angle)));
                    }
                }
                Corner(x + w - r, y + r, 270);
                Corner(x + w - r, y + h - r, 0);
                Corner(x + r, y + h - r, 90);
                Corner(x + r, y + r, 180);
                return Path(points, closed: true);
            }

            /// <summary>3차 베지어를 꺾은선으로 펴서 이어 붙일 점들.</summary>
            public static List<Vector2> Cubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, List<Vector2> into = null)
            {
                into = into ?? new List<Vector2>();
                for (int i = into.Count == 0 ? 0 : 1; i <= 16; i++)
                {
                    float t = i / 16f, u = 1 - t;
                    into.Add(u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3);
                }
                return into;
            }

            /// <summary>다각형을 반투명하게 채운다 (선은 따로).</summary>
            public Pen Fill(float alpha, params float[] xy)
            {
                var points = new Vector2[xy.Length / 2];
                for (int i = 0; i < points.Length; i++)
                    points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
                Fills.Add((points, alpha));
                return this;
            }
        }

        /// <summary>붓으로 그린 것을 px×px 흰 그림으로 굽는다. 거리로 가장자리를 부드럽게 한다.</summary>
        public static Sprite Draw(string key, int px, float view, Action<Pen> draw)
        {
            if (cache.TryGetValue(key, out var cached))
                return cached;
            var pen = new Pen();
            draw(pen);
            float scale = px / view;
            var pixels = new Color32[px * px];
            for (int y = 0; y < px; y++)
            {
                for (int x = 0; x < px; x++)
                {
                    var p = new Vector2((x + 0.5f) / scale, view - (y + 0.5f) / scale);
                    float alpha = 0;
                    foreach (var (points, fillAlpha) in pen.Fills)
                    {
                        float edge = float.MaxValue;
                        bool inside = false;
                        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                        {
                            edge = Mathf.Min(edge, SegmentDistance(p, points[j], points[i]));
                            if ((points[i].y > p.y) != (points[j].y > p.y)
                                && p.x < (points[j].x - points[i].x) * (p.y - points[i].y) / (points[j].y - points[i].y) + points[i].x)
                                inside = !inside;
                        }
                        float cover = Mathf.Clamp01(0.5f + (inside ? edge : -edge) * scale);
                        alpha = Mathf.Max(alpha, cover * fillAlpha);
                    }
                    foreach (var (a, b, width, lineAlpha) in pen.Segments)
                    {
                        float d = SegmentDistance(p, a, b);
                        alpha = Mathf.Max(alpha, Mathf.Clamp01((width / 2 - d) * scale + 0.5f) * lineAlpha);
                    }
                    pixels[y * px + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            }
            return cache[key] = Bake(pixels, px, px);
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        private static Sprite Bake(Color32[] pixels, int w, int h)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
        }

        // ───────────── 아이콘 (목업의 34×34 선 아이콘) ─────────────

        public static Sprite Icon(string name)
        {
            return Draw("icon." + name, 96, 34, pen =>
            {
                switch (name)
                {
                    case "solo": // 엇갈린 두 검
                        pen.Line(6, 28, 28, 6).Line(20, 6, 28, 6, 28, 14);
                        pen.Line(28, 28, 6, 6).Line(6, 14, 6, 6, 14, 6);
                        break;
                    case "party": // 두 사람
                        pen.Circle(11, 12, 5).Circle(23, 12, 5);
                        for (int dx = 0; dx <= 12; dx += 12)
                        {
                            var body = Pen.Cubic(new Vector2(3 + dx, 28), new Vector2(4 + dx, 22), new Vector2(8 + dx, 19), new Vector2(11 + dx, 19));
                            Pen.Cubic(new Vector2(11 + dx, 19), new Vector2(14 + dx, 19), new Vector2(18 + dx, 22), new Vector2(19 + dx, 28), body);
                            pen.Path(body);
                        }
                        break;
                    case "deck": // 겹친 카드 두 장
                        pen.RoundRect(6, 5, 16, 22, 2).RoundRect(12, 8, 16, 22, 2);
                        break;
                    case "supply": // 보급 상자
                        pen.RoundRect(5, 12, 24, 16, 2).Line(5, 18, 29, 18);
                        var lid = Pen.Cubic(new Vector2(8, 12), new Vector2(8, 7), new Vector2(12, 5), new Vector2(17, 5));
                        Pen.Cubic(new Vector2(17, 5), new Vector2(22, 5), new Vector2(26, 7), new Vector2(26, 12), lid);
                        pen.Path(lid);
                        break;
                    case "archive": // 펼친 책
                        foreach (float side in new[] { 1f, -1f })
                        {
                            float X(float x) => side > 0 ? x : 34 - x;
                            var page = new List<Vector2> { new Vector2(X(5), 7), new Vector2(X(15), 7) };
                            Pen.Cubic(new Vector2(X(15), 7), new Vector2(X(17), 7), new Vector2(X(17), 9), new Vector2(X(17), 9), page);
                            page.Add(new Vector2(X(17), 28));
                            Pen.Cubic(new Vector2(X(17), 28), new Vector2(X(17), 28), new Vector2(X(17), 26), new Vector2(X(15), 26), page);
                            page.Add(new Vector2(X(5), 26));
                            pen.Path(page, closed: true);
                        }
                        break;
                    case "settings": // 톱니
                        pen.Circle(17, 17, 5);
                        pen.Line(17, 4, 17, 9).Line(17, 25, 17, 30).Line(4, 17, 9, 17).Line(25, 17, 30, 17);
                        pen.Line(8, 8, 11.5f, 11.5f).Line(22.5f, 22.5f, 26, 26).Line(8, 26, 11.5f, 22.5f).Line(22.5f, 11.5f, 26, 8);
                        break;
                    case "check": // 체크 표시
                        pen.Width(3.4f).Line(8, 17.5f, 14, 23.5f, 26, 10);
                        break;
                    case "host": // 집 (방 열기)
                        pen.Line(6, 29, 6, 14, 17, 6, 28, 14, 28, 29, 6, 29);
                        pen.Line(14, 29, 14, 20, 20, 20, 20, 29);
                        break;
                    case "join": // 문으로 들어가는 화살표 (참가하기)
                        pen.Line(4, 17, 21, 17).Line(15, 11, 21, 17, 15, 23);
                        pen.Line(19, 6, 28, 6, 28, 28, 19, 28);
                        break;
                    case "back": // 되돌아가는 화살표
                        pen.Line(13, 8, 5, 16, 13, 24);
                        var tail = new List<Vector2> { new Vector2(5, 16), new Vector2(21, 16) };
                        Pen.Cubic(new Vector2(21, 16), new Vector2(26, 16), new Vector2(29, 19), new Vector2(29, 23), tail);
                        pen.Path(tail);
                        break;
                }
            });
        }

        /// <summary>길드 문장: 나침반(두 고리 + 여덟 갈래 별 + 바늘)과 오른쪽 아래 사슬 두 고리. 화면 제목 앞에 늘 붙는다.</summary>
        public static Sprite Emblem => Draw("emblem", 256, 100, pen =>
        {
            pen.Width(2.2f).Circle(50, 50, 40);
            pen.Width(1.2f).Circle(50, 50, 31);
            var star = new[] { 50, 4, 56, 44, 96, 50, 56, 56, 50, 96, 44, 56, 4, 50, 44, 44f };
            pen.Fill(0.25f, star);
            var outline = new List<Vector2>();
            for (int i = 0; i < star.Length; i += 2)
                outline.Add(new Vector2(star[i], star[i + 1]));
            pen.Width(2.2f).Path(outline, closed: true);
            pen.Fill(1f, 50, 18, 53, 47, 50, 50, 47, 47);
            pen.RoundRect(62, 70, 22, 11, 5.5f).RoundRect(76, 70, 22, 11, 5.5f);
        });

        // ───────────── 그라데이션과 띠 ─────────────

        /// <summary>가로 그라데이션. stops는 (위치 0~1, 알파) 쌍. 흰색으로 굽고 Image.color로 물들인다.</summary>
        public static Sprite Fade(params (float t, float alpha)[] stops)
        {
            string key = "fade";
            foreach (var (t, a) in stops)
                key += $"|{t:0.###},{a:0.###}";
            if (cache.TryGetValue(key, out var cached))
                return cached;
            const int w = 256, h = 2;
            var pixels = new Color32[w * h];
            for (int x = 0; x < w; x++)
            {
                byte alpha = (byte)(Profile(stops, x / (float)(w - 1)) * 255);
                for (int y = 0; y < h; y++)
                    pixels[y * w + x] = new Color32(255, 255, 255, alpha);
            }
            return cache[key] = Bake(pixels, w, h);
        }

        /// <summary>세로 그라데이션. t=0이 아래, 1이 위.</summary>
        public static Sprite FadeUp(params (float t, float alpha)[] stops)
        {
            string key = "fadeup";
            foreach (var (t, a) in stops)
                key += $"|{t:0.###},{a:0.###}";
            if (cache.TryGetValue(key, out var cached))
                return cached;
            const int w = 2, h = 256;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                byte alpha = (byte)(Profile(stops, y / (float)(h - 1)) * 255);
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = new Color32(255, 255, 255, alpha);
            }
            return cache[key] = Bake(pixels, w, h);
        }

        private static float Profile((float t, float alpha)[] stops, float t)
        {
            if (t <= stops[0].t)
                return stops[0].alpha;
            for (int i = 1; i < stops.Length; i++)
            {
                if (t <= stops[i].t)
                    return Mathf.Lerp(stops[i - 1].alpha, stops[i].alpha, Mathf.InverseLerp(stops[i - 1].t, stops[i].t, t));
            }
            return stops[stops.Length - 1].alpha;
        }

        /// <summary>
        /// 왼쪽 끝이 뾰족한 띠 (목업 .bar, .wallet의 clip-path). w×h 실제 크기로 굽고, 알파는 stops를 따라 오른쪽으로 바뀐다.
        /// point는 뾰족한 부분의 가로 길이.
        /// </summary>
        public static Sprite Chevron(int w, int h, int point, params (float t, float alpha)[] stops)
        {
            string key = $"chevron|{w}|{h}|{point}";
            foreach (var (t, a) in stops)
                key += $"|{t:0.###},{a:0.###}";
            if (cache.TryGetValue(key, out var cached))
                return cached;
            var pixels = new Color32[w * h];
            float half = h / 2f;
            for (int y = 0; y < h; y++)
            {
                float fromMiddle = Mathf.Abs(y + 0.5f - half);
                // 이 줄에서 띠가 시작하는 x (가운데는 0, 위아래 끝은 point)
                float start = point * fromMiddle / half;
                for (int x = 0; x < w; x++)
                {
                    float cover = Mathf.Clamp01(x + 0.5f - start + 0.5f);
                    float alpha = cover * Profile(stops, x / (float)(w - 1));
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            }
            return cache[key] = Bake(pixels, w, h);
        }

        /// <summary>둥근 네모 테두리 (키 모양, 알약). filled면 속까지 채운다. w×h 실제 크기로 굽는다.</summary>
        public static Sprite Outline(int w, int h, float radius, float stroke, bool filled = false)
        {
            string key = $"outline|{w}|{h}|{radius}|{stroke}|{filled}";
            if (cache.TryGetValue(key, out var cached))
                return cached;
            var pixels = new Color32[w * h];
            var half = new Vector2(w / 2f - stroke / 2 - 0.5f, h / 2f - stroke / 2 - 0.5f);
            float r = Mathf.Min(radius, Mathf.Min(half.x, half.y));
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(Mathf.Abs(x + 0.5f - w / 2f), Mathf.Abs(y + 0.5f - h / 2f));
                    var q = p - half + new Vector2(r, r);
                    float d = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
                    float alpha = filled ? Mathf.Clamp01(stroke / 2 - d + 0.5f) : Mathf.Clamp01(stroke / 2 - Mathf.Abs(d) + 0.5f);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            }
            return cache[key] = Bake(pixels, w, h);
        }

        /// <summary>가운데가 밝고 밖으로 사라지는 빛 점 (반짝임, 은은한 후광).</summary>
        public static Sprite Glow
        {
            get
            {
                if (cache.TryGetValue("glow", out var cached))
                    return cached;
                const int size = 64;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                        float alpha = Mathf.Clamp01(1 - d);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * alpha * 255));
                    }
                }
                return cache["glow"] = Bake(pixels, size, size);
            }
        }

        /// <summary>
        /// 입체 주화 (목업 .coin/.token의 radial-gradient): 왼쪽 위가 밝은 원, 또는 45도 돌린 네모.
        /// 이것만은 제 색으로 굽는다.
        /// </summary>
        public static Sprite Orb(Color light, Color body, Color edge, bool diamond)
        {
            string key = $"orb|{ColorUtility.ToHtmlStringRGB(light)}|{ColorUtility.ToHtmlStringRGB(body)}|{ColorUtility.ToHtmlStringRGB(edge)}|{diamond}";
            if (cache.TryGetValue(key, out var cached))
                return cached;
            const int size = 64;
            var pixels = new Color32[size * size];
            var highlight = diamond ? new Vector2(0.4f, 0.65f) : new Vector2(0.35f, 0.7f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var uv = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    float inside = diamond
                        ? 0.5f - (Mathf.Abs(uv.x - 0.5f) + Mathf.Abs(uv.y - 0.5f))
                        : 0.5f - Vector2.Distance(uv, new Vector2(0.5f, 0.5f));
                    float cover = Mathf.Clamp01(inside * size + 0.5f);
                    float d = Mathf.Clamp01(Vector2.Distance(uv, highlight) / 0.75f);
                    var color = d < 0.55f ? Color.Lerp(light, body, d / 0.55f) : Color.Lerp(body, edge, (d - 0.55f) / 0.45f);
                    color.a = cover;
                    pixels[y * size + x] = color;
                }
            }
            return cache[key] = Bake(pixels, size, size);
        }
    }
}
