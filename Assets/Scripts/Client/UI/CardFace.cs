using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.UI
{
    /// <summary>
    /// 카드 한 장을 숫자로 요약한 것. 손패에서 읽어야 할 것은 코스트 · 종류 · 속성 · 숫자 넷뿐이다 (Docs/아트_컨셉.md "카드 v2").
    /// Prefix는 대상("전체", "아군"), Number는 큰 숫자, Chips는 지속 턴이나 부가 효과("3T", "드로우 +1").
    /// </summary>
    public sealed class CardSummary
    {
        public string Prefix = "";
        public string Number = "";
        public Color NumberColor = Color.white;
        public readonly List<string> Chips = new List<string>();
    }

    /// <summary>
    /// 카드 앞면 v2 (괴밀아 손패 문법): 왼쪽 위 종류 메달 · 오른쪽 위 COST · 얼굴 그림 · 왼쪽 아래 속성 글자 · 아래 큰 숫자 판.
    /// 손패(230×322)와 목록용 작은 카드가 같은 그림을 크기만 줄여 쓴다. 테두리 색은 성(★).
    /// </summary>
    public static class CardFace
    {
        public const float BaseWidth = 230, BaseHeight = 322;

        public sealed class Options
        {
            public int Level = 1;
            public Job ViewerJob = Job.None;
            public bool Selected;
            /// <summary>숫자 판 대신 보여줄 글 (공개 연출에서 누가 냈는지).</summary>
            public string Owner;
            /// <summary>그림 위를 가로지르는 띠 ("코스트 부족", "선택 완료"). null이면 없음.</summary>
            public string Strip;
            public Color StripColor = Color.clear;
            /// <summary>레벨 칩을 보여줄지 (목록에서는 보여주고, 손패에서는 뺀다).</summary>
            public bool ShowLevel = true;
        }

        public static readonly Color Good = Ui.Hex("#6FD39A");
        public static readonly Color Buff = Ui.Hex("#F0C560");
        public static readonly Color Guard = Ui.Hex("#6FB6F0");
        public static readonly Color Bad = Ui.Hex("#C98BE0");

        /// <summary>성에 따른 테두리 색: ★1~2 은, ★3 금, ★4 밝은 금, ★5 흰 금.</summary>
        public static Color RarityColor(int rarity)
        {
            switch (rarity)
            {
                case 1:
                case 2: return Ui.Hex("#AEB3C0");
                case 3: return Ui.Hex("#C9A96E");
                case 4: return Ui.Hex("#E6C98A");
                default: return Ui.Hex("#F6E7BF");
            }
        }

        public static Color CategoryColor(SkillCategory category)
        {
            switch (category)
            {
                case SkillCategory.Physical: return Ui.Hex("#E05A3B");
                case SkillCategory.Magic: return Ui.Hex("#8A72C4");
                case SkillCategory.Support: return Ui.Hex("#E3B53B");
                case SkillCategory.Defense: return Ui.Hex("#4C9BD6");
                case SkillCategory.Heal: return Ui.Hex("#4FA36B");
                default: return Ui.Hex("#B46BC4");
            }
        }

        public static string CategoryName(SkillCategory category) => CardText.CategoryName(category);

        public static string CategoryIcon(SkillCategory category)
        {
            string kind = $"Icons/icon_kind_{category.ToString().ToLowerInvariant()}";
            return Art.Get(kind) != null ? kind : $"Icons/icon_skill_{category.ToString().ToLowerInvariant()}";
        }

        /// <summary>스킬을 큰 숫자 하나와 칩 몇 개로 줄인다. 첫 번째 수치 효과가 숫자, 나머지는 칩.</summary>
        public static CardSummary Summarize(CardSkill skill, int level, int maxLevel)
        {
            var summary = new CardSummary();
            var effects = skill.Effects;
            var primary = effects.FirstOrDefault(e => IsNumeric(e.Kind)) ?? effects.FirstOrDefault();
            if (primary == null)
                return summary;

            int value = primary.ValueAt(level, maxLevel);
            summary.Prefix = TargetWord(primary.Target, primary.Kind);
            switch (primary.Kind)
            {
                case EffectKind.Damage:
                    summary.Number = value.ToString("N0");
                    break;
                case EffectKind.Heal:
                    summary.Number = $"+{value:N0}";
                    summary.NumberColor = Good;
                    break;
                case EffectKind.HealOverTime:
                    summary.Number = $"+{value:N0}";
                    summary.NumberColor = Good;
                    summary.Chips.Add(L.F("card.everyTurn", primary.Turns));
                    break;
                case EffectKind.DamageUp:
                    summary.Number = $"+{value:N0}";
                    summary.NumberColor = Buff;
                    summary.Chips.Add(L.T("card.dmgUp"));
                    break;
                case EffectKind.DefenseUp:
                    summary.Number = $"+{value:N0}";
                    summary.NumberColor = Guard;
                    summary.Chips.Add(L.T("card.defUp"));
                    break;
                case EffectKind.DamageDown:
                    summary.Number = $"−{value:N0}";
                    summary.NumberColor = Bad;
                    summary.Chips.Add(L.T("card.dmgDown"));
                    break;
                case EffectKind.DefenseDown:
                    summary.Number = $"−{value:N0}";
                    summary.NumberColor = Bad;
                    summary.Chips.Add(L.T("card.defDown"));
                    break;
                case EffectKind.Poison:
                    summary.Number = value.ToString("N0");
                    summary.NumberColor = Bad;
                    summary.Chips.Add(L.T("card.poison"));
                    break;
                case EffectKind.Draw:
                    summary.Number = $"+{primary.BaseValue}";
                    summary.Chips.Add(L.T("card.draw"));
                    break;
                case EffectKind.Stun:
                    summary.Number = primary.Chance.ToString("P0");
                    summary.Chips.Add(L.T("card.stun"));
                    break;
                case EffectKind.HealBoost:
                    summary.Number = $"+{primary.Chance:P0}";
                    summary.NumberColor = Good;
                    summary.Chips.Add(L.T("card.healUp"));
                    break;
                default:
                    summary.Number = primary.Chance > 0 ? primary.Chance.ToString("P0") : value.ToString("N0");
                    break;
            }
            if (primary.Turns > 0 && primary.Kind != EffectKind.HealOverTime)
                summary.Chips.Add($"{primary.Turns}T");

            foreach (var extra in effects.Where(e => e != primary))
                summary.Chips.Add(ChipText(extra, extra.ValueAt(level, maxLevel)));
            return summary;
        }

        private static bool IsNumeric(EffectKind kind)
        {
            switch (kind)
            {
                case EffectKind.Damage:
                case EffectKind.Heal:
                case EffectKind.HealOverTime:
                case EffectKind.DamageUp:
                case EffectKind.DefenseUp:
                case EffectKind.DamageDown:
                case EffectKind.DefenseDown:
                case EffectKind.Poison:
                    return true;
                default:
                    return false;
            }
        }

        private static string TargetWord(EffectTarget target, EffectKind kind)
        {
            switch (target)
            {
                case EffectTarget.AllEnemies: return L.T("card.all");
                case EffectTarget.AllAllies: return L.T("card.allies");
                case EffectTarget.AllySingle: return L.T("card.ally");
                case EffectTarget.Self: return kind == EffectKind.Draw ? "" : L.T("card.self");
                default: return "";
            }
        }

        private static string ChipText(SkillEffect effect, int value)
        {
            string turns = effect.Turns > 0 ? $" {effect.Turns}T" : "";
            switch (effect.Kind)
            {
                case EffectKind.Damage: return $"{TargetWord(effect.Target, effect.Kind)}{value:N0}".Trim();
                case EffectKind.Heal: return L.F("chip.heal", value);
                case EffectKind.HealOverTime: return L.F("chip.regen", value);
                case EffectKind.DamageUp: return L.F("chip.dmgUp", value, turns);
                case EffectKind.DefenseUp: return L.F("chip.defUp", value, turns);
                case EffectKind.DamageDown: return L.F("chip.dmgDown", value, turns);
                case EffectKind.DefenseDown: return L.F("chip.defDown", value, turns);
                case EffectKind.Poison: return L.F("chip.poison", value, turns);
                case EffectKind.Draw: return L.F("chip.draw", effect.BaseValue);
                case EffectKind.CritRateUp: return L.F("chip.crit", effect.Chance.ToString("P0"));
                case EffectKind.Stun: return L.F("chip.stun", effect.Chance.ToString("P0"));
                case EffectKind.Lifesteal: return L.F("chip.lifesteal", effect.Chance.ToString("P0"));
                case EffectKind.HealBoost: return L.F("chip.healUp", turns);
                default: return effect.Kind.ToString();
            }
        }

        // ───────────── 그리기 ─────────────

        /// <summary>
        /// 카드 앞면. 크기는 w×h (230×322 기준으로 비례해서 줄인다). 돌려주는 root 아래 "Body" Image에 버튼을 붙이면 된다.
        /// </summary>
        public static RectTransform Build(Transform parent, CardDefinition def, float w, float h, Options o)
        {
            float s = w / BaseWidth;
            int Px(float v) => Mathf.Max(8, Mathf.RoundToInt(v * s));
            bool awakened = def.IsAwakenedFor(o.ViewerJob);
            var rarity = RarityColor(def.Rarity);

            var root = Ui.Rect(parent, def.NameKo);
            root.sizeDelta = new Vector2(w, h);

            if (o.Selected)
            {
                var glow = Ui.Box(root, "Selected", Ui.GoldHi.WithAlpha(0.6f), Px(14));
                glow.rectTransform.Fill(inset: -8 * s);
                glow.raycastTarget = false;
                glow.gameObject.AddComponent<CardPulse>();
            }
            else if (awakened)
            {
                var glow = Ui.Box(root, "Awaken", Ui.GoldHi.WithAlpha(0.35f), Px(12));
                glow.rectTransform.Fill(inset: -4 * s);
                glow.raycastTarget = false;
            }
            if (def.Rarity >= 5)
            {
                var shine = Ui.Box(root, "Shine", Color.white.WithAlpha(0.35f), Px(12));
                shine.rectTransform.Fill(inset: -2 * s);
                shine.raycastTarget = false;
            }

            // 테두리(성 색) + 몸통
            var edge = Ui.Box(root, "Edge", rarity, Px(10));
            edge.rectTransform.Fill();
            edge.raycastTarget = false;
            var body = Ui.Box(root, "Body", Ui.Hex("#15161B"), Px(8));
            body.rectTransform.Fill(inset: 3 * s);

            // 그림: 숫자 판 위까지 꽉 채운다. 얼굴이 위쪽에 오도록 위를 맞춰 자른다.
            float plateHeight = 56 * s;
            var window = Ui.Rect(body.transform, "Art");
            window.Inset(3 * s, plateHeight + 2 * s, 3 * s, 3 * s);
            // 기울인 카드(손패 부채꼴)에서도 창 모양대로 잘리게 스텐실 마스크를 쓴다 (RectMask2D는 축 정렬 사각형만 자른다)
            var windowMask = window.gameObject.AddComponent<Image>();
            windowMask.sprite = UiSprites.Rounded(Px(6));
            windowMask.type = Image.Type.Sliced;
            windowMask.raycastTarget = false;
            window.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            float windowWidth = w - 12 * s, windowHeight = h - 6 * s - plateHeight - 8 * s;
            Illustration(window, def, windowWidth, windowHeight);
            var fade = Ui.Scrim(window, "Fade", Ui.Ink.WithAlpha(0.85f), Ui.Side.Bottom);
            fade.rectTransform.Fill(0, 0, 1, 0.34f);

            // The authored frame sits above the illustration and below live medals, COST and numbers.
            string frameName = def.Rarity >= 5 ? "prism" : def.Rarity >= 3 ? "gold" : "silver";
            var frame = Ui.Icon(body.transform, $"Cards/card_frame_{frameName}", w);
            if (frame != null)
            {
                frame.rectTransform.Fill(inset: -3 * s);
                var tint = def.Rarity == 4 ? new Color(1.15f, 1.12f, 1.04f, 1) : Color.white;
                Art.TryApply(frame, $"Cards/card_frame_{frameName}", tint, 2f / s);
                frame.preserveAspect = false;
                edge.color = Color.clear;
            }

            // 왼쪽 위: 종류 메달
            float medalSize = 46 * s;
            var medal = Ui.Circle(body.transform, "Medal", Ui.Hex("#0F1015").WithAlpha(0.92f));
            medal.rectTransform.At(0, 1, 9 * s + medalSize / 2, -(9 * s + medalSize / 2), medalSize, medalSize);
            medal.raycastTarget = false;
            var ring = Ui.Rect(medal.transform, "Ring").gameObject.AddComponent<Image>();
            ring.sprite = UiSprites.Ring(8);
            ring.color = CategoryColor(def.Category);
            ring.rectTransform.Fill(inset: -1);
            ring.raycastTarget = false;
            bool authoredMedal = Art.Get($"Icons/icon_kind_{def.Category.ToString().ToLowerInvariant()}") != null;
            float kindSize = authoredMedal ? medalSize : medalSize * 0.62f;
            var kindIcon = Ui.Icon(medal.transform, CategoryIcon(def.Category), kindSize);
            if (kindIcon != null)
                kindIcon.rectTransform.At(0.5f, 0.5f, 0, 0, kindSize, kindSize);
            else
                Ui.Label(medal.transform, CategoryName(def.Category), Px(13), Color.white, TextAnchor.MiddleCenter, bold: true);

            // 오른쪽 위: COST
            var costPlate = Ui.Box(body.transform, "Cost", Ui.Hex("#0F1015").WithAlpha(0.9f), Px(6));
            costPlate.rectTransform.At(1, 1, -(8 * s + 29 * s), -(8 * s + 25 * s), 58 * s, 50 * s);
            costPlate.raycastTarget = false;
            var costLine = Ui.Box(costPlate.transform, "Line", rarity.WithAlpha(0.6f), 1);
            costLine.rectTransform.Fill(0, 0, 1, 0);
            costLine.rectTransform.offsetMax = new Vector2(0, 1);
            costLine.raycastTarget = false;
            var costCaption = Ui.Label(costPlate.transform, "COST", Px(9), Ui.GoldHi, TextAnchor.UpperCenter, bold: true);
            costCaption.rectTransform.Inset(0, 0, 0, 4 * s);
            var costNumber = Ui.Number(costPlate.transform, def.Cost.ToString(), Px(28), Color.white, TextAnchor.LowerCenter);
            costNumber.rectTransform.Inset(0, 1 * s, 0, 10 * s);
            costNumber.AddOutline(0.7f, 1);

            // 위 가운데: 성
            var stars = Ui.Label(body.transform, CardText.Stars(def.Rarity), Px(11), rarity, TextAnchor.UpperCenter);
            stars.rectTransform.Inset(60 * s, 0, 60 * s, 10 * s);
            stars.AddOutline(0.9f, 1);

            // 그림 아래: 속성 글자 + 이름
            float glyph = 34 * s;
            var element = Ui.Circle(body.transform, "Element", Ui.ElementColor(def.Element));
            element.rectTransform.At(0, 0, 9 * s + glyph / 2, plateHeight + 6 * s + glyph / 2, glyph, glyph);
            element.raycastTarget = false;
            var elementRim = Ui.Rect(element.transform, "Rim").gameObject.AddComponent<Image>();
            elementRim.sprite = UiSprites.Ring(6);
            elementRim.color = Color.white.WithAlpha(0.55f);
            elementRim.rectTransform.Fill();
            elementRim.raycastTarget = false;
            var elementLetter = Ui.Number(element.transform, CardText.ElementGlyph(def.Element), Px(17), Color.white, TextAnchor.MiddleCenter);
            elementLetter.AddOutline(0.8f, 1);

            string nameText = awakened ? def.Name + " <color=#E6C98A>◆</color>" : def.Name;
            // 한국어 10자, 영어 「Frost Wyrm Fang」 16자쯤이 한 줄에 들어가게 (더 길면 한 단계 더)
            int nameSize = def.Name.Length > 20 ? Px(11) : def.Name.Length > 13 ? Px(12) : def.Name.Length > 9 ? Px(13) : Px(15);
            var name = Ui.Label(body.transform, nameText, nameSize, Color.white, TextAnchor.LowerLeft, bold: true);
            // 그래도 칸을 넘는 긴 이름(영어 「Windward Knightblade」 · 「Grimoire of Radiance」)은 글자를 줄여 한 줄에 넣는다
            name.resizeTextForBestFit = true;
            name.resizeTextMaxSize = nameSize;
            name.resizeTextMinSize = Px(8);
            name.horizontalOverflow = HorizontalWrapMode.Wrap;
            name.rectTransform.Inset(9 * s + glyph + 6 * s, plateHeight + 7 * s, 8 * s, 0);
            name.rectTransform.anchorMax = new Vector2(1, 0);
            name.rectTransform.offsetMax = new Vector2(-8 * s, plateHeight + 7 * s + glyph);
            name.AddShadow(0.9f, 2);

            // 아래: 숫자 판
            var plate = Ui.Box(body.transform, "Plate", Ui.Hex("#0E0F14").WithAlpha(0.94f), Px(5));
            plate.rectTransform.Inset(3 * s, 3 * s, 3 * s, 0);
            plate.rectTransform.anchorMax = new Vector2(1, 0);
            plate.rectTransform.offsetMax = new Vector2(-3 * s, plateHeight);
            plate.raycastTarget = false;
            var plateLine = Ui.Box(plate.transform, "Line", rarity.WithAlpha(0.5f), 1);
            plateLine.rectTransform.Fill(0, 1, 1, 1);
            plateLine.rectTransform.offsetMin = new Vector2(0, -1);
            plateLine.raycastTarget = false;

            if (o.Owner != null)
            {
                var owner = Ui.Label(plate.transform, o.Owner, Px(16), Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);
                owner.rectTransform.Fill(inset: 4 * s);
            }
            else
            {
                var summary = Summarize(def.SkillFor(o.ViewerJob), o.Level, def.MaxLevel);
                float x = 10 * s;
                if (summary.Prefix.Length > 0)
                {
                    var prefix = Ui.Label(plate.transform, summary.Prefix, Px(12), Ui.Dim, TextAnchor.MiddleLeft, bold: true);
                    prefix.rectTransform.Inset(x, 0, 0, 0);
                    x += summary.Prefix.Length * 12 * s + 6 * s;
                }
                var number = Ui.Number(plate.transform, summary.Number, Px(30), summary.NumberColor, TextAnchor.MiddleLeft);
                number.rectTransform.Inset(x, 0, 0, 0);
                number.AddOutline(0.8f, 1);

                // 칩: 숫자 오른쪽 남는 자리에 들어가는 만큼만. 앞쪽 칩(지속 턴)이 우선이고, 작은 카드에서는 레벨만.
                float numberWidth = summary.Number.Length * 16.5f * s;
                float available = (w - 6 * s) - (x + numberWidth + 10 * s) - 8 * s;
                float ChipWidth(string text) => text.Length * 7.2f * s + 10 * s;
                var shown = new List<string>();
                float used = o.ShowLevel ? ChipWidth($"Lv{o.Level}") + 4 * s : 0;
                if (s >= 0.62f)
                {
                    foreach (var chip in summary.Chips)
                    {
                        float width = ChipWidth(chip) + 4 * s;
                        if (used + width > available)
                            break;
                        shown.Add(chip);
                        used += width;
                    }
                }
                var order = new List<(string text, bool level)>();
                if (o.ShowLevel)
                    order.Add(($"Lv{o.Level}", true));
                for (int i = shown.Count - 1; i >= 0; i--)
                    order.Add((shown[i], false));
                float right = 8 * s;
                foreach (var (text, level) in order)
                {
                    float chipWidth = ChipWidth(text);
                    var chip = Ui.Box(plate.transform, "Chip", level ? Ui.Hex("#1C1D25") : Ui.Hex("#2B2C34"), Px(3));
                    chip.rectTransform.At(1, 0.5f, -(right + chipWidth / 2), 0, chipWidth, 18 * s);
                    chip.raycastTarget = false;
                    Ui.Label(chip.transform, text, Px(10), level ? Ui.Dim : Ui.Text, TextAnchor.MiddleCenter, bold: !level);
                    right += chipWidth + 4 * s;
                }
            }

            // 상태 띠 (코스트 부족, 선택 완료)
            if (!string.IsNullOrEmpty(o.Strip))
            {
                var strip = Ui.Box(root, "Strip", o.StripColor, 1);
                strip.rectTransform.Fill(0, 0.58f, 1, 0.58f);
                strip.rectTransform.offsetMin = new Vector2(0, -13 * s);
                strip.rectTransform.offsetMax = new Vector2(0, 13 * s);
                strip.raycastTarget = false;
                var stripText = Ui.Label(strip.transform, o.Strip, Px(13), Color.white, TextAnchor.MiddleCenter, bold: true);
                stripText.AddShadow(0.6f, 1);
            }
            return root;
        }

        /// <summary>
        /// 카드 일러스트. 찾는 순서: card_{번호} → card_art_{직업}_{속성} → card_art_{직업}.
        /// 그림은 창을 꽉 채우도록 키우고(cover) 위를 맞춰 아래를 자른다. 없으면 속성 색 배경 + 직업 문장.
        /// </summary>
        public static void Illustration(RectTransform window, CardDefinition def, float windowWidth, float windowHeight)
        {
            string job = def.Job == Job.None ? "none" : Ui.JobKey(def.Job);
            string element = Ui.ElementKey(def.Element);
            foreach (var path in new[] { $"Cards/card_{def.Id}", $"Cards/card_art_{job}_{element}", $"Cards/card_art_{job}" })
            {
                var sprite = Art.Get(path);
                if (sprite == null)
                    continue;
                var art = Ui.Rect(window, "Illustration").gameObject.AddComponent<Image>();
                art.sprite = sprite;
                art.raycastTarget = false;
                float scale = Mathf.Max(windowWidth / sprite.rect.width, windowHeight / sprite.rect.height);
                art.rectTransform.anchorMin = art.rectTransform.anchorMax = new Vector2(0.5f, 1);
                art.rectTransform.pivot = new Vector2(0.5f, 1);
                art.rectTransform.anchoredPosition = Vector2.zero;
                art.rectTransform.sizeDelta = new Vector2(sprite.rect.width * scale, sprite.rect.height * scale);
                return;
            }

            float s = windowWidth / (BaseWidth - 12);
            var color = Ui.ElementColor(def.Element);
            var back = Ui.Box(window, "Back", Color.Lerp(color, Ui.Ink, 0.55f), 2);
            back.rectTransform.Fill();
            back.raycastTarget = false;
            var light = Ui.Circle(window, "Light", Color.Lerp(color, Color.white, 0.15f).WithAlpha(0.55f));
            light.rectTransform.At(0.5f, 0.55f, 0, 0, 230 * s, 230 * s);
            light.raycastTarget = false;
            var watermark = Ui.Icon(window, $"Icons/icon_element_{element}", 150 * s);
            if (watermark != null)
            {
                watermark.rectTransform.At(1, 0, -30 * s, 40 * s, 150 * s, 150 * s).Rotate(-18);
                watermark.color = Color.white.WithAlpha(0.16f);
            }
            float size = (def.Job == Job.None ? 128 : 104) * s;
            var figure = def.Job == Job.None
                ? Ui.Icon(window, "Enemies/enemy_golem", size)
                : Ui.Icon(window, $"Icons/icon_job_{job}", size);
            if (figure != null)
            {
                figure.rectTransform.At(0.5f, 0.55f, 0, 0, size, size);
                if (def.Job == Job.None)
                    figure.color = Color.Lerp(Color.white, color, 0.45f);
                figure.AddShadow();
            }
            else
            {
                Ui.Label(window, CardText.JobName(def.Job), Mathf.RoundToInt(26 * s), Ui.Text, TextAnchor.MiddleCenter, bold: true);
            }
        }
    }

    /// <summary>고른 카드 뒤의 빛이 천천히 숨 쉬듯 밝아졌다 어두워진다.</summary>
    public sealed class CardPulse : MonoBehaviour
    {
        private Image image;
        private Color baseColor;

        private void Start()
        {
            image = GetComponent<Image>();
            baseColor = image.color;
        }

        private void Update()
        {
            if (image != null)
                image.color = baseColor.WithAlpha(0.35f + 0.3f * (0.5f + 0.5f * Mathf.Sin(Time.time * 4f)));
        }
    }
}
