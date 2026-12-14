using System;
using System.Collections.Generic;
using ChainKnights.Core.Cards;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ChainKnights.Client.UI
{
    /// <summary>
    /// 코드로 uGUI를 만드는 도우미이자 UI 스타일 시스템. 규칙은 Docs/UI_스타일.md.
    /// 톤은 Docs/아트_컨셉.md "모험가 길드의 서류": 차콜 바탕에 황동 선, 양피지에 잉크 글씨, 결정의 순간은 봉랍과 도장.
    /// 그림 에셋(Assets/Resources/Art)이 있으면 그림을 쓰고, 없으면 도형으로 대신한다.
    /// </summary>
    public static class Ui
    {
        /// <summary>
        /// 입력 칸 글 + 아직 조합 중인 한글. Enter가 IME 확정보다 먼저 오면 마지막 글자(예: 「가렌」의 「렌」)가 빠지고,
        /// 한 글자만 쳤을 때는 빈 칸으로 보여 「모험가」가 되던 일 (2026-11-19).
        /// </summary>
        public static string WithIme(string text)
        {
            string composing = "";
            try { composing = Input.compositionString ?? ""; }
            catch (System.InvalidOperationException) { }
            return (text ?? "") + composing;
        }

        // ───────────── 색 ─────────────

        public static readonly Color Ink = Hex("#15161B");
        public static readonly Color PanelColor = Hex("#202127");
        public static readonly Color Panel2 = Hex("#2B2C34");
        public static readonly Color Gold = Hex("#E0B64A");
        public static readonly Color GoldHi = Hex("#F4D67B");
        public static readonly Color GoldDark = Hex("#8A6A3A");
        public static readonly Color Paper = Hex("#EFE3C8");
        public static readonly Color Memo = Hex("#F4EAD2");
        public static readonly Color PaperInk = Hex("#3B3226");
        public static readonly Color PaperFaint = Hex("#7A6A50");
        public static readonly Color Wax = Hex("#C8352B");
        public static readonly Color WaxDark = Hex("#6D1F18");
        public static readonly Color Text = Hex("#F2EFE8");
        public static readonly Color Dim = Hex("#9A9AA6");
        /// <summary>하이라이트 (의뢰서 강조, 신규 표시). 갈바테인의 핑크.</summary>
        public static readonly Color Pink = Hex("#FF7BA3");
        public static readonly Color Good = Hex("#7CCF95");
        public static readonly Color HpGreen = Hex("#5FB37A");
        public static readonly Color HpWarn = Hex("#E0A93B");
        public static readonly Color HpLow = Hex("#C8553D");
        public static readonly Color Danger = Hex("#E2735A");
        /// <summary>1px 선. 플레이트와 홈의 테두리.</summary>
        public static readonly Color Line = Color.white.WithAlpha(0.14f);
        /// <summary>글자 밑에 깔 잉크색 상자.</summary>
        public static readonly Color InkPlate = Hex("#14151B").WithAlpha(0.92f);

        // ───────────── 글꼴 ─────────────

        public const int Display = 56, H1 = 40, H2 = 28, H3 = 21, Body = 17, Small = 14, Caption = 12;
        public const int Margin = 24, Padding = 16, Gap = 8;

        private static Font sans;
        private static Font serif;
        private static Font strong;
        private static Font banner;

        /// <summary>본문·수치·버튼 글꼴. Noto Sans KR이 OS에 있으면 그것, 없으면 맑은 고딕.</summary>
        public static Font Sans => sans != null ? sans : sans = Resources.Load<Font>("Fonts/Pretendard-Medium") ?? Font.CreateDynamicFontFromOSFont(new[] { "Pretendard", "Noto Sans KR", "Noto Sans CJK KR", "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Arial" }, 32);

        public static Font Strong => strong != null ? strong : strong = Resources.Load<Font>("Fonts/Pretendard-Black") ?? Resources.Load<Font>("Fonts/Pretendard-ExtraBold") ?? Sans;

        public static Font BannerFont => banner != null ? banner : banner = Resources.Load<Font>("Fonts/Cinzel-Bold") ?? Serif;

        public static string CharacterName(Job job)
        {
            switch (job)
            {
                case Job.Warrior: return "가렌";
                case Job.Guardian: return "이샤";
                case Job.Mage: return "뤼미에르";
                case Job.Priest: return "셀린";
                default: return "마르그리트";
            }
        }

        /// <summary>제목·카드 이름·양피지 글꼴. Noto Serif KR이 OS에 있으면 그것, 없으면 바탕.
        /// 웹(WebGL)은 OS 글꼴을 못 읽어 글자가 통째로 안 나오므로 들어 있는 Pretendard를 쓴다.</summary>
        public static Font Serif => serif != null ? serif : serif = Application.platform == RuntimePlatform.WebGLPlayer
            ? Sans
            : Font.CreateDynamicFontFromOSFont(new[] { "Noto Serif KR", "Noto Serif CJK KR", "Batang", "바탕", "AppleMyungjo", "Malgun Gothic" }, 32);

        public static Color ElementColor(Element element)
        {
            switch (element)
            {
                case Element.Fire: return Hex("#D9583B");
                case Element.Ice: return Hex("#4C9BD6");
                case Element.Wind: return Hex("#4FA36B");
                case Element.Light: return Hex("#E3B53B");
                default: return Hex("#8A72C4");
            }
        }

        public static Color JobColor(Job job)
        {
            switch (job)
            {
                case Job.Warrior: return Hex("#D9583B");
                case Job.Guardian: return Hex("#4C9BD6");
                case Job.Mage: return Hex("#8A72C4");
                case Job.Priest: return Hex("#E3B53B");
                default: return Hex("#7A7D8C");
            }
        }

        public static string ElementKey(Element element) => element.ToString().ToLowerInvariant();

        public static string JobKey(Job job) => job.ToString().ToLowerInvariant();

        public static Color HpColor(float ratio) => ratio > 0.5f ? HpGreen : ratio > 0.25f ? HpWarn : HpLow;

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            return color;
        }

        public static Color WithAlpha(this Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        // ───────────── 캔버스 ─────────────

        public static Canvas CreateCanvas(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            // 창 비율이 어떻든 1920×1080이 통째로 들어가게 (남는 쪽은 배경이 채운다). 화면 요소는 SafeArea 안에 둔다.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return canvas;
        }

        /// <summary>캔버스 가운데의 1920×1080 영역. 모든 화면 요소의 부모. 바탕 그림만 캔버스 전체를 채운다.</summary>
        public static RectTransform SafeArea(Canvas canvas)
        {
            var safe = Rect(canvas.transform, "SafeArea");
            safe.At(0.5f, 0.5f, 0, 0, 1920, 1080);
            return safe;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        // ───────────── 자리 잡기 ─────────────

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>부모를 비율(0~1)로 채운다. inset만큼 안쪽으로 들인다.</summary>
        public static RectTransform Fill(this RectTransform rect, float xMin = 0, float yMin = 0, float xMax = 1, float yMax = 1, float inset = 0)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            return rect;
        }

        /// <summary>부모를 채우되 네 변을 따로 들인다 (왼쪽, 아래, 오른쪽, 위).</summary>
        public static RectTransform Inset(this RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        /// <summary>부모의 기준점(anchor, 0~1)에서 (x, y)만큼 떨어진 곳에 w×h 크기로 놓는다. 중심 기준.</summary>
        public static RectTransform At(this RectTransform rect, float anchorX, float anchorY, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(anchorX, anchorY);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        /// <summary>왼쪽 위 모서리 기준으로 놓는다 (x는 오른쪽으로, y는 아래로 양수). 줄 맞추기에 쓴다.</summary>
        public static RectTransform TopLeft(this RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        /// <summary>오른쪽 위 모서리 기준으로 놓는다 (x는 왼쪽으로, y는 아래로 양수).</summary>
        public static RectTransform TopRight(this RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(1, 1);
            rect.anchoredPosition = new Vector2(-x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        /// <summary>왼쪽 아래 모서리 기준 (x는 오른쪽으로, y는 위로 양수).</summary>
        public static RectTransform BottomLeft(this RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 0);
            rect.pivot = new Vector2(0, 0);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        /// <summary>오른쪽 아래 모서리 기준 (x는 왼쪽으로, y는 위로 양수).</summary>
        public static RectTransform BottomRight(this RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(1, 0);
            rect.anchoredPosition = new Vector2(-x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        public static RectTransform Rotate(this RectTransform rect, float degrees)
        {
            rect.localEulerAngles = new Vector3(0, 0, degrees);
            return rect;
        }

        // ───────────── 상자, 플레이트, 종이 ─────────────

        public static Image Box(Transform parent, string name, Color color, int radius = 12)
        {
            var image = Rect(parent, name).gameObject.AddComponent<Image>();
            image.sprite = UiSprites.Rounded(radius);
            image.type = Image.Type.Sliced;
            image.color = color;
            return image;
        }

        /// <summary>
        /// 플레이트: 차콜 + 1px 황동 어둠 선. 목록 행, 작은 패널, 버튼 바탕.
        /// 돌려주는 Image(테두리)에 내용을 바로 붙이면 된다. 채움은 "Fill" 자식.
        /// </summary>
        public static Image Plate(Transform parent, string name, float alpha = 0.92f, int radius = 12, Color? fill = null, Color? line = null)
        {
            var outer = Box(parent, name, line ?? Line, radius);
            var inner = Box(outer.transform, "Fill", (fill ?? PanelColor).WithAlpha(alpha), Mathf.Max(1, radius - 1));
            inner.rectTransform.Fill(inset: 1);
            inner.raycastTarget = false;
            return outer;
        }

        /// <summary>
        /// 황동 테두리 차콜 패널 (ui_panel). 화면의 큰 틀에만 쓴다. 안쪽 영역(내용을 넣는 곳)을 돌려준다.
        /// fill이나 border를 따로 주면 그림 대신 그 색의 도형으로 그린다.
        /// </summary>
        public static Image Frame(Transform parent, string name, Color? fill = null, Color? border = null, int radius = 12, int borderWidth = 1)
        {
            var outer = Box(parent, name, border ?? Line, radius);
            var inner = Box(outer.transform, "Inner", fill ?? PanelColor.WithAlpha(0.92f), Mathf.Max(1, radius - borderWidth));
            inner.rectTransform.Fill(inset: borderWidth);
            inner.raycastTarget = false;
            return inner;
        }

        /// <summary>양피지 (ui_panel_paper). 글을 적는 종이.</summary>
        public static Image PaperBox(Transform parent, string name, int radius = 4)
        {
            var image = Box(parent, name, Paper, radius);
            Art.TryApply(image, "UI/ui_panel_paper", Color.white, 2f);
            return image;
        }

        /// <summary>
        /// 길드 종이 한 장. 전용 그림(ui_quest_paper, ui_tag_paper, ui_memo_note)이 오면 그것을,
        /// 아직이면 양피지 그림이나 색 상자로 대신한다.
        /// </summary>
        public static Image GuildPaper(Transform parent, string name, string artName, Color fallback, int radius = 4)
        {
            var image = Box(parent, name, fallback, radius);
            if (!Art.TryApply(image, "UI/" + artName, Color.white, 2f) && fallback == Paper)
                Art.TryApply(image, "UI/ui_panel_paper", Color.white, 3f);
            return image;
        }

        /// <summary>어두운 덮개. 화면 전환, 모달 뒤.</summary>
        public static Image Backdrop(Transform parent, float alpha, bool blockClicks = false)
        {
            var dim = Box(parent, "Backdrop", Ink.WithAlpha(alpha), 1);
            // 안전 영역 밖(16:10 창의 위아래 띠)까지 덮는다.
            dim.rectTransform.Fill(inset: -600);
            dim.raycastTarget = blockClicks;
            return dim;
        }

        public enum Side
        {
            Top,
            Bottom,
            Left,
            Right,
        }

        /// <summary>
        /// 스크림: 한쪽 변에서 color로 시작해 반대쪽으로 투명해지는 그라데이션. 그림 위에 글을 올릴 때 깐다.
        /// side는 진한 쪽. 크기는 호출한 쪽에서 잡는다.
        /// </summary>
        public static Image Scrim(Transform parent, string name, Color color, Side side)
        {
            var image = Rect(parent, name).gameObject.AddComponent<Image>();
            bool horizontal = side == Side.Left || side == Side.Right;
            image.sprite = UiSprites.Gradient(horizontal);
            image.type = Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            if (side == Side.Top)
                image.rectTransform.localScale = new Vector3(1, -1, 1);
            else if (side == Side.Right)
                image.rectTransform.localScale = new Vector3(-1, 1, 1);
            return image;
        }

        /// <summary>1px 가로줄.</summary>
        public static Image Rule(Transform parent, float x, float y, float width, Color? color = null)
        {
            var rule = Box(parent, "Rule", color ?? Line, 1);
            rule.rectTransform.TopLeft(x, y, width, 1);
            rule.raycastTarget = false;
            return rule;
        }

        /// <summary>황동 압정 (ui_pin). 종이 위에 꽂는다.</summary>
        public static Image Pin(Transform parent, float x, float y, float size = 22)
        {
            var pin = Rect(parent, "Pin").gameObject.AddComponent<Image>();
            pin.rectTransform.At(0.5f, 1, x, y, size, size);
            pin.raycastTarget = false;
            if (!Art.TryApply(pin, "UI/ui_pin", Color.white))
            {
                pin.sprite = UiSprites.Circle;
                pin.color = GoldDark;
                var head = Circle(pin.transform, "Head", Gold);
                head.rectTransform.Fill(inset: 3);
                head.raycastTarget = false;
            }
            return pin;
        }

        /// <summary>
        /// 고무 도장 (ui_stamp_ring + 글자). 연계, 격파, 완료, 랭크 표시.
        /// 반환값은 도장 전체 (회전, 크기 연출용).
        /// </summary>
        public static RectTransform Stamp(Transform parent, string text, Color color, float size, int fontSize)
        {
            var ring = Rect(parent, "Stamp").gameObject.AddComponent<Image>();
            ring.rectTransform.sizeDelta = new Vector2(size, size);
            ring.raycastTarget = false;
            if (!Art.TryApply(ring, "UI/ui_stamp_ring", color))
            {
                ring.sprite = UiSprites.Ring(10);
                ring.color = color;
            }
            var label = Label(ring.transform, text, fontSize, color, TextAnchor.MiddleCenter, bold: true, serifFont: true);
            label.rectTransform.Fill(inset: size * 0.12f);
            return ring.rectTransform;
        }

        public static Image Circle(Transform parent, string name, Color color)
        {
            var image = Rect(parent, name).gameObject.AddComponent<Image>();
            image.sprite = UiSprites.Circle;
            image.color = color;
            return image;
        }

        /// <summary>45도 돌린 작은 네모. 메뉴 표시, 구분점.</summary>
        public static Image Diamond(Transform parent, Color color, float size)
        {
            var mark = Box(parent, "Diamond", color, 1);
            mark.rectTransform.sizeDelta = new Vector2(size, size);
            mark.rectTransform.Rotate(45);
            mark.raycastTarget = false;
            return mark;
        }

        /// <summary>아이콘 그림. 없으면 null (호출한 쪽에서 글자로 대신한다).</summary>
        public static Image Icon(Transform parent, string path, float size)
        {
            var sprite = Art.Get(path);
            if (sprite == null)
                return null;
            var image = Rect(parent, "Icon").gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }

        /// <summary>황동 주화 (ui_cost_coin, 없으면 카드 코스트 배지).</summary>
        public static Image Coin(Transform parent, float size, bool filled = true)
        {
            var coin = Rect(parent, "Coin").gameObject.AddComponent<Image>();
            coin.rectTransform.sizeDelta = new Vector2(size, size);
            coin.raycastTarget = false;
            bool emptyArt = !filled && Art.TryApply(coin, "UI/ui_cost_gem_empty", Color.white);
            if (!emptyArt && !Art.TryApply(coin, "UI/ui_cost_gem", Color.white))
            {
                coin.sprite = UiSprites.Gem;
                coin.color = Hex("#8FD9F5");
            }
            if (!filled && !emptyArt)
                coin.color = coin.color.WithAlpha(0.22f);
            coin.preserveAspect = true;
            return coin;
        }

        /// <summary>초상화: 1px 선 안에 직업 색 바탕, 그림이 있으면 그림. 등록증과 파티 칸이 같이 쓴다.</summary>
        public static Image Portrait(Transform parent, Job job, float size, int radius = 4)
        {
            var edge = Box(parent, "PortraitEdge", GoldDark, radius);
            edge.rectTransform.sizeDelta = new Vector2(size, size);
            edge.raycastTarget = false;
            var portrait = Box(edge.transform, "Portrait", JobColor(job), Mathf.Max(1, radius - 1));
            portrait.rectTransform.Fill(inset: 1);
            portrait.raycastTarget = false;
            if (Art.TryApply(portrait, $"Arthurs/arthur_portrait_{JobKey(job)}", Color.white))
                portrait.preserveAspect = false;
            else
                Label(portrait.transform, CardText.JobName(job).Substring(0, 1), (int)(size * 0.4f), Ink, TextAnchor.MiddleCenter, bold: true);
            return edge;
        }

        /// <summary>
        /// 캐릭터 그림 창. 전신 그림(Characters/arthur_full_{job})이 있으면 투명 배경 그대로 세우고,
        /// 없으면 카드 공용 그림을 금선 액자 안에 크게 넣는다 (얼굴이 위에 오게 위를 맞춰 자른다).
        /// 돌려주는 Rect는 창 전체. 숨 쉬는 움직임은 호출한 쪽에서 붙인다.
        /// </summary>
        public static RectTransform Figure(Transform parent, Job job, float w, float h, out Image image, bool bust = false, string expression = "", bool clerk = false)
        {
            string key = JobKey(job);
            var window = Rect(parent, "Figure");
            window.sizeDelta = new Vector2(w, h);
            string stem = clerk ? $"Characters/npc_clerk_{(bust ? "bust" : "full")}" : $"Characters/arthur_{(bust ? "bust" : "full")}_{key}";
            string suffix = string.IsNullOrEmpty(expression) ? "" : "_" + expression;
            var full = Art.Get(stem + suffix) ?? Art.Get(stem);
            image = Rect(window, "Image").gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            if (full != null)
            {
                image.sprite = full;
                image.preserveAspect = true;
                image.rectTransform.Fill();
                return window;
            }
            var frame = Box(window, "Frame", Gold.WithAlpha(0.75f), 6);
            frame.rectTransform.Fill();
            frame.raycastTarget = false;
            var mask = Rect(window, "Mask");
            mask.Fill(inset: 1);
            mask.gameObject.AddComponent<RectMask2D>();
            image.transform.SetParent(mask, false);
            var art = Art.Get($"Cards/card_art_{key}") ?? Art.Get($"Cards/card_art_{key}_fire");
            if (art != null)
            {
                image.sprite = art;
                float scale = Mathf.Max(w / art.rect.width, h / art.rect.height) * 1.12f;
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 1);
                image.rectTransform.pivot = new Vector2(0.5f, 1);
                image.rectTransform.anchoredPosition = new Vector2(0, 30);
                image.rectTransform.sizeDelta = new Vector2(art.rect.width * scale, art.rect.height * scale);
            }
            else
            {
                image.color = JobColor(job);
                image.rectTransform.Fill();
            }
            var fade = Scrim(mask, "Fade", Ink.WithAlpha(0.95f), Side.Bottom);
            fade.rectTransform.Fill(0, 0, 1, 0.4f);
            return window;
        }

        // ───────────── 글자 ─────────────

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false, bool serifFont = false)
        {
            var label = Rect(parent, "Label").gameObject.AddComponent<Text>();
            label.font = serifFont ? Serif : bold ? Strong : Sans;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = bold && (serifFont || Strong == Sans) ? FontStyle.Bold : FontStyle.Normal;
            label.color = color;
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = true;
            label.raycastTarget = false;
            label.rectTransform.Fill();
            return label;
        }

        /// <summary>화면 제목·카드 이름: 굵은 고딕. 세리프는 문서와 영문 배너에만 쓴다.</summary>
        public static Text Heading(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
            => Label(parent, text, size, color, anchor, bold: true);

        public static Text Banner(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var label = Label(parent, text, size, color, anchor);
            label.font = BannerFont;
            label.fontStyle = FontStyle.Bold;
            return label;
        }

        /// <summary>수치 (Sans Bold).</summary>
        public static Text Number(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
            => Label(parent, text, size, color, anchor, bold: true);

        /// <summary>이름 띠: 잉크색 바탕에 황동 세리프 글씨 (카드 이름).</summary>
        public static Text Pill(Transform parent, string text, int size, out Image background)
        {
            background = Box(parent, "Plate", InkPlate, 3);
            var line = Box(background.transform, "Line", GoldDark.WithAlpha(0.8f), 1);
            line.rectTransform.Fill(0, 0, 1, 0);
            line.rectTransform.offsetMax = new Vector2(0, 1);
            line.raycastTarget = false;
            var label = Heading(background.transform, text, size, GoldHi, TextAnchor.MiddleCenter);
            label.rectTransform.Fill(inset: 2);
            return label;
        }

        public static Outline AddOutline(this Graphic graphic, float alpha = 0.85f, float distance = 2)
        {
            var outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, alpha);
            outline.effectDistance = new Vector2(distance, -distance);
            return outline;
        }

        public static Shadow AddShadow(this Graphic graphic, float alpha = 0.55f, float distance = 4)
        {
            var shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, alpha);
            shadow.effectDistance = new Vector2(distance, -distance);
            return shadow;
        }

        /// <summary>섹션 제목: 황동 글씨 + 오른쪽으로 이어지는 선. size가 Small보다 크면 세리프 제목.</summary>
        public static Text Section(Transform parent, string text, float x, float y, float width, int size = Small)
        {
            bool heading = size > Small;
            var label = heading ? Heading(parent, text, size, GoldHi) : Label(parent, text, size, Gold, TextAnchor.MiddleLeft, bold: true);
            float height = size + 10;
            label.rectTransform.TopLeft(x, y, width, height);
            float textWidth = text.Length * size * (heading ? 0.92f : 1.02f) + 14;
            Rule(parent, x + textWidth, y + height / 2, Mathf.Max(0, width - textWidth));
            return label;
        }

        /// <summary>
        /// 화면 머리: 왼쪽 위 뒤로 버튼, 제목(H1), 부제(Small). 높이 110.
        /// backText가 null이면 뒤로 버튼을 만들지 않는다.
        /// </summary>
        public static RectTransform Header(Transform layer, string title, string subtitle, string backText, Action onBack)
        {
            var header = Rect(layer, "Header");
            header.Fill(0, 1, 1, 1);
            header.offsetMin = new Vector2(0, -110);
            var scrim = Scrim(header, "Scrim", Ink.WithAlpha(0.96f), Side.Top);
            scrim.rectTransform.Fill();
            float x = 24;
            if (backText != null)
            {
                var back = FrameButton(header, backText, Body, onBack, out _);
                ((RectTransform)back.transform).TopLeft(24, 26, 150, 44);
                x = 198;
            }
            var titleLabel = Heading(header, title, H1, GoldHi);
            titleLabel.rectTransform.TopLeft(x, 18, 900, 56);
            titleLabel.AddShadow(0.7f, 2);
            if (!string.IsNullOrEmpty(subtitle))
            {
                var sub = Label(header, subtitle, Small, Dim);
                sub.rectTransform.TopLeft(x + 2, 76, 1200, 22);
                sub.AddShadow(0.6f, 1);
            }
            return header;
        }

        // ───────────── 버튼 ─────────────

        /// <summary>
        /// 누를 수 있게 한다. 호버하면 살짝 커지고(fx), 누르면 작아진다. 비활성은 흐려진다.
        /// glow를 주면 호버할 때 그 Graphic의 알파가 1로 올라간다 (테두리 밝히기, 플레이트 떠오르기).
        /// </summary>
        public static Button MakeButton(Image target, Action onClick, Graphic glow = null, float hoverScale = 1.03f, bool sound = true, RectTransform feedbackTarget = null)
        {
            var button = target.gameObject.AddComponent<Button>();
            target.raycastTarget = true;
            button.targetGraphic = target;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(1.12f, 1.12f, 1.12f, 1);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.8f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            var fx = target.gameObject.AddComponent<ButtonFx>();
            fx.Glow = glow;
            fx.HoverScale = hoverScale;
            fx.FeedbackTarget = feedbackTarget;
            button.onClick.AddListener(() =>
            {
                if (sound)
                    Sound.Play("sfx_button");
                onClick?.Invoke();
            });
            return button;
        }

        /// <summary>고스트 버튼: 플레이트 + 글자. 호버하면 테두리가 황동으로 밝아진다. 보통 버튼은 전부 이것.</summary>
        public static Button FrameButton(Transform parent, string text, int size, Action onClick, out Text label)
        {
            var outer = Box(parent, text, Line, 22);
            var glow = Box(outer.transform, "Glow", GoldHi, 22);
            glow.rectTransform.Fill();
            glow.raycastTarget = false;
            glow.color = GoldHi.WithAlpha(0);
            var inner = Box(outer.transform, "Fill", PanelColor.WithAlpha(0.96f), 21);
            inner.rectTransform.Fill(inset: 1);
            inner.raycastTarget = false;
            label = Label(outer.transform, text, size, Text, TextAnchor.MiddleCenter, bold: true);
            label.rectTransform.Fill(inset: 4);
            return MakeButton(outer, onClick, glow);
        }

        /// <summary>주요 버튼: 황동 채움에 잉크 글씨. 결정은 아니지만 가장 먼저 누를 버튼 (다시 하기, 뽑기).</summary>
        public static Button PrimaryButton(Transform parent, string text, int size, Action onClick, out Text label)
        {
            var fill = Box(parent, text, Gold, 22);
            var glow = Box(fill.transform, "Glow", GoldHi, 22);
            glow.rectTransform.Fill();
            glow.raycastTarget = false;
            glow.color = GoldHi.WithAlpha(0);
            var edge = Box(fill.transform, "Edge", Hex("#2B2114").WithAlpha(0.35f), 5);
            edge.rectTransform.Fill(0, 0, 1, 0);
            edge.rectTransform.offsetMax = new Vector2(0, 2);
            edge.raycastTarget = false;
            label = Label(fill.transform, text, size, Hex("#2B2114"), TextAnchor.MiddleCenter, bold: true);
            label.rectTransform.Fill(inset: 4);
            return MakeButton(fill, onClick, glow);
        }

        /// <summary>
        /// 메뉴 버튼: 글자만 있고 왼쪽에 황동 마름모. 호버하면 플레이트가 떠오르며 오른쪽으로 8px 밀린다.
        /// 메인 메뉴 같은 세로 목록에 쓴다. sub는 제목 아래 작은 설명 (null이면 한 줄).
        /// </summary>
        public static Button MenuButton(Transform parent, string title, string sub, Action onClick, out Text titleLabel)
        {
            var root = Rect(parent, title).gameObject.AddComponent<Image>();
            root.color = Color.clear;
            var plate = Plate(root.transform, "Hover", 0.9f, 4);
            plate.rectTransform.Fill();
            plate.raycastTarget = false;
            var plateGroup = plate.gameObject.AddComponent<CanvasGroup>();
            plateGroup.alpha = 0;
            plateGroup.blocksRaycasts = false;
            var mark = Diamond(root.transform, GoldDark, 9);
            mark.rectTransform.At(0, 0.5f, 26, sub != null ? 6 : 0, 9, 9).Rotate(45);
            var markHi = Diamond(mark.transform, GoldHi, 9);
            markHi.rectTransform.Fill();
            markHi.rectTransform.localEulerAngles = Vector3.zero;
            markHi.color = GoldHi.WithAlpha(0);
            titleLabel = Heading(root.transform, title, H2, Text);
            titleLabel.rectTransform.Inset(52, sub != null ? 30 : 0, 16, 2);
            titleLabel.AddShadow(0.6f, 2);
            if (sub != null)
            {
                var subLabel = Label(root.transform, sub, Small, Dim);
                subLabel.rectTransform.Inset(54, 6, 16, 0);
                subLabel.rectTransform.anchorMax = new Vector2(1, 0);
                subLabel.rectTransform.offsetMax = new Vector2(-16, 28);
                subLabel.AddShadow(0.6f, 1);
            }
            var button = MakeButton(root, onClick, null, 1.015f);
            var fx = root.GetComponent<ButtonFx>();
            fx.GlowGroup = plateGroup;
            fx.GlowExtra = markHi;
            fx.HoverShift = new Vector2(8, 0);
            fx.HoverTint = titleLabel;
            fx.HoverTintColor = GoldHi;
            return button;
        }

        /// <summary>칩 / 탭: 각진 플레이트. 선택은 황동 채움에 잉크 글씨.</summary>
        public static Button Chip(Transform parent, string text, bool selected, Action onClick, float width, float height = 32)
        {
            int radius = Mathf.CeilToInt(height / 2);
            var outer = Box(parent, text, selected ? Gold : Line, radius);
            outer.rectTransform.sizeDelta = new Vector2(width, height);
            var glow = Box(outer.transform, "Glow", GoldHi, radius);
            glow.rectTransform.Fill();
            glow.raycastTarget = false;
            glow.color = GoldHi.WithAlpha(0);
            var inner = Box(outer.transform, "Fill", selected ? Gold : PanelColor.WithAlpha(0.96f), radius - 1);
            inner.rectTransform.Fill(inset: 1);
            inner.raycastTarget = false;
            Label(outer.transform, text, Small, selected ? Hex("#2B2114") : Text, TextAnchor.MiddleCenter, bold: true);
            return MakeButton(outer, onClick, selected ? null : glow, 1.02f);
        }

        /// <summary>
        /// 봉랍 도장 버튼 (ui_wax_seal). 확정, 출격, 저장처럼 결정을 내리는 버튼에만 쓴다.
        /// 그림이 없으면 빨간 원 두 겹으로 그린다.
        /// </summary>
        public static Button SealButton(Transform parent, string text, int size, Action onClick, out Text label)
        {
            return RoundButton(parent, text, size, Wax, onClick, out label);
        }

        /// <summary>
        /// 둥근 버튼 (괴밀아의 패스·전투개시): 어두운 테 + 색 얼굴 + 흰 글자. 전투의 패스(파랑)와 확정(빨강).
        /// 그림(ui_round_button_*)이 오면 그것을 쓴다.
        /// </summary>
        public static Button RoundButton(Transform parent, string text, int size, Color face, Action onClick, out Text label)
        {
            var rim = Circle(parent, text, Hex("#0C0D12").WithAlpha(0.95f));
            string art = face == Wax ? "UI/ui_round_button_red" : "UI/ui_round_button_blue";
            if (!Art.TryApply(rim, art, Color.white))
            {
                var faceImage = Circle(rim.transform, "Face", face);
                faceImage.rectTransform.Fill(inset: 4);
                faceImage.raycastTarget = false;
                var ring = Rect(rim.transform, "Ring").gameObject.AddComponent<Image>();
                ring.sprite = UiSprites.Ring(5);
                ring.color = Color.white.WithAlpha(0.35f);
                ring.rectTransform.Fill(inset: 7);
                ring.raycastTarget = false;
            }
            rim.preserveAspect = true;
            label = Label(rim.transform, text, size, Color.white, TextAnchor.MiddleCenter, bold: true);
            label.AddOutline(0.6f, 1.5f);
            return MakeButton(rim, onClick, null, 1.06f);
        }

        /// <summary>말풍선 (ui_speech_bubble). 왼쪽 아래 꼬리. 아군 신호에 쓴다.</summary>
        public static Image Bubble(Transform parent, string name)
        {
            // v1 말풍선 그림은 양피지이므로 문서 밖에서는 쓰지 않는다.
            var bubble = Box(parent, name, Color.white, 12);
            if (Art.TryApply(bubble, "UI/ui_speech_bubble", Color.white))
            {
                bubble.raycastTarget = false;
                return bubble;
            }
            var tail = Rect(bubble.transform, "Tail").gameObject.AddComponent<Image>();
            tail.sprite = UiSprites.SpeechTail;
            tail.rectTransform.At(0, 0, 32, -6, 24, 20);
            tail.raycastTarget = false;
            bubble.raycastTarget = false;
            return bubble;
        }

        // ───────────── HP 바 ─────────────

        /// <summary>
        /// HP 바: 1px 선 + 어두운 홈 + 채움. 깎인 만큼 밝은 잔상이 천천히 따라온다 (피해가 눈에 남게).
        /// 채움 Image를 돌려준다. SetBar로 비율을 바꾼다.
        /// </summary>
        public static Image Bar(Transform parent, Color fill)
        {
            var rim = Box(parent, "Bar", GoldDark.WithAlpha(0.75f), 3);
            rim.rectTransform.Fill();
            rim.raycastTarget = false;
            var groove = Box(rim.transform, "Groove", Hex("#0B0C10"), 2);
            groove.rectTransform.Fill(inset: 1);
            groove.raycastTarget = false;
            var ghost = Box(groove.transform, "Ghost", Paper.WithAlpha(0.7f), 2);
            ghost.rectTransform.Fill(inset: 1);
            ghost.raycastTarget = false;
            var fillImage = Box(groove.transform, "Fill", fill, 2);
            fillImage.rectTransform.Fill(inset: 1);
            fillImage.raycastTarget = false;
            var sheen = Box(fillImage.transform, "Sheen", Color.white.WithAlpha(0.14f), 1);
            sheen.rectTransform.Fill(0, 0.55f, 1, 1, 1);
            sheen.raycastTarget = false;
            var trail = groove.gameObject.AddComponent<BarGhost>();
            trail.Fill = fillImage.rectTransform;
            trail.Ghost = ghost.rectTransform;
            return fillImage;
        }

        public static void SetBar(Image fill, float ratio)
        {
            var rect = fill.rectTransform;
            rect.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1);
            fill.color = HpColor(ratio);
            fill.enabled = ratio > 0.001f;
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
        }
    }

    /// <summary>
    /// 버튼 반응. 호버하면 살짝 커지고 glow가 밝아지며, 누르면 작아진다.
    /// 메뉴 버튼은 HoverShift만큼 밀리고 HoverTint 글자가 HoverTintColor로 바뀐다.
    /// </summary>
    public sealed class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public float HoverScale = 1.03f;
        public float PressScale = 0.97f;
        public RectTransform FeedbackTarget;
        public float GlowAlpha = 1f;
        public Graphic Glow;
        public Graphic GlowExtra;
        public CanvasGroup GlowGroup;
        public Vector2 HoverShift;
        public Text HoverTint;
        public Color HoverTintColor;

        private RectTransform rect;
        private Selectable selectable;
        private bool hover, press, selected, placed;
        private Vector3 baseScale = Vector3.one;
        private Vector2 basePosition;
        private Color baseTint;
        private float glow;
        private float punch, punchTime, punchDuration;

        private void Awake()
        {
            rect = (RectTransform)transform;
            selectable = GetComponent<Selectable>();
        }

        private void Start()
        {
            if (FeedbackTarget != null)
                rect = FeedbackTarget;
            baseScale = rect.localScale;
            basePosition = rect.anchoredPosition;
            if (HoverTint != null)
                baseTint = HoverTint.color;
            placed = true;
        }

        /// <summary>잠깐 튕긴다 (확정 소리와 함께). amount가 음수면 눌리는 쪽.</summary>
        public void Punch(float amount, float duration)
        {
            punch = amount;
            punchTime = 0;
            punchDuration = duration;
        }

        private void Update()
        {
            if (!placed)
                return;
            bool enabled = selectable == null || selectable.IsActive() && selectable.IsInteractable();
            if (!enabled)
                hover = press = selected = false;
            bool highlighted = hover || selected;
            float k = 1 - Mathf.Exp(-16 * Time.unscaledDeltaTime);
            // HoverScale이 1이면 크기는 건드리지 않는다 (다른 연출이 크기를 움직이는 대상: 적 그림 등).
            bool scales = HoverScale != 1f || punchDuration > 0;
            float scale = !enabled || HoverScale == 1f ? 1 : press ? PressScale : highlighted ? HoverScale : 1;
            if (punchDuration > 0)
            {
                punchTime += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(punchTime / punchDuration);
                scale += punch * Mathf.Sin(t * Mathf.PI);
                if (t >= 1)
                    punchDuration = 0;
            }
            if (scales)
                rect.localScale = Vector3.Lerp(rect.localScale, baseScale * scale, k);
            if (HoverShift != Vector2.zero)
                rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, basePosition + (highlighted && enabled ? HoverShift : Vector2.zero), k);

            float target = highlighted && enabled ? 1 : 0;
            glow = Mathf.Lerp(glow, target, k);
            if (Glow != null)
                Glow.color = Glow.color.WithAlpha(glow * GlowAlpha);
            if (GlowExtra != null)
                GlowExtra.color = GlowExtra.color.WithAlpha(glow);
            if (GlowGroup != null)
                GlowGroup.alpha = glow;
            if (HoverTint != null)
                HoverTint.color = Color.Lerp(baseTint, HoverTintColor, glow);
        }

        public void OnPointerEnter(PointerEventData eventData) => hover = true;

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            press = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                press = true;
        }

        public void OnPointerUp(PointerEventData eventData) => press = false;

        public void OnSelect(BaseEventData eventData) => selected = true;

        public void OnDeselect(BaseEventData eventData) => selected = false;

        private void OnDisable()
        {
            hover = press = selected = false;
            glow = 0;
            punchDuration = 0;
            if (!placed)
                return;
            if (HoverScale != 1f)
                rect.localScale = baseScale;
            if (HoverShift != Vector2.zero)
                rect.anchoredPosition = basePosition;
            if (Glow != null) Glow.color = Glow.color.WithAlpha(0);
            if (GlowExtra != null) GlowExtra.color = GlowExtra.color.WithAlpha(0);
            if (GlowGroup != null) GlowGroup.alpha = 0;
            if (HoverTint != null) HoverTint.color = baseTint;
        }
    }

    /// <summary>HP 바의 잔상: 채움이 줄면 밝은 띠가 잠깐 남았다가 천천히 따라 줄어든다. 늘어나면 바로 맞춘다.</summary>
    public sealed class BarGhost : MonoBehaviour
    {
        public RectTransform Fill;
        public RectTransform Ghost;
        private float wait;

        private void Update()
        {
            if (Fill == null || Ghost == null)
                return;
            float target = Fill.anchorMax.x;
            float current = Ghost.anchorMax.x;
            if (target >= current)
            {
                Ghost.anchorMax = new Vector2(target, 1);
                wait = 0.35f;
                return;
            }
            wait -= Time.deltaTime;
            if (wait > 0)
                return;
            Ghost.anchorMax = new Vector2(Mathf.MoveTowards(current, target, Time.deltaTime * 0.9f), 1);
        }
    }

    /// <summary>
    /// 그림 에셋. Assets/Resources/Art/ 아래에 Docs/에셋_목록.md의 파일 이름대로 넣으면 자동으로 쓰인다.
    /// 없으면 null을 돌려주고, 화면은 도형(임시 그래픽)으로 그린다.
    /// </summary>
    public static class Art
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string path)
        {
            if (!cache.TryGetValue(path, out var sprite))
            {
                sprite = Resources.Load<Sprite>("Art/" + path);
                cache[path] = sprite;
            }
            return sprite;
        }

        /// <summary>
        /// 그림이 있으면 그림을 얹고 true. 흰색 계열 그림은 tint로 물들인다.
        /// borderScale은 9-slice 테두리를 몇 배 얇게 그릴지 (작은 칸에 큰 테두리 그림을 쓸 때).
        /// </summary>
        public static bool TryApply(Image image, string path, Color tint, float borderScale = 1f)
        {
            var sprite = Get(path);
            if (sprite == null)
                return false;
            image.sprite = sprite;
            bool sliced = sprite.border != Vector4.zero;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = sliced ? borderScale : 1f;
            image.preserveAspect = !sliced;
            image.color = tint;
            return true;
        }
    }
}
