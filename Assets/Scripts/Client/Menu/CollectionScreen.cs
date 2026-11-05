using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Battle;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using ChainKnights.Core.Town;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 카드 도감과 강화 리링크풍. 왼쪽 열은 수집 현황과 필터(직업 띠 · 속성 알약), 가운데는 84장 전부 (못 얻은 카드는 실루엣),
    /// 오른쪽은 고른 카드의 실제 모습과 강화. 강화하면 무엇이 얼마나 오르는지(통상·각성) 미리 보여 주고,
    /// 강화는 붉은 띠(결정), 5레벨 한 번에는 남색 띠.
    /// </summary>
    public sealed class CollectionScreen
    {
        private const float GridWidth = 148, GridHeight = 208;
        private const float ColumnX = 41, ColumnWidth = 300, Top = 176;
        private const float GridX = 372, GridPanelWidth = 990, PanelTop = 168, PanelHeight = 836;
        private const float DetailX = 1386, DetailWidth = 494;
        private const float CardScale = 0.85f;

        private readonly PlayerProfile profile;
        private readonly MonoBehaviour host;
        private readonly Action<string> toast;
        private readonly Action onBack;

        private Transform layer;
        private Job? jobFilter;
        private Element? elementFilter;
        private int selectedId;

        private RectTransform gridContent, detail, jobColumn, elementRows, wallet, stories;
        private TextMeshProUGUI storiesCount;
        private TextMeshProUGUI countLabel;
        private RectTransform countFill;

        public CollectionScreen(PlayerProfile profile, MonoBehaviour host, Action<string> toast, Action onBack)
        {
            this.profile = profile;
            this.host = host;
            this.toast = toast;
            this.onBack = onBack;
            selectedId = profile.Cards
                .Select(c => CardCatalog.Get(c.CardId))
                .OrderByDescending(c => c.Rarity)
                .ThenBy(c => c.Id)
                .Select(c => c.Id)
                .FirstOrDefault();
        }

        public void Build(Transform layer)
        {
            this.layer = layer;
            Kit.Blurred(layer, Art.Get("Backgrounds/bg_guild_desk") ?? Art.Get("Backgrounds/bg_title"), 0.42f);
            Kit.TitleBlock(layer, L.T("archive.title"), L.T("archive.subtitle"));

            BuildColumn(layer);
            BuildGrid(layer);

            var panel = Kit.Glass(layer, "Detail", DetailWidth, PanelHeight);
            panel.rectTransform.TopLeft(DetailX, PanelTop, DetailWidth, PanelHeight);
            detail = Ui.Rect(panel.transform, "Content");
            detail.Fill();

            Kit.KeyActions(layer, () => stories != null,
                new Kit.KeyAction { Cap = "F", Label = L.T("archive.upgradeFive"), Key = Key.F, Run = () => Upgrade(5) },
                new Kit.KeyAction { Cap = "Esc", Label = L.T("setup.keyBack"), Key = Key.Escape, Run = onBack },
                new Kit.KeyAction { Cap = "Enter", Label = L.T("archive.upgrade"), Key = Key.Enter, Primary = true, Run = () => Upgrade(1) });

            Refresh();
        }

        // ───────────────────────── 왼쪽 열: 현황과 필터 ─────────────────────────

        private void BuildColumn(Transform layer)
        {
            Kit.Label(layer, L.T("archive.collected"), 18, Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(ColumnX, Top, ColumnWidth, 26);
            countLabel = Kit.Label(layer, "", 52, Color.white, face: Kit.Face.Title);
            countLabel.rectTransform.TopLeft(ColumnX - 2, Top + 20, ColumnWidth, 64);
            // 진행 막대: 옅은 길 위에 하늘색
            var track = Ui.Rect(layer, "Progress").gameObject.AddComponent<Image>();
            track.color = Kit.Edge.WithAlpha(0.18f);
            track.raycastTarget = false;
            track.rectTransform.TopLeft(ColumnX, Top + 90, ColumnWidth, 4);
            var fill = Ui.Rect(track.transform, "Fill").gameObject.AddComponent<Image>();
            fill.color = Kit.Cyan;
            fill.raycastTarget = false;
            countFill = fill.rectTransform;
            countFill.anchorMin = Vector2.zero;
            countFill.anchorMax = new Vector2(0, 1);
            countFill.offsetMin = countFill.offsetMax = Vector2.zero;

            Heading(layer, L.T("archive.job"), ColumnX, Top + 116, ColumnWidth);
            jobColumn = Ui.Rect(layer, "Jobs");
            jobColumn.TopLeft(ColumnX, Top + 160, ColumnWidth, 6 * 64);

            Heading(layer, L.T("archive.element"), ColumnX, Top + 564, ColumnWidth);
            elementRows = Ui.Rect(layer, "Elements");
            elementRows.TopLeft(ColumnX, Top + 608, ColumnWidth, 80);

            // 마을 이야기: 본 이스터에그 수와 펼치기
            Heading(layer, L.T("archive.stories"), ColumnX, Top + 712, ColumnWidth);
            storiesCount = Kit.Label(layer, "", 30, Color.white, face: Kit.Face.Title);
            storiesCount.rectTransform.TopLeft(ColumnX, Top + 752, 160, 40);
            var open = Kit.PillTab(layer, L.T("archive.storiesOpen"), false, OpenStories);
            open.TopLeft(ColumnX + ColumnWidth - open.sizeDelta.x, Top + 756, open.sizeDelta.x, 34);
        }

        /// <summary>소제목: 하늘색 글자 + 아래 사라지는 실선.</summary>
        private static void Heading(Transform parent, string text, float x, float y, float width)
        {
            Kit.Label(parent, text, 20, Kit.Cyan).rectTransform.TopLeft(x, y, width, 30);
            Kit.Hairline(parent, x, y + 34, width, 0.45f);
        }

        private void RefreshFilters()
        {
            Ui.Clear(jobColumn);
            float y = 0;
            JobRow(jobColumn, L.T("archive.all"), null, jobFilter == null, y, () => jobFilter = null);
            y += 64;
            foreach (var job in PlayerProfile.Jobs.Concat(new[] { Job.None }))
            {
                var value = job;
                JobRow(jobColumn, CardText.JobName(job), job, jobFilter == job, y, () => jobFilter = value);
                y += 64;
            }

            Ui.Clear(elementRows);
            float x = 0, row = 0;
            void Pill(string text, bool on, Element? value)
            {
                var tab = Kit.PillTab(elementRows, text, on, () => PickElement(value));
                if (x > 0 && x + tab.sizeDelta.x > ColumnWidth)
                {
                    x = 0;
                    row += 40;
                }
                tab.TopLeft(x, row, tab.sizeDelta.x, tab.sizeDelta.y);
                x += tab.sizeDelta.x + 4;
            }
            Pill(L.T("archive.allElements"), elementFilter == null, null);
            foreach (Element element in Enum.GetValues(typeof(Element)))
                Pill(CardText.ElementName(element), elementFilter == element, element);
        }

        /// <summary>직업 필터 한 줄: 왼쪽이 뾰족한 띠에 마름모 얼굴(없으면 작은 마름모 · 구골)과 이름, 오른쪽에 모은 수. 고르면 하늘색.</summary>
        private void JobRow(Transform parent, string name, Job? job, bool on, float y, Action pick)
        {
            const int h = 56;
            var band = Ui.Rect(parent, name).gameObject.AddComponent<Image>();
            band.sprite = KitArt.Chevron((int)ColumnWidth, h, 18, (0, 1f), (0.6f, 0.7f), (1, 0.15f));
            band.color = on ? Kit.Sky.WithAlpha(0.85f) : Kit.Navy.WithAlpha(0.88f);
            band.rectTransform.TopLeft(0, y, ColumnWidth, h);
            Kit.Fade(band.transform, "Top", on ? Color.white : Kit.Edge.WithAlpha(0.45f), (0, 1), (1, 0)).rectTransform.TopLeft(18, 0, ColumnWidth - 18, 1);

            if (job == null)
            {
                Kit.Diamond(band.transform, "Mark", on ? Color.white : Kit.Gold, 12).rectTransform.At(0, 0.5f, 46, 0, 12, 12);
            }
            else if (job == Job.None)
            {
                var golem = Ui.Icon(band.transform, "Enemies/enemy_golem", 40);
                if (golem != null)
                    golem.rectTransform.At(0, 0.5f, 46, 0, 40, 40);
            }
            else
            {
                Kit.DiamondPortrait(band.transform, Art.Get($"Characters/arthur_bust_{Ui.JobKey(job.Value)}"), 32, on).At(0, 0.5f, 46, 0, 32, 32);
            }
            var label = Kit.Label(band.transform, name, 23, Color.white, look: on ? Kit.Look.Glow : Kit.Look.Shadow);
            label.rectTransform.TopLeft(80, 0, 160, h);
            int count = job == null ? profile.Cards.Count : profile.Cards.Count(c => CardCatalog.Get(c.CardId).Job == job);
            int total = job == null ? CardCatalog.All.Count : CardCatalog.All.Count(c => c.Job == job);
            Kit.Label(band.transform, $"{count} / {total}", 17, on ? Ui.Hex("#EAF8FF") : Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain)
                .rectTransform.TopRight(20, 0, 100, h);

            var press = band.gameObject.AddComponent<KitPress>();
            press.Label = label;
            press.Rest = label.color;
            press.Hover = on ? label.color : Kit.Cyan;
            press.Run = () =>
            {
                pick();
                RefreshFilters();
                RefreshGrid();
            };
        }

        private void PickElement(Element? element)
        {
            if (elementFilter == element)
                return;
            elementFilter = element;
            RefreshFilters();
            RefreshGrid();
        }

        // ───────────────────────── 가운데: 카드 격자 ─────────────────────────

        private void BuildGrid(Transform layer)
        {
            var panel = Kit.Glass(layer, "Cards", GridPanelWidth, PanelHeight);
            panel.rectTransform.TopLeft(GridX, PanelTop, GridPanelWidth, PanelHeight);

            var viewport = Ui.Rect(panel.transform, "Viewport");
            viewport.Fill(inset: 1);
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();

            gridContent = Ui.Rect(viewport, "Content");
            gridContent.anchorMin = new Vector2(0, 1);
            gridContent.anchorMax = new Vector2(1, 1);
            gridContent.pivot = new Vector2(0.5f, 1);
            gridContent.offsetMin = gridContent.offsetMax = Vector2.zero;
            var grid = gridContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(GridWidth, GridHeight);
            grid.spacing = new Vector2(12, 12);
            grid.padding = new RectOffset(14, 14, 14, 14);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 6;
            grid.childAlignment = TextAnchor.UpperCenter;
            gridContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = gridContent;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
        }

        // ───────────────────────── 다시 그리기 ─────────────────────────

        private void Refresh()
        {
            countLabel.text = $"{profile.Cards.Count}<size=45%><color=#B8C0CD>  / {CardCatalog.All.Count}</color></size>";
            countFill.anchorMax = new Vector2(Mathf.Clamp01(profile.Cards.Count / (float)CardCatalog.All.Count), 1);
            if (wallet != null)
                UnityEngine.Object.Destroy(wallet.gameObject);
            wallet = Kit.Wallet(layer,
                (Kit.Coin.Material, profile.Materials.ToString("N0"), false),
                (Kit.Coin.Gold, profile.Gold.ToString("N0"), true));
            RefreshFilters();
            RefreshGrid();
            RefreshDetail();
            if (storiesCount != null)
                storiesCount.text = $"{TownProgress.EggsFound(profile)}<size=55%><color=#B8C0CD>  / {TownProgress.EggsAll}</color></size>";
        }

        // ───────────────────────── 마을 이야기 (이스터에그 수첩) ─────────────────────────

        /// <summary>
        /// 마을 곳곳에서 본 것 12칸. 본 것은 제목·장소·대표의 한마디·그 자리의 한 줄, 못 본 것은 장소만 흐리게 (어디를 더 돌아볼지 알 수 있게).
        /// 여덟 개를 보면 촌장이 들려주는 이야기가 아래에 붙는다 (들은 뒤에만 글이 남는다).
        /// </summary>
        private void OpenStories()
        {
            if (stories != null)
                return;
            Sound.Play("sfx_memo", "sfx_button", 0.6f);
            stories = Ui.Rect(layer, "Stories").Fill();
            var dim = Ui.Rect(stories, "Dim").gameObject.AddComponent<Image>();
            dim.color = Kit.Night.WithAlpha(0.78f);
            dim.rectTransform.Fill();
            Ui.MakeButton(dim, CloseStories, hoverScale: 1f, sound: false);
            const float w = 1320, h = 860, cardW = 300, cardH = 196, gap = 14;
            var panel = Kit.Glass(stories, "Panel", w, h);
            panel.color = Ui.Hex("#0C1424").WithAlpha(0.94f);
            panel.rectTransform.At(0.5f, 0.5f, 0, 0, w, h);
            panel.raycastTarget = true; // 판 안을 눌러도 닫히지 않게
            Kit.Emblem(panel.transform, 56).rectTransform.TopLeft(34, 22, 56, 56);
            Kit.Label(panel.transform, L.T("archive.storiesTitle"), 34, Kit.Text).rectTransform.TopLeft(104, 22, 600, 56);
            Kit.Label(panel.transform, L.T("archive.storiesSub"), 16, Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(104, 66, 700, 22);
            int found = TownProgress.EggsFound(profile);
            Kit.Label(panel.transform, L.F("archive.storiesCount", found, TownProgress.EggsAll), 26, Kit.Cyan, TextAlignmentOptions.MidlineRight, Kit.Face.Title).rectTransform.TopLeft(w - 520, 30, 220, 40);
            var close = Kit.PillTab(panel.transform, L.T("archive.storiesClose"), false, CloseStories);
            close.TopLeft(w - 34 - close.sizeDelta.x, 34, close.sizeDelta.x, 34);
            Kit.Hairline(panel.transform, 34, 94, w - 68, 0.6f);

            var eggs = TownData.Things.Where(t => t.Kind == TownThingKind.Egg).ToList();
            float x0 = (w - (4 * cardW + 3 * gap)) / 2, y0 = 112;
            for (int i = 0; i < eggs.Count; i++)
            {
                var egg = eggs[i];
                bool seen = TownProgress.EggCount(profile, egg) > 0;
                var card = Ui.Plate(panel.transform, "Egg", 0.92f, 8, seen ? Ui.Ink : Ui.Panel2.WithAlpha(0.5f), seen ? Ui.GoldDark : Ui.Line);
                card.rectTransform.TopLeft(x0 + (i % 4) * (cardW + gap), y0 + (i / 4) * (cardH + gap), cardW, cardH);
                card.raycastTarget = false;
                var map = TownData.Map(egg.Map);
                string title = seen ? L.T("town.egg." + egg.Key) : L.T("archive.storyUnknown");
                Kit.Label(card.transform, title, 20, seen ? Ui.GoldHi : Kit.Dim, face: Kit.Face.Regular).rectTransform.TopLeft(18, 14, cardW - 36, 28);
                Kit.Label(card.transform, map != null ? L.T(map.NameKey) : "", 14, Kit.Dim.WithAlpha(seen ? 1f : 0.6f), look: Kit.Look.Plain).rectTransform.TopLeft(18, 44, cardW - 36, 20);
                Kit.Hairline(card.transform, 18, 70, cardW - 36, 0.35f);
                if (!seen)
                    continue;
                var (mine, there) = TownScript.EggLines(egg, profile.MainJob);
                var heroLine = Kit.Label(card.transform, $"<color=#9FE1F7>{Ui.CharacterName(profile.MainJob)}</color>  {mine}", 16, Kit.Text, TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
                heroLine.textWrappingMode = TextWrappingModes.Normal;
                heroLine.rectTransform.TopLeft(18, 82, cardW - 36, 60);
                var thereLine = Kit.Label(card.transform, there, 14, Kit.Dim, TextAlignmentOptions.BottomLeft, look: Kit.Look.Plain);
                thereLine.fontStyle = FontStyles.Italic;
                thereLine.textWrappingMode = TextWrappingModes.Normal;
                thereLine.rectTransform.TopLeft(18, 142, cardW - 36, 40);
            }

            // 아래: 촌장의 이야기
            float yStory = y0 + 3 * cardH + 2 * gap + 18;
            Kit.Hairline(panel.transform, 34, yStory, w - 68, 0.45f);
            string story;
            Color storyColor = Kit.Dim;
            if (!TownProgress.StoryUnlocked(profile))
                story = L.F("archive.storiesNeed", TownProgress.EggStoryNeed, found);
            else if (!TownProgress.Has(profile, "seen:eggs:story:olga"))
            {
                story = L.T("archive.storiesOlga");
                storyColor = Kit.Cyan;
            }
            else
            {
                var node = TownScript.Get("olga.if.eggs:story");
                var lines = node != null ? node.Lines.Where(l => l.Speaker == "olga").Select(l => l.Text) : Enumerable.Empty<string>();
                story = $"<color=#E9C97F>{L.T("archive.storiesTold")}</color>  {string.Join(" ", lines)}";
                storyColor = Kit.Text;
            }
            var storyLabel = Kit.Label(panel.transform, story, 17, storyColor, TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
            storyLabel.textWrappingMode = TextWrappingModes.Normal;
            storyLabel.rectTransform.TopLeft(34, yStory + 14, w - 68, h - yStory - 30);
            host.StartCoroutine(Anim.Pop(panel.transform));
            host.StartCoroutine(WatchStoriesEsc());
        }

        private System.Collections.IEnumerator WatchStoriesEsc()
        {
            yield return null;
            while (stories != null)
            {
                var keyboard = Keyboard.current;
                var pad = Gamepad.current;
                if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
                {
                    CloseStories();
                    yield break;
                }
                yield return null;
            }
        }

        private void CloseStories()
        {
            if (stories == null)
                return;
            Sound.Play("sfx_button");
            UnityEngine.Object.Destroy(stories.gameObject);
            stories = null;
        }

        private void RefreshGrid()
        {
            Ui.Clear(gridContent);
            var cards = CardCatalog.All
                .Where(c => jobFilter == null || c.Job == jobFilter)
                .Where(c => elementFilter == null || c.Element == elementFilter)
                .OrderBy(c => c.Id)
                .ToList();
            foreach (var def in cards)
            {
                int id = def.Id;
                var owned = profile.Find(id);
                var card = owned != null
                    ? MiniCard.Build(gridContent, def, owned.Level, def.Job, GridWidth, GridHeight)
                    : MiniCard.BuildUnknown(gridContent, def, GridWidth, GridHeight);
                if (id == selectedId)
                {
                    // 고른 카드: 하늘빛 후광 + 흰 테두리 (규칙 VIII)
                    var halo = Ui.Rect(card, "Halo").gameObject.AddComponent<Image>();
                    halo.sprite = KitArt.Glow;
                    halo.color = Kit.Cyan.WithAlpha(0.7f);
                    halo.raycastTarget = false;
                    halo.rectTransform.Fill();
                    halo.rectTransform.offsetMin = new Vector2(-40, -40);
                    halo.rectTransform.offsetMax = new Vector2(40, 40);
                    halo.transform.SetAsFirstSibling();
                    var ring = Ui.Rect(card, "Selected").gameObject.AddComponent<Image>();
                    ring.sprite = KitArt.Outline((int)GridWidth + 6, (int)GridHeight + 6, 8, 2);
                    ring.color = Color.white;
                    ring.raycastTarget = false;
                    ring.rectTransform.Fill();
                    ring.rectTransform.offsetMin = new Vector2(-3, -3);
                    ring.rectTransform.offsetMax = new Vector2(3, 3);
                }
                if (owned != null && owned.Level >= def.MaxLevel)
                    MiniCard.Badge(card, "MAX");
                MiniCard.MakeInteractive(card, () =>
                {
                    if (selectedId == id)
                        return;
                    selectedId = id;
                    RefreshGrid();
                    RefreshDetail();
                }, null);
            }
            if (cards.Count == 0)
            {
                var empty = Kit.Label(gridContent, L.T("archive.noMatch"), 19, Kit.Dim, TextAlignmentOptions.Top, look: Kit.Look.Plain);
                empty.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                empty.rectTransform.Fill(0, 1, 1, 1);
                empty.rectTransform.offsetMin = new Vector2(0, -60);
            }
        }

        /// <summary>오른쪽: 실제 카드, 정보, 강화하면 오르는 수치, 비용, 강화 띠.</summary>
        private void RefreshDetail()
        {
            Ui.Clear(detail);
            if (selectedId == 0 || !CardCatalog.TryGet(selectedId, out var def))
            {
                var empty = Kit.Label(detail, L.T("archive.pick"), 19, Kit.Dim, TextAlignmentOptions.Center, look: Kit.Look.Plain);
                empty.rectTransform.Fill();
                return;
            }
            var owned = profile.Find(def.Id);
            int level = owned?.Level ?? 1;

            var cardHolder = Ui.Rect(detail, "Card");
            cardHolder.anchorMin = cardHolder.anchorMax = new Vector2(0.5f, 1);
            cardHolder.pivot = new Vector2(0.5f, 1);
            cardHolder.anchoredPosition = new Vector2(0, -18);
            cardHolder.sizeDelta = new Vector2(CardWidget.Width, CardWidget.Height);
            cardHolder.localScale = Vector3.one * CardScale;
            var card = CardWidget.Build(cardHolder, new CardInstance(0, def, level), def.Job, false, true, () => { });
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;
            foreach (var graphic in card.GetComponentsInChildren<Graphic>())
                graphic.raycastTarget = false;
            if (owned == null)
            {
                MiniCard.Shade(card, 0.7f);
                var stamp = Ui.Stamp(card, L.T("archive.unknown"), Kit.Dim, 140, 28);
                stamp.At(0.5f, 0.5f, 0, 0, 140, 140).Rotate(-14);
            }

            BuildInfo(def, owned, level);
            BuildUpgradePreview(def, owned);
            BuildCosts(def, owned);
        }

        /// <summary>정보: 이름 · 성 · 레벨, 분류 · 획득 · 보유, 레벨 막대.</summary>
        private void BuildInfo(CardDefinition def, OwnedCard owned, int level)
        {
            const float y = 306, w = DetailWidth - 40;
            var t = detail;
            Kit.Fit(Kit.Label(t, def.Name, 28, Kit.Text), 18).rectTransform.TopLeft(20, y, w - 160, 40);
            string stars = owned != null ? $"{CardText.Stars(def.Rarity)}  <color=#9FE1F7>Lv {level} / {def.MaxLevel}</color>" : CardText.Stars(def.Rarity);
            Kit.Label(t, stars, 18, def.Rarity >= 4 ? Kit.Gold : Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain).rectTransform.TopLeft(20, y, w, 40);
            Kit.Hairline(t, 20, y + 44, w, 0.5f);

            Row(t, L.T("archive.category"), L.F("archive.meta", CardText.JobName(def.Job), CardText.ElementName(def.Element), CardText.CategoryName(def.Category), def.Cost), y + 54);
            Row(t, L.T("archive.source"), L.F("archive.sourceLine", def.Id, SourceName(def.Source)), y + 82);
            if (owned != null)
            {
                Row(t, L.T("archive.owned"), owned.Copies > 1 ? L.F("archive.copies", owned.Copies, owned.Copies - 1) : L.T("archive.oneCopy"), y + 110);
                var track = Ui.Rect(t, "Level").gameObject.AddComponent<Image>();
                track.color = Kit.Edge.WithAlpha(0.18f);
                track.raycastTarget = false;
                track.rectTransform.TopLeft(20, y + 144, w, 4);
                var fill = Ui.Rect(track.transform, "Fill").gameObject.AddComponent<Image>();
                fill.color = Kit.Cyan;
                fill.raycastTarget = false;
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = new Vector2(level / (float)def.MaxLevel, 1);
                fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            }
            else
            {
                Kit.Label(t, L.T("archive.notOwned"), 19, Ui.Hex("#F3A79C"), face: Kit.Face.Bold, look: Kit.Look.Plain).rectTransform.TopLeft(20, y + 110, 200, 28);
                string how = def.Source == CardSource.Gacha ? L.T("archive.fromSupply") : def.Source == CardSource.RaidDrop ? L.T("archive.fromRaid") : "";
                Kit.Label(t, how, 17, Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(20, y + 136, w, 24);
            }
        }

        /// <summary>이름표 / 값 한 줄.</summary>
        private static void Row(Transform parent, string key, string value, float y)
        {
            Kit.Label(parent, key, 17, Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(20, y, 60, 26);
            Kit.Label(parent, value, 19, Kit.Text, look: Kit.Look.Plain).rectTransform.TopLeft(84, y, DetailWidth - 104, 26);
        }

        /// <summary>강화하면 (Lv n → n+1) 통상과 각성 효과가 각각 얼마나 오르는지. 오르는 값은 초록.</summary>
        private void BuildUpgradePreview(CardDefinition def, OwnedCard owned)
        {
            const float top = 476, w = DetailWidth - 40;
            var t = detail;
            int level = owned?.Level ?? 1;
            bool maxed = owned != null && level >= def.MaxLevel;
            string head = owned == null ? L.T("archive.level1") : maxed ? L.F("archive.maxLevel", level) : L.F("archive.nextLevel", level, level + 1);
            Kit.Label(t, head, 20, Kit.Cyan).rectTransform.TopLeft(20, top, w, 30);
            Kit.Hairline(t, 20, top + 34, w, 0.45f);

            var rows = new List<(string label, Color color, CardSkill skill)> { (L.T("archive.normal"), Kit.Dim, def.Normal) };
            if (def.Awakened != null)
                rows.Add((L.F("archive.awakenedBy", CardText.JobName(def.Job)), Kit.Gold, def.Awakened));

            // 줄 이름(110) · 효과 문구 · 오른쪽 「→ 새 값」(90)이 겹치지 않게, 긴 영어 문구는 칸에 맞춰 글자를 줄인다
            const float textX = 132, arrowW = 90;
            float y = top + 44;
            foreach (var (label, color, skill) in rows)
            {
                Kit.Fit(Kit.Label(t, label, 17, color, face: Kit.Face.Bold, look: Kit.Look.Plain), 12).rectTransform.TopLeft(20, y, textX - 28, 26);
                foreach (var effect in skill.Effects)
                {
                    int now = effect.ValueAt(level, def.MaxLevel);
                    int next = effect.ValueAt(Math.Min(level + 1, def.MaxLevel), def.MaxLevel);
                    string amount = CardText.Amount(effect, next);
                    bool rises = owned != null && !maxed && next != now && amount != null;
                    float textW = 20 + w - textX - (rises ? arrowW + 6 : 0);
                    Kit.Fit(Kit.Label(t, CardText.Describe(effect, now), 19, Kit.Text, look: Kit.Look.Plain), 13).rectTransform.TopLeft(textX, y, textW, 26);
                    if (rises)
                        Kit.Fit(Kit.Label(t, "→ " + amount, 20, Kit.Hp, TextAlignmentOptions.MidlineRight), 14).rectTransform.TopLeft(20 + w - arrowW, y, arrowW, 26);
                    y += 28;
                }
                y += 6;
            }
            // 각성 안내는 아래 "필요한 것"과 겹치지 않을 때만
            if (def.Awakened != null && y + 28 < 648)
                Kit.Label(t, L.F("archive.awakenNote", CardText.JobName(def.Job)), 16, Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(20, y + 2, w, 24);
        }

        /// <summary>필요한 것 (재료 · 골드: 모자라면 붉게) + 아래 강화 띠 두 개.</summary>
        private void BuildCosts(CardDefinition def, OwnedCard owned)
        {
            const float top = 652, w = DetailWidth - 40;
            var t = detail;
            Kit.Label(t, L.T("archive.needs"), 20, Kit.Cyan).rectTransform.TopLeft(20, top, 200, 30);
            Kit.Label(t, L.T("archive.dungeonShort"), 16, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain).rectTransform.TopLeft(140, top, w - 120, 30);
            Kit.Hairline(t, 20, top + 34, w, 0.45f);

            bool canLevel = owned != null && owned.Level < def.MaxLevel;
            int materials = canLevel ? CardUpgrade.MaterialCost(def, owned.Level) : 0;
            int gold = canLevel ? CardUpgrade.GoldCost(owned.Level) : 0;
            CostRow(t, L.T("archive.materials"), Kit.Coin.Material, canLevel ? $"× {materials}" : "—", profile.Materials, !canLevel || profile.Materials >= materials, top + 42);
            CostRow(t, L.T("archive.gold"), Kit.Coin.Gold, canLevel ? gold.ToString("N0") : "—", profile.Gold, !canLevel || profile.Gold >= gold, top + 70);

            bool enabled = CardUpgrade.CanUpgrade(profile, def.Id) == null;
            ActionBand(L.T("archive.upgradeFive"), false, enabled, () => Upgrade(5), 20, 196);
            ActionBand(L.T("archive.upgrade"), true, enabled, () => Upgrade(1), 230, DetailWidth - 230);
        }

        /// <summary>판 아래 띠 하나. 결정(강화)은 붉은 밀랍색, 아니면 남색. 못 하면 흐리게.</summary>
        private void ActionBand(string text, bool decision, bool enabled, Action run, float x, float width)
        {
            const int h = 60;
            var band = Ui.Rect(detail, "Action").gameObject.AddComponent<Image>();
            band.sprite = KitArt.Chevron((int)width, h, 20, (0, 0.85f), (1, 1));
            band.color = !enabled ? Ui.Hex("#2A2F3A") : decision ? Kit.Wax : Kit.Navy;
            band.rectTransform.TopLeft(x, PanelHeight - h - 16, width, h);
            Kit.Fade(band.transform, "Top", Color.white, (0, enabled ? 0.5f : 0.15f), (1, 0.1f)).rectTransform.TopLeft(20, 0, width - 20, 1);
            var label = Kit.Label(band.transform, text, decision ? 26 : 21, enabled ? Color.white : Kit.Dim, TextAlignmentOptions.Center, decision ? Kit.Face.Bold : Kit.Face.Regular);
            label.rectTransform.TopLeft(16, 0, width - 16, h);
            var press = band.gameObject.AddComponent<KitPress>();
            press.Label = label;
            press.Rest = label.color;
            press.Hover = enabled ? (decision ? Ui.Hex("#FFE6B0") : Kit.Cyan) : label.color;
            press.Run = run;
        }

        private static void CostRow(Transform parent, string name, Kit.Coin coin, string need, int have, bool enough, float y)
        {
            Kit.CoinMark(parent, coin, 20).rectTransform.TopLeft(20, y + 3, 20, 20);
            Kit.Label(parent, name, 19, Kit.Text, look: Kit.Look.Plain).rectTransform.TopLeft(48, y, 160, 26);
            Kit.Label(parent, need, 21, enough ? Kit.Hp : Ui.Hex("#F3A79C"), TextAlignmentOptions.MidlineRight).rectTransform.TopRight(150, y, 140, 26);
            Kit.Label(parent, L.F("archive.have", have), 16, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain).rectTransform.TopRight(20, y, 120, 26);
        }

        private static System.Collections.IEnumerator FloatUp(RectTransform rect)
        {
            var start = rect.anchoredPosition;
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            yield return Anim.Tween(1.1f, t =>
            {
                rect.anchoredPosition = start + new Vector2(0, 120 * t);
                group.alpha = t < 0.6f ? 1 : 1 - (t - 0.6f) / 0.4f;
            });
            UnityEngine.Object.Destroy(rect.gameObject);
        }

        private void Upgrade(int times)
        {
            string problem = CardUpgrade.CanUpgrade(profile, selectedId);
            if (problem != null)
            {
                toast(problem);
                return;
            }
            int before = profile.Find(selectedId).Level;
            int gained = CardUpgrade.Upgrade(profile, selectedId, times);
            ProfileStore.Save(profile);
            Sound.Play("sfx_stamp", "sfx_buff");
            Refresh();

            // 카드가 한 번 크게 숨 쉬고 금빛이 터진다
            var holder = detail.Find("Card");
            if (holder != null)
            {
                host.StartCoroutine(Anim.Punch(holder, 0.1f, 0.3f));
                var burst = Ui.Icon(detail, "Effects/fx_critical", 380);
                if (burst != null)
                {
                    burst.rectTransform.position = holder.position + new Vector3(0, -CardWidget.Height * CardScale / 2, 0) * holder.lossyScale.y;
                    host.StartCoroutine(Anim.Burst(burst, Kit.Gold, 0.5f));
                }
                // "Lv 19 → 24" 가 위로 떠오른다
                int after = profile.Find(selectedId).Level;
                var rise = Kit.Label(detail, L.F("archive.leveled", before, after), 44, Kit.Gold, TextAlignmentOptions.Center, Kit.Face.Bold);
                rise.rectTransform.anchorMin = rise.rectTransform.anchorMax = new Vector2(0.5f, 1);
                rise.rectTransform.sizeDelta = new Vector2(420, 56);
                rise.rectTransform.anchoredPosition = new Vector2(0, -170);
                host.StartCoroutine(FloatUp(rise.rectTransform));
            }
            toast(gained < times ? L.F("archive.leveledShort", before, before + gained) : L.F("archive.leveled", before, before + gained));
        }

        private static string SourceName(CardSource source) => L.T("source." + char.ToLowerInvariant(source.ToString()[0]) + source.ToString().Substring(1));
    }
}
