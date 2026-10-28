using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Battle;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 덱 편성. 왼쪽 직업 탭 4개(혼자 출격하면 넷 다 쓴다)와 미리보기, 가운데 덱 10칸과 코스트·속성 분석, 오른쪽 보유 카드.
    /// 카드를 누르면 넣고 빼고, 마우스를 올리면 왼쪽 아래에 크게 보인다. 모양 규칙은 Docs/UI_스타일.md.
    /// </summary>
    public sealed class DeckScreen
    {
        // 화면 자리 (1920×1080 기준, 왼쪽 위에서 잰다)
        private const float Margin = 24, Gutter = 16;
        private const float LeftX = Margin, LeftWidth = 300, ColumnTop = 124;
        private const float CenterX = LeftX + LeftWidth + Margin, CenterWidth = 940;
        private const float TabHeight = 84, TabGap = 8;
        private const float SlotWidth = 168, SlotHeight = 236, GridTop = 164;
        private const float StatsTop = GridTop + 2 * SlotHeight + Gutter + Gutter, StatsHeight = 180;
        private const float OwnedWidth = 124, OwnedHeight = 176;
        private const float PanelWidth = 584;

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

        private RectTransform jobsColumn, sectionRow, deckGrid, statsRow, ownedContent, preview, filterRow;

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
            Ui.Backdrop(layer, 0.82f);
            Ui.Header(layer, L.T("deck.title"), L.T("deck.subtitle"), L.T("ui.back"), Leave);

            // 왼쪽: 직업 탭 + 미리보기
            jobsColumn = Ui.Rect(layer, "Jobs").Fill();
            preview = Ui.Rect(layer, "Preview");
            preview.At(0, 0, LeftX + LeftWidth / 2, 40 + CardWidget.Height / 2, CardWidget.Width, CardWidget.Height);
            var hint = Ui.Label(preview, L.T("deck.previewHint"), Ui.Small, Ui.Dim, TextAnchor.MiddleCenter);
            hint.lineSpacing = 1.2f;

            // 가운데: 덱 10칸 + 분석
            sectionRow = Ui.Rect(layer, "Section").Fill();
            deckGrid = Ui.Rect(layer, "Deck").Fill();
            statsRow = Ui.Rect(layer, "Stats").Fill();

            var auto = Ui.FrameButton(layer, L.T("deck.auto"), Ui.Body, AutoBuild, out _);
            ((RectTransform)auto.transform).At(0, 0, CenterX + 75, 40 + 22, 150, 44);
            var chain = Ui.FrameButton(layer, L.T("deck.chain"), Ui.Body, ChainBuild, out _);
            ((RectTransform)chain.transform).At(0, 0, CenterX + 166 + 75, 40 + 22, 150, 44);
            var clear = Ui.FrameButton(layer, L.T("deck.clear"), Ui.Body, ClearDeck, out _);
            ((RectTransform)clear.transform).At(0, 0, CenterX + 332 + 65, 40 + 22, 130, 44);

            // 오른쪽: 보유 카드
            BuildOwnedPanel(layer);

            // 저장 봉랍: 패널 오른쪽 아래 모서리에 걸쳐 찍힌다.
            var save = Ui.SealButton(layer, L.T("deck.save"), 26, Save, out _);
            ((RectTransform)save.transform).At(1, 0, -(40 + 58), 28 + 58, 116, 116);

            Refresh();
        }

        private void BuildOwnedPanel(Transform layer)
        {
            var panel = Ui.Frame(layer, "Owned");
            ((RectTransform)panel.transform.parent).TopRight(Margin, ColumnTop, PanelWidth, 1080 - ColumnTop - 40);
            var title = Ui.Heading(panel.transform, L.T("deck.owned"), Ui.H2, Ui.Text);
            title.rectTransform.TopLeft(12, 6, 300, 36);
            var hint = Ui.Label(panel.transform, L.T("deck.ownedHint"), Ui.Caption, Ui.Dim, TextAnchor.MiddleRight);
            hint.rectTransform.TopRight(12, 14, 260, 20);

            filterRow = Ui.Rect(panel.transform, "Filters");
            filterRow.TopLeft(12, 56, PanelWidth - 40, 32);
            var row = filterRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 6;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.MiddleLeft;

            // 스크롤 목록: 보이는 창(가림) 안에서 카드 격자가 위아래로 움직인다.
            var viewport = Ui.Rect(panel.transform, "Viewport");
            viewport.Inset(8, 12, 8, 100);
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
            grid.spacing = new Vector2(12, 12);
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

        /// <summary>왼쪽 위 기준 (x, y)에 w×h를 놓되, 중심 기준점을 유지한다 (호버로 커질 때 가운데에서 커지게).</summary>
        private static RectTransform Place(RectTransform rect, float x, float y, float w, float h)
            => rect.At(0, 1, x + w / 2, -(y + h / 2), w, h);

        // ───────────────────────── 다시 그리기 ─────────────────────────

        private void Refresh()
        {
            RefreshJobs();
            RefreshDeck();
            RefreshStats();
            RefreshFilters();
            RefreshOwned();
        }

        /// <summary>직업 탭: 플레이트 한 줄씩. 고른 탭은 황동 선과 왼쪽 띠.</summary>
        private void RefreshJobs()
        {
            Ui.Clear(jobsColumn);
            for (int i = 0; i < PlayerProfile.Jobs.Length; i++)
            {
                var tabJob = PlayerProfile.Jobs[i];
                bool selected = tabJob == job;
                var deck = profile.DeckFor(tabJob);
                string problem = DeckRules.Validate(profile, deck);

                var plate = Ui.Plate(jobsColumn, CardText.JobName(tabJob), 0.92f, 6, null, selected ? Ui.Gold : (Color?)null);
                Place(plate.rectTransform, LeftX, ColumnTop + i * (TabHeight + TabGap), LeftWidth, TabHeight);
                var glow = Ui.Box(plate.transform, "Glow", Ui.GoldHi, 6);
                glow.rectTransform.Fill();
                glow.raycastTarget = false;
                glow.color = Ui.GoldHi.WithAlpha(0);
                glow.transform.SetSiblingIndex(0);
                if (selected)
                {
                    var band = Ui.Box(plate.transform, "Band", Ui.Gold, 1);
                    band.rectTransform.Fill(0, 0, 0, 1, 1);
                    band.rectTransform.offsetMax = new Vector2(4, -1);
                    band.raycastTarget = false;
                }

                var portrait = Ui.Portrait(plate.transform, tabJob, 56, 4);
                portrait.rectTransform.At(0, 0.5f, 14 + 28, 0, 56, 56);

                var name = Ui.Heading(plate.transform, CardText.JobName(tabJob), Ui.H3, selected ? Ui.GoldHi : Ui.Text, TextAnchor.UpperLeft);
                name.rectTransform.TopLeft(84, 10, 206, 26);
                double average = deck.CardIds.Count > 0 ? deck.CardIds.Average(id => CardCatalog.Get(id).Cost) : 0;
                var info = Ui.Label(plate.transform, L.F("deck.tabInfo", deck.CardIds.Count, BattleRules.DeckSize, average), Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
                info.rectTransform.TopLeft(84, 38, 206, 18);
                string role = problem != null ? L.T("deck.needFill") : tabJob == profile.MainJob ? L.T("deck.mine") : L.T("deck.ai");
                var roleColor = problem != null ? Ui.Danger : tabJob == profile.MainJob ? Ui.Good : Ui.Dim;
                var roleLabel = Ui.Label(plate.transform, role, Ui.Caption, roleColor, TextAnchor.UpperLeft, bold: true);
                roleLabel.rectTransform.TopLeft(84, 58, 206, 18);

                var captured = tabJob;
                Ui.MakeButton(plate, () =>
                {
                    job = captured;
                    Refresh();
                }, glow);
            }
        }

        private void RefreshDeck()
        {
            Ui.Clear(sectionRow);
            Ui.Clear(deckGrid);
            var deck = Deck;
            int awakened = deck.CardIds.Count(id => CardCatalog.Get(id).IsAwakenedFor(job));

            const float captionWidth = 310;
            Ui.Section(sectionRow, L.F("deck.section", CardText.JobName(job), deck.CardIds.Count, BattleRules.DeckSize), CenterX, 128, CenterWidth - captionWidth - 8, Ui.H3);
            var rule = Ui.Label(sectionRow, L.F("deck.rule", awakened), Ui.Small, Ui.Dim, TextAnchor.MiddleRight);
            rule.rectTransform.TopLeft(CenterX + CenterWidth - captionWidth, 128, captionWidth, 22);

            for (int i = 0; i < BattleRules.DeckSize; i++)
            {
                float x = CenterX + (i % 5) * (SlotWidth + Gutter);
                float y = GridTop + (i / 5) * (SlotHeight + Gutter);
                if (i >= deck.CardIds.Count)
                {
                    var empty = Ui.Box(deckGrid, "Empty", Ui.Line, 6);
                    Place(empty.rectTransform, x, y, SlotWidth, SlotHeight);
                    empty.raycastTarget = false;
                    var hole = Ui.Box(empty.transform, "Hole", Ui.Ink.WithAlpha(0.55f), 5);
                    hole.rectTransform.Fill(inset: 1);
                    hole.raycastTarget = false;
                    Ui.Label(empty.transform, L.T("deck.empty"), Ui.Caption, Ui.GoldDark, TextAnchor.MiddleCenter);
                    continue;
                }

                int id = deck.CardIds[i];
                var def = CardCatalog.Get(id);
                int level = profile.Find(id)?.Level ?? 1;
                var card = MiniCard.Build(deckGrid, def, level, job, SlotWidth, SlotHeight, EffectLine(def, level));
                Place(card, x, y, SlotWidth, SlotHeight);
                MiniCard.MakeInteractive(card, () => Remove(id), () => ShowPreview(id));
            }
        }

        private string EffectLine(CardDefinition def, int level)
        {
            return string.Join("\n", CardText.DescribeSkill(def.SkillFor(job), level, def.MaxLevel).Take(2));
        }

        /// <summary>코스트 곡선과 속성 분포. 분석이므로 종이가 아니라 플레이트에 적는다. 속성은 체인을 맞추기 쉬운지 한 줄로 알려 준다.</summary>
        private void RefreshStats()
        {
            Ui.Clear(statsRow);
            var defs = Deck.CardIds.Select(CardCatalog.Get).ToList();
            float plateWidth = (CenterWidth - Gutter) / 2;

            var curve = Ui.Plate(statsRow, "Curve", 0.92f, 6);
            Place(curve.rectTransform, CenterX, StatsTop, plateWidth, StatsHeight);
            curve.raycastTarget = false;
            double average = defs.Count > 0 ? defs.Average(d => d.Cost) : 0;
            var curveTitle = Ui.Label(curve.transform, L.F("deck.curve", average), Ui.Small, Ui.Gold, TextAnchor.MiddleLeft, bold: true);
            curveTitle.rectTransform.TopLeft(16, 12, plateWidth - 32, 20);
            int maxCount = Math.Max(1, Enumerable.Range(1, 5).Max(c => defs.Count(d => Math.Min(d.Cost, 5) == c)));
            for (int cost = 1; cost <= 5; cost++)
            {
                int n = defs.Count(d => Math.Min(d.Cost, 5) == cost);
                float x = 40 + (cost - 1) * 72;
                float h = 90f * n / maxCount;
                var bar = Ui.Box(curve.transform, "Bar", n > 0 ? Ui.Gold : Ui.GoldDark.WithAlpha(0.5f), 2);
                bar.rectTransform.BottomLeft(x - 20, 34, 40, Math.Max(2, h));
                bar.raycastTarget = false;
                var count = Ui.Number(curve.transform, n.ToString(), Ui.Small, Ui.Text, TextAnchor.MiddleCenter);
                count.rectTransform.BottomLeft(x - 20, 36 + h, 40, 18);
                var label = Ui.Label(curve.transform, cost == 5 ? "5+" : cost.ToString(), Ui.Caption, Ui.Dim, TextAnchor.MiddleCenter);
                label.rectTransform.BottomLeft(x - 20, 14, 40, 18);
            }

            var elements = Ui.Plate(statsRow, "Elements", 0.92f, 6);
            Place(elements.rectTransform, CenterX + plateWidth + Gutter, StatsTop, plateWidth, StatsHeight);
            elements.raycastTarget = false;
            var elementTitle = Ui.Label(elements.transform, L.T("deck.elements"), Ui.Small, Ui.Gold, TextAnchor.MiddleLeft, bold: true);
            elementTitle.rectTransform.TopLeft(16, 12, plateWidth - 32, 20);
            var counts = Enum.GetValues(typeof(Element)).Cast<Element>()
                .Select(e => (element: e, n: defs.Count(d => d.Element == e)))
                .Where(x => x.n > 0)
                .OrderByDescending(x => x.n)
                .ToList();
            for (int i = 0; i < counts.Count; i++)
            {
                var (element, n) = counts[i];
                var chip = Ui.Box(elements.transform, element.ToString(), Ui.ElementColor(element), 3);
                chip.rectTransform.TopLeft(16 + i * 80, 44, 72, 28);
                chip.raycastTarget = false;
                var icon = Ui.Icon(chip.transform, $"Icons/icon_element_{Ui.ElementKey(element)}", 20);
                if (icon != null)
                    icon.rectTransform.At(0, 0.5f, 14, 0, 20, 20);
                var text = Ui.Label(chip.transform, $"{CardText.ElementName(element)} {n}", Ui.Small, Ui.Memo, TextAnchor.MiddleRight, bold: true);
                text.rectTransform.offsetMax = new Vector2(-8, 0);
            }
            var advice = Ui.Label(elements.transform, ChainAdvice(counts), Ui.Small, Ui.Dim, TextAnchor.LowerLeft);
            advice.rectTransform.Inset(16, 12, 16, 84);
            advice.lineSpacing = 1.15f;
        }

        private static string ChainAdvice(List<(Element element, int n)> counts)
        {
            if (counts.Count == 0)
                return L.T("deck.noCards");
            var (top, n) = counts[0];
            var singles = counts.Where(c => c.n == 1).Select(c => CardText.ElementName(c.element)).ToList();
            string first = n >= 3
                ? L.F("deck.adviceMany", CardText.ElementName(top), n)
                : L.T("deck.adviceFew");
            string second = singles.Count > 0 ? L.F("deck.adviceSingles", string.Join("·", singles)) : "";
            return first + second;
        }

        private void RefreshFilters()
        {
            Ui.Clear(filterRow);
            var labels = new[] { L.T("deck.filterAll"), L.T("element.fire"), L.T("element.ice"), L.T("element.wind"), L.T("element.light"), L.T("element.dark"), L.T("deck.filterHigh") };
            for (int i = 0; i < labels.Length; i++)
            {
                var value = (Filter)i;
                float width = i == 0 ? 60 : i == labels.Length - 1 ? 84 : 54;
                Ui.Chip(filterRow, labels[i], value == filter, () =>
                {
                    filter = value;
                    RefreshFilters();
                    RefreshOwned();
                }, width);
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
                    MiniCard.Badge(mini, L.T("deck.inDeck"));
                }
                if (card.Copies > 1)
                {
                    var copies = Ui.Label(mini, $"×{card.Copies}", Ui.Caption, Ui.GoldHi, TextAnchor.LowerRight, bold: true);
                    copies.rectTransform.offsetMin = new Vector2(0, 26);
                    copies.rectTransform.offsetMax = new Vector2(-8, 0);
                }
                MiniCard.MakeInteractive(mini, () => Toggle(id), () => ShowPreview(id));
                shown++;
            }
            if (shown == 0)
            {
                var none = Ui.Label(ownedContent, L.T("deck.noMatch"), Ui.Small, Ui.Dim, TextAnchor.UpperCenter);
                none.rectTransform.sizeDelta = new Vector2(OwnedWidth * 4 + 36, 40);
            }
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

            // 카드 위에 효과 전문: 손패 카드는 숫자만 보여 주므로 여기서 글로 풀어 준다.
            var detail = Ui.Plate(preview, "Detail", 0.92f, 4);
            detail.rectTransform.At(0.5f, 1, 0, 96, 300, 176);
            detail.raycastTarget = false;
            bool awakened = def.IsAwakenedFor(job);
            var title = Ui.Label(detail.transform, awakened ? $"{def.NameKo}  <color=#E6C98A>{L.T("deck.awakened")}</color>" : def.NameKo, Ui.Body, Ui.Text, TextAnchor.UpperLeft, bold: true);
            title.rectTransform.Inset(14, 0, 14, 12);
            var meta = Ui.Label(detail.transform, L.F("deck.meta", CardText.JobName(def.Job), CardText.ElementName(def.Element), CardFace.CategoryName(def.Category), def.Cost, instance.Level, def.MaxLevel), Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
            meta.rectTransform.Inset(14, 0, 14, 38);
            var lines = string.Join("\n", CardText.DescribeSkill(def.SkillFor(job), instance.Level, def.MaxLevel));
            var body = Ui.Label(detail.transform, lines, Ui.Small, Ui.Text, TextAnchor.UpperLeft);
            body.rectTransform.Inset(14, 10, 14, 62);
            body.lineSpacing = 1.3f;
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

        private void ChainBuild()
        {
            var (deck, focus) = DeckRules.AutoBuildForChain(profile, job);
            Deck.CardIds = deck;
            toast(L.F("deck.chainDone", CardText.JobName(job), CardText.ElementName(focus)));
            Refresh();
        }

        private void AutoBuild()
        {
            Deck.CardIds = DeckRules.AutoBuild(profile, job);
            toast(L.F("deck.autoDone", CardText.JobName(job)));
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
            toast(problem == null ? L.T("deck.saved") : L.F("deck.savedWith", problem));
        }

        private void Leave()
        {
            ProfileStore.Save(profile);
            onBack();
        }
    }
}
