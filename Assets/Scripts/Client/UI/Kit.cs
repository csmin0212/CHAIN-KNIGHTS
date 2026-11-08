using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace ChainKnights.Client.UI
{
    /// <summary>
    /// 리링크풍 공용 부품 (Docs/UI_목업_리링크.html의 규칙 10개).
    /// 목업은 1600×900, 캔버스는 1920×1080이라 목업의 숫자에 1.2를 곱해서 쓴다.
    /// 상자 대신 사라지는 실선, 왼쪽이 뾰족한 메뉴 띠, 마름모 초상, 제목 앞 길드 문장, 아래 키 안내줄.
    /// 글자는 TextMeshPro (프리텐다드 + Cinzel)로 쓴다: 크게 키워도 흐려지지 않고 그림자·빛을 셰이더로 낸다.
    /// </summary>
    public static class Kit
    {
        // 토큰 (목업 :root)
        public static readonly Color Navy = Ui.Hex("#122038");
        public static readonly Color Night = Ui.Hex("#080E1A");
        public static readonly Color Sky = Ui.Hex("#96DCF5");
        public static readonly Color Cyan = Ui.Hex("#9FE1F7");
        public static readonly Color Edge = new Color(190 / 255f, 220 / 255f, 245 / 255f);
        public static readonly Color Gold = Ui.Hex("#E9C97F");
        public static readonly Color Text = Ui.Hex("#F4F1EA");
        public static readonly Color Dim = Ui.Hex("#B8C0CD");
        public static readonly Color Hp = Ui.Hex("#9BE38F");
        public static readonly Color Atk = Ui.Hex("#F5B863");
        public static readonly Color Wax = Ui.Hex("#C8352B");
        public static readonly Color Ink = Ui.Hex("#3A2F22");

        // ───────────── 글꼴 ─────────────

        public enum Face { Regular, Bold, Title }

        /// <summary>Plain은 그대로, Shadow는 아래로 번지는 그림자, Glow는 흰 빛 (선택된 메뉴 글자).</summary>
        public enum Look { Plain, Shadow, Glow }

        private static readonly Dictionary<Face, TMP_FontAsset> fonts = new Dictionary<Face, TMP_FontAsset>();
        private static readonly Dictionary<(Face, Look), Material> looks = new Dictionary<(Face, Look), Material>();

        /// <summary>
        /// Resources/Fonts의 TTF로 동적 SDF 글꼴을 만든다 (처음 쓸 때 한 번). 한글은 쓰는 글자만 아틀라스에 들어간다.
        /// Cinzel에는 한글이 없어서 프리텐다드를 대체 글꼴로 붙인다.
        /// </summary>
        public static TMP_FontAsset Font(Face face)
        {
            if (fonts.TryGetValue(face, out var asset) && asset != null)
                return asset;
            string file = face == Face.Bold ? "Pretendard-ExtraBold" : face == Face.Title ? "Cinzel-Bold" : "Pretendard-Medium";
            var source = Resources.Load<Font>("Fonts/" + file);
            bool latin = face == Face.Title;
            asset = source != null
                ? TMP_FontAsset.CreateFontAsset(source, latin ? 90 : 64, latin ? 9 : 7, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true)
                : null;
            if (asset == null)
            {
                Debug.LogWarning($"[Kit] 글꼴 {file}을 만들지 못해 TMP 기본 글꼴을 씁니다.");
                asset = TMP_Settings.defaultFontAsset;
            }
            else
            {
                asset.name = file;
                if (face != Face.Regular)
                    asset.fallbackFontAssetTable = new List<TMP_FontAsset> { Font(Face.Regular) };
            }
            fonts[face] = asset;
            return asset;
        }

        /// <summary>
        /// 글꼴별 재질. 빌드에 남는 셰이더 변형은 TMP 기본 자원 재질이 쓰는 것뿐이라 (없음 / OUTLINE_ON / OUTLINE_ON+UNDERLAY_ON),
        /// 그림자와 빛은 OUTLINE_ON+UNDERLAY_ON에 외곽선 두께 0으로 낸다.
        /// </summary>
        public static Material Material(Face face, Look look)
        {
            if (looks.TryGetValue((face, look), out var material) && material != null)
                return material;
            var font = Font(face);
            if (look == Look.Plain)
                return looks[(face, look)] = font.material;
            material = new Material(font.material) { name = $"{font.name} {look}" };
            material.EnableKeyword("OUTLINE_ON");
            material.EnableKeyword("UNDERLAY_ON");
            material.SetFloat("_OutlineWidth", 0f);
            if (look == Look.Shadow)
            {
                material.SetColor("_UnderlayColor", new Color(0, 0, 0, 0.6f));
                material.SetFloat("_UnderlayOffsetX", 0f);
                material.SetFloat("_UnderlayOffsetY", -0.5f);
                material.SetFloat("_UnderlayDilate", 0.1f);
                material.SetFloat("_UnderlaySoftness", 0.6f);
            }
            else
            {
                material.SetColor("_UnderlayColor", new Color(1, 1, 1, 0.55f));
                material.SetFloat("_UnderlayOffsetX", 0f);
                material.SetFloat("_UnderlayOffsetY", 0f);
                material.SetFloat("_UnderlayDilate", 0.3f);
                material.SetFloat("_UnderlaySoftness", 0.8f);
            }
            return looks[(face, look)] = material;
        }

        /// <summary>
        /// 글자 한 줄. size는 1920 기준 픽셀, spacing은 글자 사이 (em의 1/100, 목업 letter-spacing 0.18em → 18).
        /// 기본은 그림자 있는 얇은 흰 글씨 (규칙 VI). 줄바꿈 없이 넘치면 그대로 둔다.
        /// </summary>
        public static TextMeshProUGUI Label(Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, Face face = Face.Regular, Look look = Look.Shadow, float spacing = 0)
        {
            var rect = Ui.Rect(parent, "Text");
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = Font(face);
            label.fontSharedMaterial = Material(face, look);
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.characterSpacing = spacing;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = true;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        /// <summary>
        /// 칸보다 긴 글(영어 번역 등)은 min까지 글자를 줄여 칸 안에 넣고, 그래도 넘치면 말줄임표.
        /// 크기는 Label에 준 size가 최대.
        /// </summary>
        public static TextMeshProUGUI Fit(TextMeshProUGUI label, float min)
        {
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = min;
            label.enableAutoSizing = true;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        /// <summary>글자의 실제 폭 (가로로 나란히 놓을 때).</summary>
        public static float Width(TextMeshProUGUI label) => label.GetPreferredValues(label.text).x;

        // ───────────── 선과 바탕 ─────────────

        /// <summary>가로 그라데이션 그림 한 장 (stops는 위치와 알파). 배경 어둡게 깔기, 키 안내줄 바탕.</summary>
        public static Image Fade(Transform parent, string name, Color color, params (float t, float alpha)[] stops)
        {
            var image = Ui.Rect(parent, name).gameObject.AddComponent<Image>();
            image.sprite = KitArt.Fade(stops);
            image.type = Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>세로 그라데이션 그림 (t=0이 아래). 카드 아래 글자 받침, 위아래 어둡게 깔기.</summary>
        public static Image FadeUp(Transform parent, string name, Color color, params (float t, float alpha)[] stops)
        {
            var image = Ui.Rect(parent, name).gameObject.AddComponent<Image>();
            image.sprite = KitArt.FadeUp(stops);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// 흐린 배경 (목업 filter: blur + brightness). 그림을 아주 작게 줄였다가 늘려서 흐리게 한다 (셰이더 없이).
        /// 화면을 채운다. 그림이 없으면 null.
        /// </summary>
        public static RawImage Blurred(Transform parent, Sprite art, float brightness)
        {
            if (art == null)
                return null;
            // 1920 → 240 → 60으로 줄였다가 480으로 다시 키운다 (단계마다 쌍선형 보간이라 계단 없이 번진다)
            var a = RenderTexture.GetTemporary(240, 135, 0);
            var b = RenderTexture.GetTemporary(60, 34, 0);
            a.filterMode = b.filterMode = FilterMode.Bilinear;
            Graphics.Blit(art.texture, a);
            Graphics.Blit(a, b);
            var small = new RenderTexture(480, 270, 0) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            small.Create();
            Graphics.Blit(b, small);
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
            var image = Ui.Rect(parent, "Blurred").gameObject.AddComponent<RawImage>();
            image.texture = small;
            image.color = new Color(brightness, brightness, brightness, 1);
            image.raycastTarget = false;
            image.rectTransform.Fill();
            // 살짝 키워서 가장자리 번짐을 감춘다
            image.rectTransform.localScale = Vector3.one * 1.05f;
            image.gameObject.AddComponent<KitReleaseTexture>().Texture = small;
            return image;
        }

        /// <summary>
        /// 사라지는 실선 (규칙 I). 상자 테두리 대신 이것 하나로 구역을 나눈다.
        /// toRight면 왼쪽이 진하고 오른쪽으로 사라진다. TopLeft 좌표로 놓는다.
        /// </summary>
        public static Image Hairline(Transform parent, float x, float y, float width, float alpha = 0.75f, bool toRight = true, Color? color = null)
        {
            var line = toRight
                ? Fade(parent, "Hairline", (color ?? Color.white).WithAlpha(1), (0, alpha), (0.7f, alpha * 0.2f), (1, 0))
                : Fade(parent, "Hairline", (color ?? Color.white).WithAlpha(1), (0, 0), (0.3f, alpha * 0.2f), (1, alpha));
            line.rectTransform.TopLeft(x, y, width, 1);
            return line;
        }

        /// <summary>
        /// 유리 판 (목업 --glass): 짙은 남색 반투명 + 아주 옅은 테두리 + 위쪽에 사라지는 하늘빛 실선.
        /// 상자를 꼭 써야 하는 곳(분석 표, 목록 창)에만 쓴다. 크기를 정한 뒤에 부르면 테두리가 맞는다.
        /// </summary>
        public static Image Glass(Transform parent, string name, float w, float h)
        {
            var glass = Ui.Rect(parent, name).gameObject.AddComponent<Image>();
            glass.color = Ui.Hex("#0C1424").WithAlpha(0.66f);
            glass.raycastTarget = false;
            var edge = Ui.Rect(glass.transform, "Edge").gameObject.AddComponent<Image>();
            edge.sprite = KitArt.Outline(Mathf.RoundToInt(w), Mathf.RoundToInt(h), 1, 1);
            edge.color = Edge.WithAlpha(0.16f);
            edge.raycastTarget = false;
            edge.rectTransform.Fill();
            var top = Fade(glass.transform, "Top", Edge, (0, 0.5f), (0.6f, 0.12f), (1, 0));
            top.rectTransform.TopLeft(0, 0, w, 1);
            return glass;
        }

        /// <summary>
        /// 육각 알약 탭 (의뢰 게시판 분류 탭과 같은 모양). 고르면 하늘색, 아니면 남색. 폭은 글자에 맞추고 돌려준다.
        /// title이면 Cinzel 대문자, 아니면 프리텐다드.
        /// </summary>
        public static RectTransform PillTab(Transform parent, string text, bool on, Action onClick, bool title = false, float height = 34)
        {
            var tab = Ui.Rect(parent, "Tab").gameObject.AddComponent<Image>();
            tab.sprite = KitArt.Draw("hexpill", 128, 100, pen => pen.Fill(1f, 8, 0, 92, 0, 100, 50, 92, 100, 8, 100, 0, 50));
            tab.color = on ? Ui.Hex("#7CC4E2") : Ui.Hex("#1B2A44").WithAlpha(0.92f);
            var label = Label(tab.transform, text, title ? 17 : 18, on ? Ui.Hex("#0F2638") : Text, TextAlignmentOptions.Center,
                title ? Face.Title : Face.Regular, Look.Plain, spacing: title ? 12 : 0);
            float width = Width(label) + (title ? 56 : 44);
            tab.rectTransform.sizeDelta = new Vector2(width, height);
            label.rectTransform.Fill();
            if (onClick != null)
            {
                var press = tab.gameObject.AddComponent<KitPress>();
                press.Run = onClick;
                press.Label = label;
                press.Rest = label.color;
                press.Hover = on ? label.color : Cyan;
            }
            return tab.rectTransform;
        }

        /// <summary>제목 앞 길드 문장 (규칙 III). 하늘색 선 그림.</summary>
        public static Image Emblem(Transform parent, float size)
        {
            var image = Ui.Rect(parent, "Emblem").gameObject.AddComponent<Image>();
            image.sprite = KitArt.Emblem;
            image.color = Cyan;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }

        /// <summary>
        /// 화면 제목 덩어리: 왼쪽 위 문장 + 큰 얇은 제목 + 작은 부제 + 그 아래 오른쪽 끝까지 사라지는 실선.
        /// 모든 화면이 이 자리에 이 모양으로 제목을 단다.
        /// </summary>
        public static void TitleBlock(Transform layer, string title, string subtitle)
        {
            Emblem(layer, 110).rectTransform.TopLeft(41, 22, 110, 110);
            Label(layer, title, 55, Text).rectTransform.TopLeft(173, 30, 700, 66);
            // 부제는 상태(이름 · Lv · 인원)일 때만. 보이는 것을 다시 설명하는 글은 넣지 않는다 (Docs/문장_지침.md)
            if (!string.IsNullOrEmpty(subtitle))
                Label(layer, subtitle, 19, Dim).rectTransform.TopLeft(178, 96, 700, 26);
            var rule = Fade(layer, "TitleRule", Color.white, (0, 0.75f), (0.7f, 0.15f), (1, 0));
            rule.rectTransform.TopLeft(180, 142, 1740, 1);
        }

        /// <summary>마름모 표지 (규칙 V): 45도 돌린 네모. 순위·표시·구분점.</summary>
        public static Image Diamond(Transform parent, string name, Color color, float size)
        {
            var image = Ui.Rect(parent, name).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.rectTransform.localEulerAngles = new Vector3(0, 0, 45);
            return image;
        }

        /// <summary>
        /// 마름모 초상 (규칙 V): 후광 · 어두운 테두리 · 금 테두리 · 마름모로 잘린 반신 그림. bright면 금이 밝고 후광이 진하다 (나).
        /// side는 돌리기 전 네모의 한 변 (목업 .diamond의 width). 돌려주는 것은 중심 기준 RectTransform이고 위치는 부른 쪽에서 정한다.
        /// </summary>
        public static RectTransform DiamondPortrait(Transform parent, Sprite art, float side, bool bright)
        {
            var root = Ui.Rect(parent, "DiamondPortrait");
            root.sizeDelta = new Vector2(side, side);
            var halo = Ui.Rect(root, "Halo").gameObject.AddComponent<Image>();
            halo.sprite = KitArt.Glow;
            halo.color = (bright ? Ui.Hex("#FFECAA") : Gold).WithAlpha(bright ? 0.7f : 0.3f);
            halo.raycastTarget = false;
            halo.rectTransform.At(0.5f, 0.5f, 0, 0, side * 1.414f + 40, side * 1.414f + 40);

            Diamond(root, "Dark", Ui.Hex("#0C1424").WithAlpha(0.75f), side + 7);
            Diamond(root, "Gold", bright ? Ui.Hex("#FFF4C8") : Gold, side);
            var window = Diamond(root, "Window", Ui.Hex("#1C2840"), side - 5);
            window.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            if (art != null)
            {
                var image = Ui.Rect(window.transform, "Art").gameObject.AddComponent<Image>();
                image.sprite = art;
                image.preserveAspect = true;
                image.raycastTarget = false;
                var rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.localEulerAngles = new Vector3(0, 0, -45);
                float size = (side - 5) * 1.5f;
                rect.sizeDelta = new Vector2(size, size);
                // 목업처럼 그림을 화면 아래쪽으로 7% 내려 얼굴이 마름모 가운데 오게 (부모가 45도 돌아 있어 대각선으로 옮긴다)
                float drop = size * 0.07f;
                rect.anchoredPosition = new Vector2(-0.707f * drop, -0.707f * drop);
            }
            return root;
        }

        /// <summary>반짝이는 빛 점 (목업 .sparkle). 천천히 밝아졌다 흐려진다.</summary>
        public static Image Sparkle(Transform parent, float x, float y, float scale, MonoBehaviour host)
        {
            var dot = Ui.Rect(parent, "Sparkle").gameObject.AddComponent<Image>();
            dot.sprite = KitArt.Glow;
            dot.color = Cyan.WithAlpha(0.8f);
            dot.raycastTarget = false;
            dot.rectTransform.TopLeft(x - 18 * scale, y - 18 * scale, 36 * scale, 36 * scale);
            var core = Ui.Rect(dot.transform, "Core").gameObject.AddComponent<Image>();
            core.sprite = KitArt.Glow;
            core.color = Color.white;
            core.raycastTarget = false;
            core.rectTransform.Fill(0.35f, 0.35f, 0.65f, 0.65f);
            host.StartCoroutine(Twinkle(dot, UnityEngine.Random.value * 3));
            return dot;
        }

        private static IEnumerator Twinkle(Image dot, float phase)
        {
            var rect = dot.rectTransform;
            while (dot != null)
            {
                float k = 0.5f + 0.5f * Mathf.Sin((Time.unscaledTime + phase) * 1.7f);
                dot.color = Cyan.WithAlpha(0.35f + 0.55f * k);
                rect.localScale = Vector3.one * (0.8f + 0.3f * k);
                yield return null;
            }
        }

        // ───────────── 재화 줄, 키 안내줄 ─────────────

        public enum Coin { Gold, Token, Material, Renown }

        public static Image CoinMark(Transform parent, Coin coin, float size)
        {
            var image = Ui.Rect(parent, "Coin").gameObject.AddComponent<Image>();
            switch (coin)
            {
                case Coin.Gold:
                    image.sprite = KitArt.Orb(Ui.Hex("#FFF3C4"), Ui.Hex("#D9A845"), Ui.Hex("#8A5F20"), false);
                    break;
                case Coin.Token:
                    image.sprite = KitArt.Orb(Ui.Hex("#FFD0C8"), Wax, Ui.Hex("#6D1F18"), true);
                    break;
                case Coin.Renown:
                    image.sprite = KitArt.Orb(Ui.Hex("#FFF6D8"), Ui.Hex("#E9C97F"), Ui.Hex("#8A6A3A"), true);
                    break;
                default:
                    image.sprite = KitArt.Orb(Ui.Hex("#E8FAFF"), Ui.Hex("#5FB2D6"), Ui.Hex("#1F4E6B"), true);
                    break;
            }
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }

        /// <summary>
        /// 오른쪽 위 재화 띠 (목업 .wallet): 왼쪽이 뾰족하고 오른쪽으로 짙어지는 띠, 위에 가는 선, 주화 + 숫자를 오른쪽부터 나란히.
        /// value가 금색이면 gold=true. 돌려준 띠를 지우고 다시 부르면 수치가 바뀐다.
        /// </summary>
        public static RectTransform Wallet(Transform layer, params (Coin coin, string value, bool gold)[] items)
        {
            // 띠 폭은 항목에 맞춘다: 오른쪽 여백 72부터 숫자 · 주화를 왼쪽으로 쌓고, 뾰족한 머리 34만큼 더한다.
            const int h = 65;
            var band = Ui.Rect(layer, "Wallet").gameObject.AddComponent<Image>();
            band.raycastTarget = false;
            float right = 72;
            for (int i = items.Length - 1; i >= 0; i--)
            {
                var (coin, value, gold) = items[i];
                var number = Label(band.transform, value, 31, gold ? Gold : Text, TextAlignmentOptions.MidlineRight);
                float width = Width(number);
                number.rectTransform.TopRight(right, 0, width + 4, h);
                right += width + 14;
                CoinMark(band.transform, coin, 31).rectTransform.TopRight(right, (h - 31) / 2f, 31, 31);
                right += 31 + (i > 0 ? 55 : 0);
            }
            int w = Mathf.Max(280, Mathf.CeilToInt(right + 34 + 56));
            band.sprite = KitArt.Chevron(w, h, 34, (0, 0.55f), (1, 0.9f));
            band.color = Ui.Hex("#0E182A");
            band.rectTransform.TopRight(0, 31, w, h);
            var edge = Fade(band.transform, "Edge", Edge, (0, 0.22f), (1, 0.22f));
            edge.rectTransform.TopLeft(34, 0, w - 34, 1);
            return band.rectTransform;
        }

        /// <summary>
        /// 아래 키 안내줄 (규칙 X): 오른쪽으로 짙어지는 바탕 + 위 실선 + [키] 설명을 오른쪽부터. 모든 화면에 같은 자리.
        /// </summary>
        public static void KeyPrompts(Transform layer, params (string key, string label)[] items)
        {
            Prompts(layer, items.Select(i => new KeyAction { Cap = i.key, Label = i.label }).ToArray());
        }

        /// <summary>누를 수 있는 키 안내: 키를 누르거나 글자를 클릭하면 실행. Primary는 키 모양을 하늘색으로 채운다. Cap이 null이면 단축키만.</summary>
        public struct KeyAction
        {
            public string Cap, Label;
            public Key Key;
            public bool Primary;
            public Action Run;
        }

        /// <summary>키 안내줄 + 실제 동작. blocked가 참이면 (설정·일시정지 창) 키를 받지 않는다.</summary>
        public static void KeyActions(Transform layer, Func<bool> blocked, params KeyAction[] items)
        {
            var strip = Prompts(layer, items);
            var hotkeys = strip.gameObject.AddComponent<KitHotkeys>();
            hotkeys.Blocked = blocked;
            hotkeys.Items = items;
        }

        private static RectTransform Prompts(Transform layer, KeyAction[] items)
        {
            const float h = 62;
            var strip = Fade(layer, "KeyPrompts", Ui.Hex("#0A101C"), (0, 0), (0.4f, 0.75f), (1, 0.85f));
            strip.rectTransform.Fill(0, 0, 1, 0);
            strip.rectTransform.offsetMax = new Vector2(0, h);
            var top = Fade(strip.transform, "Top", Color.white, (0, 0.12f), (1, 0.12f));
            top.rectTransform.Fill(0, 1, 1, 1);
            top.rectTransform.offsetMin = new Vector2(0, -1);

            float right = 72;
            for (int i = items.Length - 1; i >= 0; i--)
            {
                var item = items[i];
                // Cap이 없으면 단축키만 받고 줄에는 그리지 않는다 (W/S처럼 같은 일을 하는 두 번째 키)
                if (item.Cap == null)
                    continue;
                float start = right;
                // 설명이 없는 키는 오른쪽 키와 짝으로 붙인다 (Q E 분류)
                var text = Label(strip.transform, item.Label ?? "", 20, Text, TextAlignmentOptions.MidlineRight, look: Look.Plain);
                if (!string.IsNullOrEmpty(item.Label))
                {
                    float width = Width(text);
                    text.rectTransform.TopRight(right, 0, width + 4, h);
                    right += width + 10;
                }

                var cap = Ui.Rect(strip.transform, "Key").gameObject.AddComponent<Image>();
                cap.color = item.Primary ? Sky : Color.white.WithAlpha(0.8f);
                cap.raycastTarget = false;
                var capText = Label(cap.transform, item.Cap, 14, item.Primary ? Ui.Hex("#0F2638") : Text, TextAlignmentOptions.Center, Face.Bold, Look.Plain);
                int capWidth = Mathf.Max(31, Mathf.CeilToInt(Width(capText) + 16));
                cap.sprite = KitArt.Outline(capWidth, 31, 15.5f, 2, item.Primary);
                cap.rectTransform.TopRight(right, (h - 31) / 2f, capWidth, 31);
                capText.rectTransform.Fill();
                right += capWidth;

                if (item.Run != null)
                {
                    var hit = Ui.Rect(strip.transform, "Hit").gameObject.AddComponent<Image>();
                    hit.color = Color.clear;
                    hit.rectTransform.TopRight(start - 12, 0, right - start + 24, h);
                    var press = hit.gameObject.AddComponent<KitPress>();
                    press.Run = item.Run;
                    press.Label = text;
                }
                int left = i - 1;
                while (left >= 0 && items[left].Cap == null)
                    left--;
                right += left >= 0 && string.IsNullOrEmpty(items[left].Label) ? 8 : 36;
            }
            return strip.rectTransform;
        }
    }

    /// <summary>화면이 사라질 때 직접 만든 렌더 텍스처를 놓아준다.</summary>
    public sealed class KitReleaseTexture : MonoBehaviour
    {
        internal RenderTexture Texture;

        private void OnDestroy()
        {
            if (Texture != null)
                Texture.Release();
            Destroy(Texture);
        }
    }

    /// <summary>키 안내 글자: 올리면 하늘색, 누르면 실행.</summary>
    public sealed class KitPress : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        internal Action Run;
        internal TextMeshProUGUI Label;
        internal Color Rest = Kit.Text, Hover = Kit.Cyan;

        public void OnPointerEnter(PointerEventData eventData) => Label.color = Hover;

        public void OnPointerExit(PointerEventData eventData) => Label.color = Rest;

        public void OnPointerClick(PointerEventData eventData)
        {
            Sound.Play("sfx_button");
            Run?.Invoke();
        }
    }

    /// <summary>키 안내줄의 단축키를 받는다.</summary>
    public sealed class KitHotkeys : MonoBehaviour
    {
        internal Func<bool> Blocked;
        internal Kit.KeyAction[] Items;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || Blocked != null && Blocked())
                return;
            foreach (var item in Items)
            {
                if (item.Run == null || item.Key == Key.None)
                    continue;
                bool pressed = keyboard[item.Key].wasPressedThisFrame
                    || item.Key == Key.Enter && keyboard.numpadEnterKey.wasPressedThisFrame;
                if (pressed)
                {
                    Sound.Play("sfx_button");
                    item.Run();
                    return;
                }
            }
        }
    }

    /// <summary>
    /// 왼쪽이 뾰족한 메뉴 띠 하나 (목업 .bar, 규칙 II · VIII). 고르면 하늘색으로 차고 글자가 흰 빛을 낸다.
    /// 마우스를 올리면 그 띠가 골라지고, 누르면 잠깐 밝게 번쩍인 뒤 실행한다.
    /// </summary>
    public sealed class KitBand : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public const int Width = 672, Height = 74, Point = 26;

        internal KitMenu Menu;
        internal int Index;
        internal Action OnClick;
        private Image fill, topLine, icon;
        private TextMeshProUGUI title, note;
        private RectTransform body;
        private float selected, target;
        private Color noteColor;
        private Color titleTint = Color.white;

        /// <summary>글자 색 (공통 메뉴의 위험한 항목은 옅은 붉은색).</summary>
        public void Tint(Color color)
        {
            titleTint = color;
            Apply(Anim.Ease(selected));
        }

        public static KitBand Create(Transform parent, string iconName, string titleText, string noteText, Color? noteTint, Action onClick)
        {
            var root = Ui.Rect(parent, "Band:" + titleText);
            root.sizeDelta = new Vector2(Width, Height);
            var band = root.gameObject.AddComponent<KitBand>();
            band.OnClick = onClick;
            // 눌리는 영역 (투명)
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;

            band.body = Ui.Rect(root, "Body");
            band.body.Fill();
            band.fill = band.body.gameObject.AddComponent<Image>();
            band.fill.sprite = KitArt.Chevron(Width, Height, Point, (0, 1f), (0.55f, 0.62f), (1, 0));
            band.fill.raycastTarget = false;

            band.topLine = Kit.Fade(band.body, "Top", Color.white, (0, 1), (1, 0));
            band.topLine.rectTransform.TopLeft(Point, 0, Width - Point, 1);
            var bottom = Kit.Fade(band.body, "Bottom", Kit.Edge, (0, 0.25f), (1, 0));
            bottom.rectTransform.TopLeft(Point, Height - 1, Width - Point, 1);

            // 아이콘이 없으면 글자를 왼쪽으로 당긴다 (공통 메뉴 틀)
            float textX = 64;
            if (!string.IsNullOrEmpty(iconName))
            {
                band.icon = Ui.Rect(band.body, "Icon").gameObject.AddComponent<Image>();
                band.icon.sprite = KitArt.Icon(iconName);
                band.icon.raycastTarget = false;
                band.icon.rectTransform.TopLeft(48, (Height - 41) / 2f, 41, 41);
                textX = 113;
            }

            band.title = Kit.Label(band.body, titleText, 32, Kit.Text);
            band.title.rectTransform.TopLeft(textX, 0, Width - textX - 40, Height);
            band.noteColor = noteTint ?? Kit.Dim;
            if (!string.IsNullOrEmpty(noteText))
            {
                band.note = Kit.Label(band.body, noteText, 18, band.noteColor, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain);
                band.note.rectTransform.TopRight(180, 0, 320, Height);
            }
            band.Apply(0);
            return band;
        }

        public void SetSelected(bool on) => target = on ? 1 : 0;

        public void OnPointerEnter(PointerEventData eventData) => Menu.Select(Index, sound: true);

        public void OnPointerClick(PointerEventData eventData) => Menu.Activate(Index);

        private void Update()
        {
            if (Mathf.Approximately(selected, target))
                return;
            selected = Mathf.MoveTowards(selected, target, Time.unscaledDeltaTime / 0.12f);
            Apply(Anim.Ease(selected));
        }

        private void Apply(float k)
        {
            // 보통: 남색 0.88 → 고름: 하늘색 0.85 (목업 .bar / .bar.sel)
            fill.color = Color.Lerp(Kit.Navy.WithAlpha(0.88f), Kit.Sky.WithAlpha(0.85f), k);
            topLine.color = Color.Lerp(Kit.Edge.WithAlpha(0.45f), Color.white, k);
            if (icon != null)
                icon.color = Color.Lerp(Ui.Hex("#DDFFFF"), Color.white, k);
            title.color = titleTint;
            var look = k > 0.5f ? Kit.Look.Glow : Kit.Look.Shadow;
            title.fontSharedMaterial = Kit.Material(Kit.Face.Regular, look);
            if (note != null)
                note.color = Color.Lerp(noteColor, noteColor == Kit.Dim ? Ui.Hex("#EAF8FF") : noteColor, k);
            body.anchoredPosition = new Vector2(10 * k, 0);
        }

        internal IEnumerator Flash()
        {
            fill.color = Color.white.WithAlpha(0.95f);
            yield return new WaitForSecondsRealtime(0.09f);
            Apply(1);
        }
    }

    /// <summary>
    /// 메뉴 띠 묶음. 하나가 늘 골라져 있고 (처음엔 맨 위), ↑↓·W/S로 옮기고 Enter·Space로 실행, Esc는 Back.
    /// Blocked가 참이면 (설정 창이 떠 있으면) 키를 받지 않는다.
    /// </summary>
    public sealed class KitMenu : MonoBehaviour
    {
        public Func<bool> Blocked;
        public Action Back;
        /// <summary>골라진 띠가 바뀌었다 (오른쪽 설명 판을 바꿀 때).</summary>
        public Action<int> OnSelect;
        private readonly List<KitBand> bands = new List<KitBand>();
        private int index = -1;
        private bool busy;

        public void Add(KitBand band)
        {
            band.Menu = this;
            band.Index = bands.Count;
            bands.Add(band);
            if (index < 0)
                Select(0, sound: false);
        }

        public void Select(int next, bool sound)
        {
            if (busy || next == index || next < 0 || next >= bands.Count)
                return;
            if (index >= 0)
                bands[index].SetSelected(false);
            index = next;
            bands[index].SetSelected(true);
            OnSelect?.Invoke(index);
            if (sound)
                Sound.Play("sfx_card_flip", "sfx_button", 0.25f);
        }

        public void Activate(int which)
        {
            if (busy || Blocked != null && Blocked())
                return;
            Select(which, sound: false);
            StartCoroutine(Run(bands[which]));
        }

        private IEnumerator Run(KitBand band)
        {
            busy = true;
            Sound.Play("sfx_button");
            yield return band.Flash();
            busy = false;
            band.OnClick?.Invoke();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || busy || Blocked != null && Blocked())
                return;
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
                Select((index - 1 + bands.Count) % bands.Count, sound: true);
            else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
                Select((index + 1) % bands.Count, sound: true);
            else if ((keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) && index >= 0)
                Activate(index);
            else if (keyboard.escapeKey.wasPressedThisFrame && Back != null)
                Back();
        }
    }
}
