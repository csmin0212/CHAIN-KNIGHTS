using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Battle;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 덱 편성 리링크풍. 왼쪽 직업 띠 4개(혼자 출격하면 넷 다 쓴다)와 미리보기, 가운데 덱 10칸과 코스트·속성 분석, 오른쪽 보유 카드.
    /// 카드를 누르면 넣고 빼고, 마우스를 올리면 왼쪽 아래에 크게 보인다. 자동 편성·체인 편성·비우기·저장은 아래 키 안내줄.
    /// </summary>
    public sealed class DeckScreen
    {
        // 화면 자리 (1920×1080 기준, 왼쪽 위에서 잰다). 제목 실선(142) 아래부터 쓴다.
        private const float Gutter = 16;
        private const float LeftX = 41, LeftWidth = 320, ColumnTop = 176;
        private const float CenterX = 380, CenterWidth = 5 * 168 + 4 * 16;
        private const float TabHeight = 80, TabGap = 8;
        private const float SlotWidth = 168, SlotHeight = 236, GridTop = 222;
        private const float StatsTop = GridTop + 2 * SlotHeight + Gutter + 24, StatsHeight = 222;
        private const float OwnedWidth = 124, OwnedHeight = 176;
        private const float PanelX = 1304, PanelWidth = 576, PanelHeight = 1080 - ColumnTop - 84;
        private const float PreviewScale = 0.85f;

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
            Kit.Blurred(layer, Art.Get("Backgrounds/bg_guild_desk") ?? Art.Get("Backgrounds/bg_title"), 0.42f);
            Kit.TitleBlock(layer, L.T("deck.title"), L.T("deck.subtitle"));

            // 왼쪽: 직업 띠 + 미리보기 (아래 키 안내줄 위)
            jobsColumn = Ui.Rect(layer, "Jobs").Fill();
            preview = Ui.Rect(layer, "Preview");
            preview.At(0, 0, LeftX + LeftWidth / 2, 84 + CardWidget.Height * PreviewScale / 2, CardWidget.Width, CardWidget.Height);
            preview.localScale = Vector3.one * PreviewScale;
            var hint = Kit.Label(preview, L.T("deck.previewHint"), 21, Kit.Dim, TextAlignmentOptions.Center, look: Kit.Look.Plain);
            hint.textWrappingMode = TextWrappingModes.Normal;
            hint.rectTransform.Fill();

            // 가운데: 덱 10칸 + 분석
            sectionRow = Ui.Rect(layer, "Section").Fill();
            deckGrid = Ui.Rect(layer, "Deck").Fill();
            statsRow = Ui.Rect(layer, "Stats").Fill();

            // 오른쪽: 보유 카드
            BuildOwnedPanel(layer);

            Kit.KeyActions(layer, null,
                new Kit.KeyAction { Cap = "Q", Key = Key.Q, Run = () => ShiftJob(-1) },
                new Kit.KeyAction { Cap = "E", Label = L.T("deck.keyJob"), Key = Key.E, Run = () => ShiftJob(1) },
                new Kit.KeyAction { Cap = "A", Label = L.T("deck.auto"), Key = Key.A, Run = AutoBuild },
                new Kit.KeyAction { Cap = "C", Label = L.T("deck.chain"), Key = Key.C, Run = ChainBuild },
                new Kit.KeyAction { Cap = "X", Label = L.T("deck.clear"), Key = Key.X, Run = ClearDeck },
                new Kit.KeyAction { Cap = "Esc", Label = L.T("setup.keyBack"), Key = Key.Escape, Run = Leave },
                new Kit.KeyAction { Cap = "Enter", Label = L.T("deck.save"), Key = Key.Enter, Primary = true, Run = Save });

            Refresh();
        }

        private void ShiftJob(int step)
        {
            var jobs = PlayerProfile.Jobs;
            job = jobs[(Array.IndexOf(jobs, job) + step + jobs.Length) % jobs.Length];
            Sound.Play("sfx_card_flip", "sfx_button", 0.3f);
            Refresh();
        }

        /// <summary>오른쪽 보유 카드 창: 유리 판 위에 제목, 필터 탭, 스크롤 격자.</summary>
        private void BuildOwnedPanel(Transform layer)
        {
            var panel = Kit.Glass(layer, "Owned", PanelWidth, PanelHeight);
            panel.rectTransform.TopLeft(PanelX, ColumnTop - 8, PanelWidth, PanelHeight);
            Kit.Label(panel.transform, L.T("deck.owned"), 28, Kit.Text).rectTransform.TopLeft(20, 8, 300, 44);
            Kit.Label(panel.transform, L.T("deck.ownedHint"), 17, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain)
                .rectTransform.TopRight(20, 8, 340, 44);

            filterRow = Ui.Rect(panel.transform, "Filters");
            filterRow.TopLeft(16, 58, PanelWidth - 32, 34);

            // 스크롤 목록: 보이는 창(가림) 안에서 카드 격자가 위아래로 움직인다.
            var viewport = Ui.Rect(panel.transform, "Viewport");
            viewport.Inset(10, 10, 10, 104);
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

        /// <summary>직업 띠: 왼쪽이 뾰족한 띠 (메뉴 띠와 같은 문법). 고른 직업은 하늘색으로 차고 이름이 빛난다.</summary>
        private void RefreshJobs()
        {
            Ui.Clear(jobsColumn);
            for (int i = 0; i < PlayerProfile.Jobs.Length; i++)
            {
                var tabJob = PlayerProfile.Jobs[i];
                bool selected = tabJob == job;
                var deck = profile.DeckFor(tabJob);
                string problem = DeckRules.Validate(profile, deck);

                var band = Ui.Rect(jobsColumn, CardText.JobName(tabJob)).gameObject.AddComponent<Image>();
                band.sprite = KitArt.Chevron((int)LeftWidth, (int)TabHeight, 22, (0, 1f), (0.6f, 0.7f), (1, 0.15f));
                band.color = selected ? Kit.Sky.WithAlpha(0.85f) : Kit.Navy.WithAlpha(0.88f);
                band.rectTransform.TopLeft(LeftX, ColumnTop + i * (TabHeight + TabGap), LeftWidth, TabHeight);
                Kit.Fade(band.transform, "Top", selected ? Color.white : Kit.Edge.WithAlpha(0.45f), (0, 1), (1, 0)).rectTransform.TopLeft(22, 0, LeftWidth - 22, 1);

                var portrait = Kit.DiamondPortrait(band.transform, Art.Get($"Characters/arthur_bust_{Ui.JobKey(tabJob)}"), 46, selected);
                portrait.At(0, 0.5f, 62, 0, 46, 46);

                string jobColor = selected ? "EAF8FF" : "B8C0CD";
                var name = Kit.Label(band.transform, $"{L.T("hero." + Ui.JobKey(tabJob))} <size=70%><color=#{jobColor}>{CardText.JobName(tabJob)}</color></size>",
                    26, Color.white, look: selected ? Kit.Look.Glow : Kit.Look.Shadow);
                name.rectTransform.TopLeft(106, 6, LeftWidth - 116, 36);
                // 둘째 줄: 장수와 평균 코스트, 덱이 덜 찼으면 그 대신 붉은 경고. 내가 맡는 직업은 띠 위에 PLAYER 표.
                double average = deck.CardIds.Count > 0 ? deck.CardIds.Average(id => CardCatalog.Get(id).Cost) : 0;
                string info = problem != null ? $"<color=#F3A79C>{L.T("deck.needFill")}</color>" : L.F("deck.tabInfo", deck.CardIds.Count, BattleRules.DeckSize, average);
                Kit.Label(band.transform, info, 17, selected ? Ui.Hex("#EAF8FF") : Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(108, 44, LeftWidth - 118, 26);
                if (tabJob == profile.MainJob)
                {
                    var tag = Ui.Rect(band.transform, "PlayerTag").gameObject.AddComponent<Image>();
                    tag.sprite = KitArt.Draw("hexpill", 128, 100, pen => pen.Fill(1f, 8, 0, 92, 0, 100, 50, 92, 100, 8, 100, 0, 50));
                    tag.color = Ui.Hex("#E9C47A");
                    tag.raycastTarget = false;
                    tag.rectTransform.TopRight(16, -9, 104, 19);
                    Kit.Label(tag.transform, "PLAYER", 13, Kit.Ink, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain, spacing: 22).rectTransform.Fill();
                }

                var captured = tabJob;
                var press = band.gameObject.AddComponent<KitPress>();
                press.Label = name;
                press.Rest = name.color;
                press.Hover = selected ? name.color : Kit.Cyan;
                press.Run = () =>
                {
                    if (job == captured)
                        return;
                    job = captured;
                    Refresh();
                };
            }
        }

        private void RefreshDeck()
        {
            Ui.Clear(sectionRow);
            Ui.Clear(deckGrid);
            var deck = Deck;
            int awakened = deck.CardIds.Count(id => CardCatalog.Get(id).IsAwakenedFor(job));

            bool full = deck.CardIds.Count == BattleRules.DeckSize;
            string section = L.F("deck.section", CardText.JobName(job), deck.CardIds.Count, BattleRules.DeckSize);
            Kit.Label(sectionRow, $"<color=#E9C97F>◆</color>  {L.T("hero." + Ui.JobKey(job))} · {(full ? section : $"<color=#F3A79C>{section}</color>")}", 28, Kit.Text)
                .rectTransform.TopLeft(CenterX, 166, 620, 40);
            Kit.Label(sectionRow, L.F("deck.rule", awakened), 18, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain)
                .rectTransform.TopLeft(CenterX + CenterWidth - 420, 166, 420, 40);
            Kit.Hairline(sectionRow, CenterX, 210, CenterWidth, 0.6f);

            for (int i = 0; i < BattleRules.DeckSize; i++)
            {
                float x = CenterX + (i % 5) * (SlotWidth + Gutter);
                float y = GridTop + (i / 5) * (SlotHeight + Gutter);
                if (i >= deck.CardIds.Count)
                {
                    // 빈 칸: 옅은 테두리와 작은 마름모
                    var empty = Ui.Rect(deckGrid, "Empty").gameObject.AddComponent<Image>();
                    empty.color = Ui.Hex("#0C1424").WithAlpha(0.5f);
                    empty.raycastTarget = false;
                    Place(empty.rectTransform, x, y, SlotWidth, SlotHeight);
                    var rim = Ui.Rect(empty.transform, "Rim").gameObject.AddComponent<Image>();
                    rim.sprite = KitArt.Outline((int)SlotWidth, (int)SlotHeight, 6, 1.5f);
                    rim.color = Kit.Edge.WithAlpha(0.35f);
                    rim.raycastTarget = false;
                    rim.rectTransform.Fill();
                    var mark = Kit.Diamond(empty.transform, "Mark", Kit.Edge.WithAlpha(0.35f), 14);
                    mark.rectTransform.anchoredPosition = new Vector2(0, 14);
                    Kit.Label(empty.transform, L.T("deck.empty"), 17, Kit.Dim, TextAlignmentOptions.Center, look: Kit.Look.Plain)
                        .rectTransform.At(0.5f, 0.5f, 0, -16, SlotWidth, 26);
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

        /// <summary>코스트 곡선과 속성 분포 (유리 판 두 장). 막대는 하늘색, 속성은 아이콘과 장수, 아래에 체인 조언 한두 줄.</summary>
        private void RefreshStats()
        {
            Ui.Clear(statsRow);
            var defs = Deck.CardIds.Select(CardCatalog.Get).ToList();
            float plateWidth = (CenterWidth - Gutter) / 2;

            var curve = Kit.Glass(statsRow, "Curve", plateWidth, StatsHeight);
            curve.rectTransform.TopLeft(CenterX, StatsTop, plateWidth, StatsHeight);
            double average = defs.Count > 0 ? defs.Average(d => d.Cost) : 0;
            Kit.Label(curve.transform, L.F("deck.curve", average), 20, Kit.Cyan).rectTransform.TopLeft(20, 10, plateWidth - 40, 32);
            int maxCount = Math.Max(1, Enumerable.Range(1, 5).Max(c => defs.Count(d => Math.Min(d.Cost, 5) == c)));
            float step = (plateWidth - 80) / 4;
            for (int cost = 1; cost <= 5; cost++)
            {
                int n = defs.Count(d => Math.Min(d.Cost, 5) == cost);
                float x = 40 + (cost - 1) * step;
                float h = 104f * n / maxCount;
                var bar = Ui.Rect(curve.transform, "Bar").gameObject.AddComponent<Image>();
                bar.color = n > 0 ? Kit.Cyan.WithAlpha(0.9f) : Kit.Edge.WithAlpha(0.2f);
                bar.raycastTarget = false;
                bar.rectTransform.BottomLeft(x - 18, 40, 36, Math.Max(2, h));
                Kit.Label(curve.transform, n.ToString(), 22, n > 0 ? Color.white : Kit.Dim, TextAlignmentOptions.Center, look: Kit.Look.Plain)
                    .rectTransform.BottomLeft(x - 30, 44 + h, 60, 28);
                Kit.Label(curve.transform, cost == 5 ? "5+" : cost.ToString(), 17, Kit.Dim, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain)
                    .rectTransform.BottomLeft(x - 30, 12, 60, 24);
            }
            Kit.Fade(curve.transform, "Base", Kit.Edge.WithAlpha(0.4f), (0, 1), (1, 1)).rectTransform.BottomLeft(20, 39, plateWidth - 40, 1);

            var elements = Kit.Glass(statsRow, "Elements", plateWidth, StatsHeight);
            elements.rectTransform.TopLeft(CenterX + plateWidth + Gutter, StatsTop, plateWidth, StatsHeight);
            Kit.Label(elements.transform, L.T("deck.elements"), 20, Kit.Cyan).rectTransform.TopLeft(20, 10, plateWidth - 40, 32);
            var counts = Enum.GetValues(typeof(Element)).Cast<Element>()
                .Select(e => (element: e, n: defs.Count(d => d.Element == e)))
                .Where(x => x.n > 0)
                .OrderByDescending(x => x.n)
                .ToList();
            // 속성: 아이콘 + 장수를 나란히, 판 폭을 넘으면 다음 줄로
            float cx = 20, cy = 54;
            foreach (var (element, n) in counts)
            {
                var text = Kit.Label(elements.transform, $"{CardText.ElementName(element)} <b>{n}</b>", 21, Kit.Text, look: Kit.Look.Plain);
                float itemWidth = 32 + Kit.Width(text);
                if (cx > 20 && cx + itemWidth > plateWidth - 20)
                {
                    cx = 20;
                    cy += 38;
                }
                var icon = Ui.Icon(elements.transform, $"Icons/icon_element_{Ui.ElementKey(element)}", 28);
                if (icon != null)
                    icon.rectTransform.TopLeft(cx, cy + 3, 28, 28);
                text.rectTransform.TopLeft(cx + 32, cy, 80, 34);
                cx += itemWidth + 18;
            }
            float adviceTop = cy + 48;
            Kit.Hairline(elements.transform, 20, adviceTop - 8, plateWidth - 40, 0.35f);
            var advice = Kit.Label(elements.transform, ChainAdvice(counts), 19, Kit.Dim, TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
            advice.textWrappingMode = TextWrappingModes.Normal;
            advice.lineSpacing = 12;
            advice.rectTransform.TopLeft(20, adviceTop, plateWidth - 40, StatsHeight - adviceTop - 8);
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

        /// <summary>필터 탭: 육각 알약, 고른 것은 하늘색.</summary>
        private void RefreshFilters()
        {
            Ui.Clear(filterRow);
            var labels = new[] { L.T("deck.filterAll"), L.T("element.fire"), L.T("element.ice"), L.T("element.wind"), L.T("element.light"), L.T("element.dark"), L.T("deck.filterHigh") };
            float x = 0;
            for (int i = 0; i < labels.Length; i++)
            {
                var value = (Filter)i;
                var tab = Kit.PillTab(filterRow, labels[i], value == filter, () =>
                {
                    if (filter == value)
                        return;
                    filter = value;
                    RefreshFilters();
                    RefreshOwned();
                });
                tab.TopLeft(x, 0, tab.sizeDelta.x, tab.sizeDelta.y);
                x += tab.sizeDelta.x + 4;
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
                    var copies = Kit.Label(mini, $"×{card.Copies}", 17, Kit.Gold, TextAlignmentOptions.BottomRight, Kit.Face.Bold);
                    copies.rectTransform.Fill();
                    copies.rectTransform.offsetMin = new Vector2(0, 26);
                    copies.rectTransform.offsetMax = new Vector2(-8, 0);
                }
                MiniCard.MakeInteractive(mini, () => Toggle(id), () => ShowPreview(id));
                shown++;
            }
            if (shown == 0)
            {
                var none = Kit.Label(ownedContent, L.T("deck.noMatch"), 19, Kit.Dim, TextAlignmentOptions.Top, look: Kit.Look.Plain);
                none.rectTransform.sizeDelta = new Vector2(OwnedWidth * 4 + 36, 40);
            }
        }

        /// <summary>왼쪽 아래 미리보기: 이 직업이 쓸 때의 실제 카드 (각성 여부와 레벨 수치 그대로) + 그 위 유리 판에 효과 전문.</summary>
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

            // 카드 위에 효과 전문: 손패 카드는 숫자만 보여 주므로 여기서 글로 풀어 준다. 미리보기가 0.85배라 판은 그만큼 크게 잡는다.
            const float w = 376, h = 196;
            var detail = Kit.Glass(preview, "Detail", w, h);
            detail.rectTransform.At(0.5f, 1, 0, 16 + h / 2, w, h);
            bool awakened = def.IsAwakenedFor(job);
            Kit.Fit(Kit.Label(detail.transform, awakened ? $"{def.Name}  <size=75%><color=#9FE1F7>{L.T("deck.awakened")}</color></size>" : def.Name, 26, Kit.Text), 17)
                .rectTransform.TopLeft(18, 10, w - 36, 36);
            Kit.Label(detail.transform, L.F("deck.meta", CardText.JobName(def.Job), CardText.ElementName(def.Element), CardFace.CategoryName(def.Category), def.Cost, instance.Level, def.MaxLevel),
                17, Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(18, 46, w - 36, 26);
            var lines = string.Join("\n", CardText.DescribeSkill(def.SkillFor(job), instance.Level, def.MaxLevel));
            var body = Kit.Label(detail.transform, lines, 19, Kit.Text, TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 10;
            body.rectTransform.TopLeft(18, 80, w - 36, h - 88);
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
