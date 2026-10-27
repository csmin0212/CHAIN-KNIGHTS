using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Battle;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 덱 편성. 왼쪽 직업 탭 4개(혼자 출격하면 넷 다 쓴다), 가운데 덱 10칸과 코스트·속성 분석, 오른쪽 보유 카드.
    /// 카드를 누르면 넣고 빼고, 마우스를 올리면 왼쪽 아래에 크게 보인다. 화면 설계는 캔버스의 "S3 덱 편성".
    /// </summary>
    public sealed class DeckScreen
    {
        private const float SlotWidth = 158, SlotHeight = 224;
        private const float OwnedWidth = 120, OwnedHeight = 170;

        private enum Filter
        {
            All,
            Fire,
            Ice,
            Wind,
            Light,
            Dark,
            HighRarity,
        }

        private readonly PlayerProfile profile;
        private readonly Action<string> toast;
        private readonly Action onBack;
        private Job job;
        private Filter filter = Filter.All;

        private RectTransform jobsColumn, deckGrid, statsRow, ownedContent, preview, filterRow;
        private Text deckTitle, deckRule;

        public DeckScreen(PlayerProfile profile, Action<string> toast, Action onBack)
        {
            this.profile = profile;
            this.toast = toast;
            this.onBack = onBack;
            job = profile.MainJob;
        }

        private JobDeck Deck => profile.DeckFor(job);

        public void Build(Transform layer)
        {
            var dim = Ui.Box(layer, "Dim", Ui.Ink.WithAlpha(0.8f), 1);
            dim.rectTransform.Fill();
            dim.raycastTarget = false;

            var back = Ui.FrameButton(layer, "◀ 접수대", 17, Leave, out _);
            ((RectTransform)back.transform).At(0, 1, 110, -52, 160, 46);
            var title = Ui.Label(layer, "덱 편성", 40, Ui.Paper, TextAnchor.MiddleLeft, bold: true, serifFont: true);
            title.rectTransform.At(0, 1, 340, -52, 220, 56);
            var desc = Ui.Label(layer, "혼자 출격하면 네 직업 덱을 모두 쓴다 · 내가 고른 직업만 직접 조작", 17, Ui.Dim, TextAnchor.MiddleLeft);
            desc.rectTransform.At(0, 1, 830, -54, 760, 30);

            jobsColumn = Ui.Rect(layer, "Jobs");
            jobsColumn.At(0, 1, 214, -340, 348, 470);

            preview = Ui.Rect(layer, "Preview");
            preview.At(0, 0, 214, 200, CardWidget.Width, CardWidget.Height);
            var hint = Ui.Label(preview, "카드에 마우스를 올리면\n여기에 크게 보인다", 16, Ui.Dim, TextAnchor.MiddleCenter, serifFont: true);
            hint.lineSpacing = 1.2f;

            deckTitle = Ui.Label(layer, "", 30, Ui.GoldHi, TextAnchor.MiddleLeft, bold: true, serifFont: true);
            deckTitle.rectTransform.At(0, 1, 855, -130, 870, 40);
            deckRule = Ui.Label(layer, "", 16, Ui.Dim, TextAnchor.MiddleRight);
            deckRule.rectTransform.At(0, 1, 855, -130, 870, 40);
            deckGrid = Ui.Rect(layer, "Deck");
            deckGrid.At(0, 1, 855, -400, 870, 480);
            statsRow = Ui.Rect(layer, "Stats");
            statsRow.At(0, 1, 855, -760, 870, 200);

            BuildOwnedPanel(layer);

            var auto = Ui.FrameButton(layer, "자동 편성", 18, AutoBuild, out _);
            ((RectTransform)auto.transform).At(0, 0, 520, 72, 180, 54);
            var clear = Ui.FrameButton(layer, "비우기", 18, ClearDeck, out _);
            ((RectTransform)clear.transform).At(0, 0, 716, 72, 150, 54);
            var save = Ui.SealButton(layer, "저장", 28, Save, out _);
            ((RectTransform)save.transform).At(1, 0, -110, 92, 132, 132);

            Refresh();
        }

        private void BuildOwnedPanel(Transform layer)
        {
            var panel = Ui.Frame(layer, "Owned");
            ((RectTransform)panel.transform.parent).At(1, 1, -324, -520, 600, 800);
            var title = Ui.Label(panel.transform, "보유 카드", 24, Ui.Paper, TextAnchor.UpperLeft, bold: true, serifFont: true);
            title.rectTransform.offsetMin = new Vector2(16, 0);
            title.rectTransform.offsetMax = new Vector2(-16, -14);
            var hint = Ui.Label(panel.transform, "누르면 넣기 · 덱에 든 카드는 빼기", 14, Ui.Dim, TextAnchor.UpperRight);
            hint.rectTransform.offsetMax = new Vector2(-18, -22);

            filterRow = Ui.Rect(panel.transform, "Filters");
            filterRow.Fill(0, 1, 1, 1);
            filterRow.offsetMin = new Vector2(14, -98);
            filterRow.offsetMax = new Vector2(-14, -58);
            var row = filterRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 6;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.MiddleLeft;

            // 스크롤 목록: 보이는 창(가림) 안에서 카드 격자가 위아래로 움직인다.
            var viewport = Ui.Rect(panel.transform, "Viewport");
            viewport.Fill();
            viewport.offsetMin = new Vector2(10, 10);
            viewport.offsetMax = new Vector2(-10, -108);
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();

            ownedContent = Ui.Rect(viewport, "Content");
            ownedContent.anchorMin = new Vector2(0, 1);
            ownedContent.anchorMax = new Vector2(1, 1);
            ownedContent.pivot = new Vector2(0.5f, 1);
            ownedContent.offsetMin = ownedContent.offsetMax = Vector2.zero;
            var grid = ownedContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(OwnedWidth, OwnedHeight);
            grid.spacing = new Vector2(16, 16);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.childAlignment = TextAnchor.UpperCenter;
            ownedContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = ownedContent;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
        }

        // ───────────────────────── 다시 그리기 ─────────────────────────

        private void Refresh()
        {
            RefreshJobs();
            RefreshDeck();
            RefreshStats();
            RefreshFilters();
            RefreshOwned();
        }

        private void RefreshJobs()
        {
            Ui.Clear(jobsColumn);
            for (int i = 0; i < PlayerProfile.Jobs.Length; i++)
            {
                var tabJob = PlayerProfile.Jobs[i];
                bool selected = tabJob == job;
                var deck = profile.DeckFor(tabJob);
                string problem = DeckRules.Validate(profile, deck);

                var tab = Ui.Rect(jobsColumn, CardText.JobName(tabJob));
                tab.At(0.5f, 1, 0, -54 - i * 120, 348, 108);
                if (selected)
                {
                    var glow = Ui.Box(tab, "Glow", Ui.GoldHi.WithAlpha(0.55f), 16);
                    glow.rectTransform.Fill(inset: -5);
                    glow.raycastTarget = false;
                }
                var card = Ui.Box(tab, "Card", Ui.PanelColor, 12);
                card.rectTransform.Fill();
                if (!Art.TryApply(card, "UI/ui_panel", selected ? Color.white : new Color(0.75f, 0.75f, 0.75f), 2f))
                    card.color = selected ? Ui.Panel2 : Ui.PanelColor;

                var edge = Ui.Box(card.transform, "PortraitEdge", Ui.GoldDark, 8);
                edge.rectTransform.At(0, 0.5f, 52, 0, 80, 80);
                edge.raycastTarget = false;
                var portrait = Ui.Box(edge.transform, "Portrait", Ui.JobColor(tabJob), 6);
                portrait.rectTransform.Fill(inset: 2);
                portrait.raycastTarget = false;
                if (Art.TryApply(portrait, $"Arthurs/arthur_portrait_{Ui.JobKey(tabJob)}", Color.white))
                    portrait.preserveAspect = false;

                var name = Ui.Label(card.transform, CardText.JobName(tabJob), 23, selected ? Ui.GoldHi : Ui.Text, TextAnchor.UpperLeft, bold: true, serifFont: true);
                name.rectTransform.offsetMin = new Vector2(106, 0);
                name.rectTransform.offsetMax = new Vector2(-10, -14);
                double average = deck.CardIds.Count > 0 ? deck.CardIds.Average(id => CardCatalog.Get(id).Cost) : 0;
                var info = Ui.Label(card.transform, $"{deck.CardIds.Count}/{BattleRules.DeckSize} · 평균 코스트 {average:0.0}", 15, Ui.Dim, TextAnchor.MiddleLeft);
                info.rectTransform.offsetMin = new Vector2(106, 0);
                info.rectTransform.offsetMax = new Vector2(-10, -4);
                string role = problem != null ? "채워야 출격 가능" : tabJob == profile.MainJob ? "내가 조작" : "AI 동료";
                var roleColor = problem != null ? Ui.Danger : tabJob == profile.MainJob ? Ui.Good : Ui.Dim;
                var roleLabel = Ui.Label(card.transform, role, 14, roleColor, TextAnchor.LowerLeft, bold: true);
                roleLabel.rectTransform.offsetMin = new Vector2(106, 14);

                var captured = tabJob;
                Ui.MakeButton(card, () =>
                {
                    job = captured;
                    Refresh();
                });
            }
        }

        private void RefreshDeck()
        {
            Ui.Clear(deckGrid);
            var deck = Deck;
            int awakened = deck.CardIds.Count(id => CardCatalog.Get(id).IsAwakenedFor(job));
            deckTitle.text = $"{CardText.JobName(job)} 덱 · {deck.CardIds.Count} / {BattleRules.DeckSize}";
            deckRule.text = $"같은 이름은 1장 · 각성 카드 {awakened}장";

            for (int i = 0; i < BattleRules.DeckSize; i++)
            {
                float x = -348 + (i % 5) * 174;
                float y = 120 - (i / 5) * 240;
                if (i >= deck.CardIds.Count)
                {
                    var empty = Ui.Box(deckGrid, "Empty", Ui.Ink.WithAlpha(0.6f), 10);
                    empty.rectTransform.At(0.5f, 0.5f, x, y, SlotWidth, SlotHeight);
                    empty.raycastTarget = false;
                    var ring = Ui.Box(empty.transform, "Line", Ui.GoldDark.WithAlpha(0.6f), 10);
                    ring.rectTransform.Fill(inset: 1);
                    var hole = Ui.Box(ring.transform, "Hole", Ui.Ink, 9);
                    hole.rectTransform.Fill(inset: 2);
                    Ui.Label(empty.transform, "빈 칸", 16, Ui.GoldDark, TextAnchor.MiddleCenter);
                    continue;
                }

                int id = deck.CardIds[i];
                var def = CardCatalog.Get(id);
                int level = profile.Find(id)?.Level ?? 1;
                var card = MiniCard.Build(deckGrid, def, level, job, SlotWidth, SlotHeight, EffectLine(def, level));
                card.At(0.5f, 0.5f, x, y, SlotWidth, SlotHeight);
                MiniCard.MakeInteractive(card, () => Remove(id), () => ShowPreview(id));
            }
        }

        private string EffectLine(CardDefinition def, int level)
        {
            return string.Join("\n", CardText.DescribeSkill(def.SkillFor(job), level, def.MaxLevel).Take(2));
        }

        /// <summary>코스트 곡선과 속성 분포. 속성은 체인을 맞추기 쉬운지 한 줄로 알려 준다.</summary>
        private void RefreshStats()
        {
            Ui.Clear(statsRow);
            var defs = Deck.CardIds.Select(CardCatalog.Get).ToList();

            var curve = Ui.PaperBox(statsRow, "Curve", 6);
            curve.rectTransform.Fill(0, 0, 0.5f, 1);
            curve.rectTransform.offsetMax = new Vector2(-8, 0);
            curve.raycastTarget = false;
            double average = defs.Count > 0 ? defs.Average(d => d.Cost) : 0;
            var curveTitle = Ui.Label(curve.transform, $"코스트 곡선 · 평균 {average:0.0}", 19, Ui.PaperInk, TextAnchor.UpperLeft, bold: true, serifFont: true);
            curveTitle.rectTransform.offsetMin = new Vector2(20, 0);
            curveTitle.rectTransform.offsetMax = new Vector2(-16, -14);
            int maxCount = Math.Max(1, Enumerable.Range(1, 5).Max(c => defs.Count(d => Math.Min(d.Cost, 5) == c)));
            for (int cost = 1; cost <= 5; cost++)
            {
                int n = defs.Count(d => Math.Min(d.Cost, 5) == cost);
                float x = 54 + (cost - 1) * 76;
                float h = 96f * n / maxCount;
                var bar = Ui.Box(curve.transform, "Bar", Ui.GoldDark, 3);
                bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = new Vector2(0, 0);
                bar.rectTransform.pivot = new Vector2(0.5f, 0);
                bar.rectTransform.anchoredPosition = new Vector2(x, 36);
                bar.rectTransform.sizeDelta = new Vector2(44, Math.Max(2, h));
                bar.raycastTarget = false;
                var count = Ui.Label(curve.transform, n.ToString(), 15, Ui.PaperInk, TextAnchor.MiddleCenter, bold: true);
                count.rectTransform.At(0, 0, x, 48 + h, 44, 22);
                var label = Ui.Label(curve.transform, cost == 5 ? "5+" : cost.ToString(), 14, Ui.PaperFaint, TextAnchor.MiddleCenter);
                label.rectTransform.At(0, 0, x, 20, 44, 22);
            }

            var elements = Ui.PaperBox(statsRow, "Elements", 6);
            elements.rectTransform.Fill(0.5f, 0, 1, 1);
            elements.rectTransform.offsetMin = new Vector2(8, 0);
            elements.raycastTarget = false;
            var elementTitle = Ui.Label(elements.transform, "속성 · 체인 준비", 19, Ui.PaperInk, TextAnchor.UpperLeft, bold: true, serifFont: true);
            elementTitle.rectTransform.offsetMin = new Vector2(20, 0);
            elementTitle.rectTransform.offsetMax = new Vector2(-16, -14);
            var counts = Enum.GetValues(typeof(Element)).Cast<Element>()
                .Select(e => (element: e, n: defs.Count(d => d.Element == e)))
                .Where(x => x.n > 0)
                .OrderByDescending(x => x.n)
                .ToList();
            for (int i = 0; i < counts.Count; i++)
            {
                var (element, n) = counts[i];
                var pill = Ui.Box(elements.transform, element.ToString(), Ui.ElementColor(element), 14);
                pill.rectTransform.At(0, 1, 56 + i * 78, -78, 72, 30);
                pill.raycastTarget = false;
                var icon = Ui.Icon(pill.transform, $"Icons/icon_element_{Ui.ElementKey(element)}", 24);
                if (icon != null)
                    icon.rectTransform.At(0, 0.5f, 16, 0, 24, 24);
                var text = Ui.Label(pill.transform, $"{CardText.ElementName(element)} {n}", 15, Ui.Memo, TextAnchor.MiddleRight, bold: true);
                text.rectTransform.offsetMax = new Vector2(-10, 0);
            }
            var advice = Ui.Label(elements.transform, ChainAdvice(counts), 14, Ui.PaperFaint, TextAnchor.LowerLeft, serifFont: true);
            advice.rectTransform.offsetMin = new Vector2(20, 16);
            advice.rectTransform.offsetMax = new Vector2(-16, 0);
            advice.lineSpacing = 1.15f;
        }

        private static string ChainAdvice(List<(Element element, int n)> counts)
        {
            if (counts.Count == 0)
                return "덱이 비었습니다.";
            var (top, n) = counts[0];
            var singles = counts.Where(c => c.n == 1).Select(c => CardText.ElementName(c.element)).ToList();
            string first = n >= 3
                ? $"{CardText.ElementName(top)} {n}장: 동료가 {CardText.ElementName(top)} 체인 신호를 보내면 맞추기 쉽다."
                : "한 속성이 3장 이상이면 체인을 맞추기 쉬워진다.";
            string second = singles.Count > 0 ? $"\n{string.Join("·", singles)}은 1장뿐이라 체인을 맞추기 어렵다." : "";
            return first + second;
        }

        private void RefreshFilters()
        {
            Ui.Clear(filterRow);
            var labels = new[] { "전체", "화", "빙", "풍", "광", "암", "★4 이상" };
            for (int i = 0; i < labels.Length; i++)
            {
                var value = (Filter)i;
                bool on = value == filter;
                var chip = Ui.Box(filterRow, labels[i], on ? Ui.Gold : Ui.GoldDark, 16);
                chip.rectTransform.sizeDelta = new Vector2(i == labels.Length - 1 ? 92 : 62, 36);
                var inner = Ui.Box(chip.transform, "Inner", on ? Ui.Gold : Ui.PanelColor, 15);
                inner.rectTransform.Fill(inset: 1);
                inner.raycastTarget = false;
                Ui.Label(chip.transform, labels[i], 15, on ? Ui.Hex("#2B2114") : Ui.Text, TextAnchor.MiddleCenter, bold: true);
                Ui.MakeButton(chip, () =>
                {
                    filter = value;
                    RefreshFilters();
                    RefreshOwned();
                });
            }
        }

        private bool Passes(CardDefinition def)
        {
            switch (filter)
            {
                case Filter.Fire: return def.Element == Element.Fire;
                case Filter.Ice: return def.Element == Element.Ice;
                case Filter.Wind: return def.Element == Element.Wind;
                case Filter.Light: return def.Element == Element.Light;
                case Filter.Dark: return def.Element == Element.Dark;
                case Filter.HighRarity: return def.Rarity >= 4;
                default: return true;
            }
        }

        /// <summary>보유 카드: 이 직업이 각성하는 카드 먼저, 높은 성, 높은 코스트 순.</summary>
        private void RefreshOwned()
        {
            Ui.Clear(ownedContent);
            var deck = Deck;
            var owned = profile.Cards
                .Select(c => (owned: c, def: CardCatalog.Get(c.CardId)))
                .Where(x => Passes(x.def))
                .OrderByDescending(x => x.def.IsAwakenedFor(job))
                .ThenByDescending(x => x.def.Rarity)
                .ThenByDescending(x => x.def.Cost)
                .ThenBy(x => x.def.Id);
            int shown = 0;
            foreach (var (card, def) in owned)
            {
                int id = card.CardId;
                bool inDeck = deck.CardIds.Contains(id);
                var mini = MiniCard.Build(ownedContent, def, card.Level, job, OwnedWidth, OwnedHeight);
                if (inDeck)
                {
                    MiniCard.Shade(mini);
                    MiniCard.Badge(mini, "덱");
                }
                if (card.Copies > 1)
                {
                    var copies = Ui.Label(mini, $"×{card.Copies}", 13, Ui.GoldHi, TextAnchor.LowerRight, bold: true);
                    copies.rectTransform.offsetMin = new Vector2(0, 26);
                    copies.rectTransform.offsetMax = new Vector2(-8, 0);
                }
                MiniCard.MakeInteractive(mini, () => Toggle(id), () => ShowPreview(id));
                shown++;
            }
            if (shown == 0)
                Ui.Label(ownedContent, "조건에 맞는 카드가 없습니다", 16, Ui.Dim, TextAnchor.UpperCenter);
        }

        /// <summary>왼쪽 아래 미리보기: 이 직업이 쓸 때의 실제 카드 (각성 여부와 레벨 수치 그대로).</summary>
        private void ShowPreview(int id)
        {
            Ui.Clear(preview);
            var def = CardCatalog.Get(id);
            var instance = new CardInstance(0, def, profile.Find(id)?.Level ?? 1);
            var card = CardWidget.Build(preview, instance, job, false, true, () => { });
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;
            foreach (var graphic in card.GetComponentsInChildren<Graphic>())
                graphic.raycastTarget = false;
        }

        // ───────────────────────── 조작 ─────────────────────────

        private void Toggle(int id)
        {
            if (Deck.CardIds.Contains(id))
            {
                Remove(id);
                return;
            }
            string problem = DeckRules.CanAdd(profile, Deck, id);
            if (problem != null)
            {
                toast(problem);
                return;
            }
            Deck.CardIds.Add(id);
            Sound.Play("sfx_card_play", volume: 0.6f);
            Refresh();
        }

        private void Remove(int id)
        {
            Deck.CardIds.Remove(id);
            Refresh();
        }

        private void AutoBuild()
        {
            Deck.CardIds = DeckRules.AutoBuild(profile, job);
            toast($"{CardText.JobName(job)} 덱을 자동으로 채웠습니다");
            Refresh();
        }

        private void ClearDeck()
        {
            Deck.CardIds.Clear();
            Refresh();
        }

        private void Save()
        {
            ProfileStore.Save(profile);
            Sound.Play("sfx_stamp", "sfx_card_play");
            string problem = DeckRules.ValidateAll(profile);
            toast(problem == null ? "저장했습니다" : $"저장했습니다 · {problem}");
        }

        private void Leave()
        {
            ProfileStore.Save(profile);
            onBack();
        }
    }
}
