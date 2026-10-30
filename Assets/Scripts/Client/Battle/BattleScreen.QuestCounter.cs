using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 의뢰 접수 (몬스터 헌터 접수대 모티브, Docs/UI_목업_의뢰.html 그대로).
    /// 왼쪽 분류 → 가운데 목록 → 오른쪽 의뢰서로 좁혀 가고, 접수원이 옆에서 한마디 한다.
    /// 「수주」를 누르면 출격 준비(직업·파티)로 간다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private enum QuestCategory { Region, Boss, Dungeon, Raid }

        private QuestCategory counterCategory = QuestCategory.Region;
        private string counterRankFilter; // null = 전체, 그 외 rank key
        private bool counterUnclearedOnly;
        private static readonly Color Silver = Ui.Hex("#B8C4D6");

        private void ShowQuestCounter()
        {
            ClearScreens();
            ApplyBackground(Art.Get("Backgrounds/bg_guild_desk") != null ? "Backgrounds/bg_guild_desk" : "Backgrounds/bg_title");
            Sound.Music("bgm_lobby");
            Ui.Backdrop(overlayLayer, 0.62f);
            Ui.Header(overlayLayer, L.T("counter.title"), L.T("counter.subtitle"), L.T("ui.back"), ShowHome);
            var eyebrow = Ui.Label(overlayLayer, L.T("counter.eyebrow"), Ui.Caption, Ui.Gold, TextAnchor.UpperLeft, bold: true);
            eyebrow.rectTransform.TopLeft(200, 8, 400, 16);
            eyebrow.font = Ui.BannerFont;

            var current = CurrentQuest;
            if (CategoryOf(current) != counterCategory)
                counterCategory = CategoryOf(current);

            CounterWallet();
            CounterCategories();
            CounterReceptionist(current);
            CounterList(current);
            CounterSheet(current);
        }

        private static QuestCategory CategoryOf(QuestDef q)
        {
            if (q.Kind == QuestKind.Raid) return QuestCategory.Raid;
            if (q.Kind == QuestKind.Dungeon) return QuestCategory.Dungeon;
            return q.IsBoss ? QuestCategory.Boss : QuestCategory.Region;
        }

        private static IReadOnlyList<QuestDef> QuestsIn(QuestCategory category)
        {
            switch (category)
            {
                case QuestCategory.Boss: return QuestCatalog.Regions.SelectMany(r => r.Quests).Where(q => q.IsBoss).ToList();
                case QuestCategory.Dungeon: return QuestCatalog.Dungeons;
                case QuestCategory.Raid: return QuestCatalog.Raids;
                default: return QuestCatalog.Regions.SelectMany(r => r.Quests).Where(q => !q.IsBoss).ToList();
            }
        }

        private Color RankColor(QuestDef q)
        {
            if (q.Kind == QuestKind.Raid) return Ui.Wax;
            if (q.RankKey == "rank.gold") return Ui.GoldHi;
            if (q.RankKey == "rank.silver") return Silver;
            return Bronze;
        }

        /// <summary>목록 썸네일과 의뢰서 머리띠에 쓰는 대표 적 그림.</summary>
        private static string EnemyArtFor(QuestDef q)
        {
            if (q.Kind == QuestKind.Raid) return "Enemies/boss_glacies_body";
            if (q.Kind == QuestKind.Dungeon) return q.Id.Contains("gold") ? "Enemies/enemy_gold_fairy" : "Enemies/enemy_chiari_fairy";
            if (q.IsBoss)
                return q.RegionId == "coast" ? "Enemies/enemy_knight_nadezhda" : q.RegionId == "peak" ? "Enemies/enemy_knight_lamorak" : "Enemies/enemy_knight_bors";
            return "Enemies/enemy_golem";
        }

        private static List<Element> ElementsOf(QuestDef q) => q.Waves().SelectMany(w => w).Select(e => e.Element).Distinct().ToList();

        // ───────────────────────── 위: 지갑 ─────────────────────────

        private void CounterWallet()
        {
            var plate = Ui.Plate(overlayLayer, "Wallet", 0.92f, 6, Ui.Ink, Ui.Line);
            plate.rectTransform.TopRight(24, 30, 460, 40);
            plate.raycastTarget = false;
            string text = $"<color=#F4D67B>◉</color> {L.T("home.gold")} <b>{profile.Gold:N0}</b>   <color=#C8352B>◉</color> {L.T("home.tokens")} <b>{profile.Tokens}</b>   <color=#4C9BD6>◆</color> {L.T("home.materials")} <b>{profile.Materials}</b>   <color=#9A9AA6>{L.F("battle.quest.cleared", profile.ClearedQuests.Count, QuestCatalog.All.Count)}</color>";
            var label = Ui.Label(plate.transform, text, Ui.Small, Ui.Text, TextAnchor.MiddleCenter);
            label.rectTransform.Fill();
        }

        // ───────────────────────── 왼쪽: 분류 ─────────────────────────

        private void CounterCategories()
        {
            var panel = Ui.Frame(overlayLayer, "Categories");
            var rect = (RectTransform)panel.transform.parent;
            rect.TopLeft(24, 130, 300, 470);
            var cap = Ui.Label(panel.transform, L.T("counter.categories"), Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
            cap.rectTransform.TopLeft(20, 18, 200, 16);

            var regions = QuestCatalog.Regions;
            var items = new[]
            {
                (QuestCategory.Region, "Lobby/lobby_quest_board", L.T("counter.cat.region"), L.T("counter.cat.regionSub")),
                (QuestCategory.Boss, "Icons/icon_skill_physical", L.T("counter.cat.boss"), L.T("counter.cat.bossSub")),
                (QuestCategory.Dungeon, "UI/ui_cost_gem", L.T("counter.cat.dungeon"), L.T("counter.cat.dungeonSub")),
                (QuestCategory.Raid, "Icons/icon_element_ice", L.T("counter.cat.raid"), L.T("counter.cat.raidSub")),
            };
            float y = 44;
            foreach (var (category, glyph, title, sub) in items)
            {
                var list = QuestsIn(category);
                int cleared = list.Count(q => profile.HasCleared(q.Id));
                bool on = category == counterCategory;
                var captured = category;
                var row = Ui.Plate(panel.transform, title, on ? 0.98f : 0.01f, 8, on ? Ui.Panel2 : (Color?)null, on ? Ui.Gold : (Color?)null);
                row.rectTransform.TopLeft(12, y, 276, 72);
                var glow = HoverRing(row.transform);
                if (on)
                {
                    var bar = Ui.Box(row.transform, "Bar", Ui.Gold, 2);
                    bar.rectTransform.At(0, 0.5f, 2, 0, 4, 60);
                    bar.raycastTarget = false;
                }
                var icon = Ui.Box(row.transform, "Icon", Ui.Panel2, 8);
                icon.rectTransform.At(0, 0.5f, 38, 0, 40, 40);
                icon.raycastTarget = false;
                string catIcon = "Icons/icon_cat_" + category.ToString().ToLowerInvariant();
                var iconImage = Ui.Icon(icon.transform, Art.Get(catIcon) != null ? catIcon : glyph, 30);
                if (iconImage != null)
                {
                    iconImage.rectTransform.At(0.5f, 0.5f, 0, 0, 30, 30);
                    iconImage.color = on ? Color.white : Color.white.WithAlpha(0.6f);
                }
                else
                    Ui.Label(icon.transform, title.Substring(0, 1), Ui.H3, on ? Ui.GoldHi : Ui.Dim, TextAnchor.MiddleCenter, bold: true).rectTransform.Fill();
                var name = Ui.Label(row.transform, title, Ui.Body + 1, on ? Ui.GoldHi : Ui.Text, TextAnchor.UpperLeft, bold: true);
                name.rectTransform.TopLeft(72, 14, 200, 24);
                var small = Ui.Label(row.transform, $"{sub} · {L.F("counter.progress", cleared, list.Count)}", Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
                small.rectTransform.TopLeft(72, 40, 200, 16);
                Ui.MakeButton(row, () =>
                {
                    counterCategory = captured;
                    var first = QuestsIn(captured).FirstOrDefault(q => QuestCatalog.IsUnlocked(q, profile.ClearedQuests) && !profile.HasCleared(q.Id)) ?? QuestsIn(captured)[0];
                    quest = first;
                    ShowQuestCounter();
                }, glow, 1.01f);
                y += 78;
            }

            Ui.Rule(panel.transform, 18, y + 8, 264);
            var rankCap = Ui.Label(panel.transform, L.T("counter.rank"), Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
            rankCap.rectTransform.TopLeft(20, y + 22, 200, 16);
            float cx = 18;
            float cy = y + 44;
            foreach (var (key, label) in new[] { ((string)null, L.T("counter.all")), ("rank.bronze", L.T("rank.bronze")), ("rank.silver", L.T("rank.silver")), ("rank.gold", L.T("rank.gold")) })
            {
                var captured = key;
                float width = label.Length * 14 + 28;
                var chip = Ui.Chip(panel.transform, label, counterRankFilter == key, () => { counterRankFilter = captured; ShowQuestCounter(); }, width, 32);
                ((RectTransform)chip.transform).TopLeft(cx, cy, width, 32);
                cx += width + 6;
            }
            var uncleared = Ui.Chip(panel.transform, L.T("counter.unclearedOnly"), counterUnclearedOnly, () => { counterUnclearedOnly = !counterUnclearedOnly; ShowQuestCounter(); }, 110, 32);
            ((RectTransform)uncleared.transform).TopLeft(18, cy + 38, 110, 32);
        }

        // ───────────────────────── 왼쪽 아래: 접수원 ─────────────────────────

        private void CounterReceptionist(QuestDef q)
        {
            string tip = CounterTip(q);
            var bubble = Ui.Bubble(overlayLayer, "Tip");
            bubble.rectTransform.TopLeft(24, 600, 300, 142);
            bubble.AddShadow(0.5f, 4);
            var who = Ui.Label(bubble.transform, L.T("home.clerk"), Ui.Caption, Ui.PaperFaint, TextAnchor.UpperLeft, bold: true);
            who.rectTransform.TopLeft(34, 30, 250, 16);
            var text = Ui.Label(bubble.transform, tip, Ui.Small, Ui.PaperInk, TextAnchor.UpperLeft);
            text.rectTransform.TopLeft(34, 50, 244, 76);
            text.lineSpacing = 1.35f;

            bool unlocked = QuestCatalog.IsUnlocked(q, profile.ClearedQuests);
            var figure = Ui.Figure(overlayLayer, Job.Priest, 300, 300, out var image, bust: true, expression: unlocked ? "smile" : "trouble", clerk: true);
            figure.BottomLeft(24, 0, 300, 300);
            image.AddShadow(0.5f, 6);
            StartCoroutine(HomeBreathe(image.rectTransform));
        }

        private System.Collections.IEnumerator HomeBreathe(RectTransform rect)
        {
            var start = rect.anchoredPosition;
            float t = 0;
            while (true)
            {
                t += Time.deltaTime;
                rect.anchoredPosition = start + new Vector2(0, Mathf.Sin(t * 1.3f) * 3f);
                yield return null;
            }
        }

        private string CounterTip(QuestDef q)
        {
            if (!QuestCatalog.IsUnlocked(q, profile.ClearedQuests))
                return L.F("counter.tip.locked", QuestCatalog.Get(q.Requires)?.Name);
            var elements = ElementsOf(q);
            string names = string.Join("·", elements.Select(CardText.ElementName));
            string strong = string.Join("·", elements.Select(StrongAgainst).Distinct().Select(CardText.ElementName));
            switch (CategoryOf(q))
            {
                case QuestCategory.Boss: return L.F("counter.tip.boss", names, strong);
                case QuestCategory.Dungeon: return L.T("counter.tip.dungeon");
                case QuestCategory.Raid: return L.T("counter.tip.raid");
                default: return profile.HasCleared(q.Id) ? L.T("counter.tip.done") : L.F("counter.tip.normal", names, strong);
            }
        }

        // ───────────────────────── 가운데: 목록 ─────────────────────────

        private void CounterList(QuestDef current)
        {
            var panel = Ui.Frame(overlayLayer, "QuestList");
            ((RectTransform)panel.transform.parent).TopLeft(348, 130, 690, 926);
            var all = QuestsIn(counterCategory);
            var shown = all.Where(q => (counterRankFilter == null || q.RankKey == counterRankFilter) && (!counterUnclearedOnly || !profile.HasCleared(q.Id))).ToList();

            string title = counterCategory == QuestCategory.Region ? L.T("counter.cat.region") : counterCategory == QuestCategory.Boss ? L.T("counter.cat.boss") : counterCategory == QuestCategory.Dungeon ? L.T("counter.cat.dungeon") : L.T("counter.cat.raid");
            var head = Ui.Heading(panel.transform, title, Ui.H2 - 4, Ui.GoldHi, TextAnchor.MiddleLeft);
            head.rectTransform.TopLeft(20, 14, 200, 32);
            var count = Ui.Label(panel.transform, L.F("counter.count", shown.Count, shown.Count(q => profile.HasCleared(q.Id))), Ui.Caption, Ui.Dim, TextAnchor.MiddleRight);
            count.rectTransform.TopRight(20, 18, 240, 24);
            Ui.Rule(panel.transform, 20, 56, 650);

            // 스크롤 영역
            var viewport = Ui.Rect(panel.transform, "Viewport");
            viewport.Inset(14, 36, 14, 68);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;

            float y = 0;
            string lastGroup = null;
            float selectedY = -1;
            foreach (var q in shown)
            {
                string group = counterCategory == QuestCategory.Region || counterCategory == QuestCategory.Boss ? QuestCatalog.RegionOf(q)?.Name
                    : counterCategory == QuestCategory.Dungeon ? (q.Id.Contains("gold") ? L.T("quest.goldDungeon") : L.T("quest.expDungeon")) : null;
                if (group != null && group != lastGroup)
                {
                    var groupLabel = Ui.Label(content, "■ " + group, Ui.Caption, Ui.Gold, TextAnchor.MiddleLeft, bold: true);
                    groupLabel.rectTransform.TopLeft(8, y + (lastGroup == null ? 0 : 6), 400, 20);
                    y += lastGroup == null ? 26 : 32;
                    lastGroup = group;
                }
                bool selected = q == current;
                if (selected)
                    selectedY = y;
                CounterRow(content, q, selected).TopLeft(0, y, 662, 84);
                y += 92;
            }
            content.sizeDelta = new Vector2(0, y);
            // 고른 의뢰가 보이게 스크롤 (ScrollRect는 내용이 뷰포트보다 길 때만)
            float viewHeight = 926 - 36 - 68;
            if (y > viewHeight && selectedY >= 0)
                content.anchoredPosition = new Vector2(0, Mathf.Clamp(selectedY - viewHeight / 2 + 42, 0, y - viewHeight));

            var hint = Ui.Label(panel.transform, L.T("counter.scrollHint"), Ui.Caption, Ui.Dim, TextAnchor.MiddleCenter);
            hint.rectTransform.Inset(0, 10, 0, 0);
            hint.rectTransform.anchorMax = new Vector2(1, 0);
            hint.rectTransform.offsetMax = new Vector2(0, 30);
        }

        /// <summary>목록 한 행: 등급 메달 · 적 썸네일 · 이름 · 메타 한 줄 · 오른쪽 상태.</summary>
        private RectTransform CounterRow(Transform parent, QuestDef q, bool selected)
        {
            bool unlocked = QuestCatalog.IsUnlocked(q, profile.ClearedQuests);
            bool done = profile.HasCleared(q.Id);
            var row = Ui.Plate(parent, q.Id, selected ? 0.98f : unlocked ? 0.78f : 0.45f, 6, selected ? Ui.Panel2 : (Color?)null, selected ? Ui.Gold : (Color?)null);
            var glow = HoverRing(row.transform);
            var rankColor = RankColor(q);
            var dimText = unlocked ? Ui.Text : Ui.Dim;

            var medal = Ui.Circle(row.transform, "Rank", Ui.Ink);
            medal.rectTransform.At(0, 0.5f, 36, 0, 44, 44);
            medal.raycastTarget = false;
            var rim = Ui.Rect(medal.transform, "Rim").gameObject.AddComponent<Image>();
            rim.sprite = UiSprites.Ring(7);
            rim.color = unlocked ? rankColor : Ui.Dim.WithAlpha(0.5f);
            rim.rectTransform.Fill();
            rim.raycastTarget = false;
            Ui.Heading(medal.transform, q.Rank, Ui.Small, unlocked ? rankColor : Ui.Dim, TextAnchor.MiddleCenter).rectTransform.Fill();

            CounterThumb(row.transform, q, 58, unlocked).At(0, 0.5f, 72, 0, 58, 58);

            var name = Ui.Label(row.transform, q.Name.Split('·').Last().Trim(), Ui.Body + 1, selected ? Ui.GoldHi : dimText, TextAnchor.UpperLeft, bold: true);
            name.rectTransform.TopLeft(120, 18, 380, 26);
            var meta = Ui.Rect(row.transform, "Meta");
            meta.TopLeft(120, 48, 390, 20);
            float mx = 0;
            foreach (var element in ElementsOf(q))
            {
                var dot = Ui.Circle(meta, "El", Ui.ElementColor(element).WithAlpha(unlocked ? 1f : 0.5f));
                dot.rectTransform.At(0, 0.5f, mx + 8, 0, 16, 16);
                dot.raycastTarget = false;
                mx += 18;
            }
            var waves = q.Waves();
            int enemyCount = waves.Sum(w => w.Count);
            string metaText = q.IsBoss || q.Kind == QuestKind.Raid
                ? L.F("counter.metaBoss", q.Kind == QuestKind.Raid ? L.T("battle.kind.raid") : L.T("battle.kind.boss"), waves.Count, q.Reward.Gold)
                : L.F("counter.meta", L.F("counter.enemies", enemyCount), waves.Count, q.Reward.Gold);
            if (q.Reward.DropCardId > 0)
                metaText += $" · <color=#F4D67B><b>{L.T("counter.drop")}</b></color>";
            var metaLabel = Ui.Label(meta, metaText, Ui.Caption + 1, Ui.Dim, TextAnchor.MiddleLeft);
            metaLabel.rectTransform.Inset(mx + 4, 0, 0, 0);

            // 오른쪽 상태
            string tag = !unlocked ? L.T("counter.locked") : done ? L.T("counter.done") : L.T("counter.new");
            var tagColor = !unlocked ? Ui.Dim : done ? Ui.Good : Color.white;
            var tagBg = !unlocked ? Ui.Dim.WithAlpha(0.18f) : done ? Ui.Good.WithAlpha(0.18f) : Ui.Wax;
            var tagBox = Ui.Box(row.transform, "Tag", tagBg, 3);
            float tagWidth = tag.Length * 12 + 18;
            tagBox.rectTransform.TopRight(16, 18, tagWidth, 22);
            tagBox.raycastTarget = false;
            Ui.Label(tagBox.transform, tag, Ui.Caption, tagColor, TextAnchor.MiddleCenter, bold: true).rectTransform.Fill();
            string sub = !unlocked ? (q.Requires != null ? L.F("counter.after", QuestCatalog.Get(q.Requires)?.Name.Split('·').Last().Trim()) : "")
                : done ? (profile.FastestFor(q.Id) > 0 ? L.F("counter.fastest", profile.FastestFor(q.Id)) : "")
                : L.T("counter.coopRange");
            var subLabel = Ui.Label(row.transform, sub, Ui.Caption, Ui.Dim, TextAnchor.MiddleRight);
            subLabel.rectTransform.TopRight(16, 46, 220, 20);

            Ui.MakeButton(row, () =>
            {
                if (!unlocked)
                {
                    Toast(L.F("battle.quest.needFirst", QuestCatalog.Get(q.Requires)?.Name));
                }
                quest = q;
                ShowQuestCounter();
            }, glow, 1.01f);
            return row.rectTransform;
        }

        /// <summary>정사각형으로 자른 적 그림 (가운데 위를 맞춘다). 구골은 속성 색을 입힌다.</summary>
        private RectTransform CounterThumb(Transform parent, QuestDef q, float size, bool unlocked)
        {
            var edge = Ui.Box(parent, "Thumb", Ui.Hex("#0D0E13"), 6);
            edge.rectTransform.sizeDelta = new Vector2(size, size);
            edge.raycastTarget = false;
            var line = Ui.Box(edge.transform, "Line", Color.clear, 6);
            line.rectTransform.Fill();
            line.raycastTarget = false;
            var mask = Ui.Rect(edge.transform, "Mask");
            mask.Fill(inset: 1);
            mask.gameObject.AddComponent<RectMask2D>();
            var sprite = Art.Get(EnemyArtFor(q));
            if (sprite == null)
                return edge.rectTransform;
            var image = Ui.Rect(mask, "Art").gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            var first = q.Waves()[0][0];
            var tint = EnemyArtFor(q) == "Enemies/enemy_golem" ? Color.Lerp(Color.white, Ui.ElementColor(first.Element), 0.45f) : Color.white;
            image.color = unlocked ? tint : Color.Lerp(tint, Ui.Hex("#555555"), 0.8f);
            float scale = Mathf.Max(size / sprite.rect.width, size / sprite.rect.height) * 1.05f;
            // 기사·구골은 얼굴이 위에 오게 위를 맞추고, 용은 몸통 가운데를 보여 준다
            var anchor = q.Kind == QuestKind.Raid ? new Vector2(0.5f, 0.5f) : new Vector2(0.5f, 1);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = anchor;
            image.rectTransform.pivot = anchor;
            image.rectTransform.anchoredPosition = q.Kind == QuestKind.Raid ? Vector2.zero : new Vector2(0, 2);
            image.rectTransform.sizeDelta = new Vector2(sprite.rect.width * scale, sprite.rect.height * scale);
            return edge.rectTransform;
        }

        // ───────────────────────── 오른쪽: 의뢰서 ─────────────────────────

        private void CounterSheet(QuestDef q)
        {
            bool unlocked = QuestCatalog.IsUnlocked(q, profile.ClearedQuests);
            bool done = profile.HasCleared(q.Id);
            var sheet = Ui.Rect(overlayLayer, "Sheet");
            sheet.TopLeft(1062, 130, 834, 926);
            var paper = Ui.GuildPaper(sheet, "Paper", "ui_quest_paper", Ui.Paper);
            paper.rectTransform.Fill();
            paper.raycastTarget = false;
            paper.AddShadow(0.6f, 8);

            // 머리띠: 배경 + 대상 적
            var banner = Ui.Rect(sheet, "Banner");
            banner.TopLeft(0, 0, 834, 250);
            banner.gameObject.AddComponent<RectMask2D>();
            var bannerBg = Ui.Box(banner, "Bg", Ui.Hex("#3A2A1C"), 1);
            bannerBg.rectTransform.Fill();
            bannerBg.raycastTarget = false;
            var scene = Art.Get(q.Background);
            if (scene != null)
            {
                var sceneImage = Ui.Rect(banner, "Scene").gameObject.AddComponent<Image>();
                sceneImage.sprite = scene;
                sceneImage.raycastTarget = false;
                sceneImage.color = Color.white.WithAlpha(0.6f);
                float scale = Mathf.Max(834 / scene.rect.width, 250 / scene.rect.height);
                sceneImage.rectTransform.At(0.5f, 0.5f, 0, 0, scene.rect.width * scale, scene.rect.height * scale);
            }
            var shade = Ui.Scrim(banner, "Shade", Ui.Ink.WithAlpha(0.75f), Ui.Side.Left);
            shade.rectTransform.Fill(0, 0, 0.7f, 1);
            var mainArt = Art.Get(EnemyArtFor(q));
            if (mainArt != null)
            {
                var hero = Ui.Rect(banner, "Hero").gameObject.AddComponent<Image>();
                hero.sprite = mainArt;
                hero.preserveAspect = true;
                hero.raycastTarget = false;
                var first = q.Waves()[0][0];
                hero.color = EnemyArtFor(q) == "Enemies/enemy_golem" ? Color.Lerp(Color.white, Ui.ElementColor(first.Element), 0.45f) : Color.white;
                float h = q.IsBoss ? 290 : 220;
                hero.rectTransform.At(1, 0, -40 - h / 2, h / 2 - 20, h, h);
                hero.AddShadow(0.6f, 6);
            }
            if (q.IsBoss || q.Kind == QuestKind.Normal)
            {
                var golem = Art.Get("Enemies/enemy_golem");
                if (golem != null && q.IsBoss)
                {
                    var side = Ui.Rect(banner, "Side").gameObject.AddComponent<Image>();
                    side.sprite = golem;
                    side.preserveAspect = true;
                    side.raycastTarget = false;
                    side.color = Color.Lerp(Color.white, Ui.ElementColor(ElementsOf(q)[0]), 0.45f).WithAlpha(0.9f);
                    side.rectTransform.At(1, 0, -380, 70, 160, 160);
                }
            }
            string kindEyebrow = (q.Kind == QuestKind.Raid ? "RAID" : q.Kind == QuestKind.Dungeon ? "DUNGEON" : q.IsBoss ? "BOSS QUEST" : "FIELD QUEST") + " · RANK " + RankWord(q);
            var eyebrow = Ui.Label(banner, kindEyebrow, Ui.Caption, Ui.GoldHi, TextAnchor.UpperLeft, bold: true);
            eyebrow.rectTransform.TopLeft(28, 24, 500, 16);
            eyebrow.font = Ui.BannerFont;
            eyebrow.AddShadow(0.8f, 1);
            var title = Ui.Label(banner, q.Name, Ui.H1 - 2, Color.white, TextAnchor.UpperLeft, bold: true, serifFont: true);
            title.rectTransform.TopLeft(28, 44, 600, 52);
            title.AddShadow(0.8f, 3);
            float chipX = 28;
            var elements = ElementsOf(q);
            foreach (var chipText in new[]
            {
                L.F(q.IsBoss ? "counter.chipKnight" : "counter.chipElement", string.Join("·", (q.IsBoss || q.Kind == QuestKind.Raid ? new[] { q.Waves().Last()[0].Element } : elements.AsEnumerable()).Select(CardText.ElementName))),
                L.F("counter.chipWaves", q.Waves().Count),
                L.T("counter.coopRange"),
            })
            {
                float width = chipText.Length * 15 + 30;
                var chip = Ui.Box(banner, "Chip", Ui.Ink.WithAlpha(0.6f), 16);
                chip.rectTransform.TopLeft(chipX, 108, width, 32);
                chip.raycastTarget = false;
                var chipLine = Ui.Rect(chip.transform, "Line").gameObject.AddComponent<Image>();
                chipLine.sprite = UiSprites.Ring(1);
                chipLine.color = Color.white.WithAlpha(0.3f);
                chipLine.rectTransform.Fill();
                chipLine.raycastTarget = false;
                Ui.Label(chip.transform, chipText, Ui.Small, Color.white, TextAnchor.MiddleCenter).rectTransform.Fill();
                chipX += width + 8;
            }
            string regionName = QuestCatalog.RegionOf(q)?.Name ?? (q.Kind == QuestKind.Raid ? L.T("battle.region.iceCave") : L.T("battle.region.fairyWood"));
            var regionLabel = Ui.Label(banner, L.F("counter.regionLine", regionName), Ui.Caption, Color.white.WithAlpha(0.8f), TextAnchor.LowerLeft);
            regionLabel.rectTransform.TopLeft(28, 214, 500, 20);

            // 본문
            float x = 36, y = 272;
            var clientKey = Ui.Label(sheet, L.T("counter.client"), Ui.Small, Ui.PaperFaint, TextAnchor.UpperLeft);
            clientKey.rectTransform.TopLeft(x, y, 100, 22);
            string client = q.Kind == QuestKind.Raid ? L.T("counter.clientRaid") : q.Kind == QuestKind.Dungeon ? L.T("counter.clientDungeon") : L.F("counter.clientRegion", regionName);
            var clientValue = Ui.Label(sheet, client, Ui.Small, Ui.PaperInk, TextAnchor.UpperLeft);
            clientValue.rectTransform.TopLeft(x + 110, y, 640, 22);
            var contentKey = Ui.Label(sheet, L.T("counter.content"), Ui.Small, Ui.PaperFaint, TextAnchor.UpperLeft);
            contentKey.rectTransform.TopLeft(x, y + 30, 100, 22);
            var contentValue = Ui.Label(sheet, q.Description, Ui.Small, Ui.PaperInk, TextAnchor.UpperLeft);
            contentValue.rectTransform.TopLeft(x + 110, y + 30, 650, 60);
            contentValue.lineSpacing = 1.5f;
            Ui.Rule(sheet, x, y + 100, 762, Ui.Hex("#C9B48A"));

            // 왼쪽 열: 목표 · 조건 · 추천 속성 · 내 기록
            float ly = y + 118;
            PaperSection(sheet, L.T("counter.goal"), x, ly);
            ly += 24;
            var waves = q.Waves();
            for (int i = 0; i < waves.Count && i < 4; i++)
            {
                var names = waves[i].GroupBy(e => e.Name).Select(g => g.Count() > 1 ? $"{g.Key} ×{g.Count()}" : g.Key);
                bool bossWave = waves[i].Any(e => e.Parts.Count > 0 || e.Name.Contains(L.T("enemy.knight").Split(' ')[0]));
                string line = $"<b>{L.F("counter.waveLine", i + 1)}</b> {(bossWave ? "<color=#C8352B><b>" : "")}{string.Join(", ", names)}{(bossWave ? "</b></color>" : "")} <color=#7A6A50>HP {waves[i].Sum(e => e.MaxHp):N0}</color>";
                var waveLabel = Ui.Label(sheet, line, Ui.Small, Ui.PaperInk, TextAnchor.UpperLeft);
                waveLabel.rectTransform.TopLeft(x, ly, 380, 24);
                ly += 26;
            }
            ly += 12;
            PaperSection(sheet, L.T("counter.conditions"), x, ly);
            ly += 24;
            var cond1 = Ui.Label(sheet, L.F("counter.condTime", GameSettings.PlanSeconds), Ui.Small, Ui.PaperInk, TextAnchor.UpperLeft);
            cond1.rectTransform.TopLeft(x, ly, 380, 24);
            ly += 26;
            string prereq = q.Requires != null
                ? L.F("counter.condPrereq", QuestCatalog.Get(q.Requires)?.Name) + (unlocked ? " <color=#5FB37A><b>✓</b></color>" : " <color=#C8352B><b>✗</b></color>")
                : L.T("counter.condNone");
            var cond2 = Ui.Label(sheet, prereq, Ui.Small, Ui.PaperInk, TextAnchor.UpperLeft);
            cond2.rectTransform.TopLeft(x, ly, 380, 24);
            ly += 38;
            PaperSection(sheet, L.T("counter.recommended"), x, ly);
            ly += 26;
            float ex = x;
            foreach (var element in elements)
            {
                var strong = StrongAgainst(element);
                var dot = Ui.Circle(sheet, "Rec", Ui.ElementColor(strong));
                dot.rectTransform.TopLeft(ex, ly, 26, 26);
                dot.raycastTarget = false;
                var rec = Ui.Label(sheet, $"<b>{CardText.ElementName(strong)}</b> <color=#7A6A50>{L.F("counter.vs", CardText.ElementName(element))}</color>", Ui.Small, Ui.PaperInk, TextAnchor.MiddleLeft);
                rec.rectTransform.TopLeft(ex + 32, ly, 150, 26);
                ex += 180;
            }
            ly += 44;
            PaperSection(sheet, L.T("counter.record"), x, ly);
            ly += 24;
            int fastest = profile.FastestFor(q.Id);
            var record = Ui.Label(sheet, done ? L.F("counter.recordDone", fastest > 0 ? L.F("counter.turns", fastest) : "—") : L.T("counter.recordNone"), Ui.Small, Ui.PaperInk, TextAnchor.UpperLeft);
            record.rectTransform.TopLeft(x, ly, 380, 24);
            ly += 24;
            var advice = Ui.Label(sheet, L.F("counter.partyAdvice", string.Join("·", elements.Select(StrongAgainst).Distinct().Select(CardText.ElementName))), Ui.Small, Ui.PaperFaint, TextAnchor.UpperLeft);
            advice.rectTransform.TopLeft(x, ly, 380, 24);

            // 오른쪽 열: 보수
            float rx = x + 396, ry = y + 118;
            PaperSection(sheet, L.T("counter.rewards"), rx, ry);
            ry += 26;
            var r = q.Reward;
            var rewards = new List<(string, string, bool)>();
            if (r.Gold > 0) rewards.Add((L.T("home.gold"), r.Gold.ToString("N0"), false));
            if (r.Materials > 0) rewards.Add((L.T("home.materials"), r.Materials.ToString(), false));
            if (r.Tokens > 0) rewards.Add((L.T("home.tokens"), r.Tokens.ToString(), false));
            if (r.Renown > 0) rewards.Add((L.T("counter.renown"), r.Renown.ToString(), false));
            if (r.DropCardId > 0) rewards.Add(($"{L.T("counter.drop")} <size=12><color=#7A6A50>{L.T("counter.dropFirst")}</color></size>", CardText.Stars(CardCatalog.Get(r.DropCardId).Rarity) + " " + CardCatalog.Get(r.DropCardId).NameKo, true));
            foreach (var (key, value, highlight) in rewards)
            {
                var rowBox = Ui.Box(sheet, "Reward", highlight ? Ui.Gold.WithAlpha(0.35f) : Color.white.WithAlpha(0.45f), 4);
                rowBox.rectTransform.TopLeft(rx, ry, 366, 40);
                rowBox.raycastTarget = false;
                if (highlight)
                {
                    var outline = Ui.Rect(rowBox.transform, "Line").gameObject.AddComponent<Image>();
                    outline.sprite = UiSprites.Ring(1);
                    outline.color = Ui.GoldDark;
                    outline.rectTransform.Fill();
                    outline.raycastTarget = false;
                }
                Ui.Label(rowBox.transform, key, Ui.Small, Ui.PaperInk, TextAnchor.MiddleLeft).rectTransform.Inset(12, 0, 120, 0);
                Ui.Label(rowBox.transform, value, Ui.Small, Ui.PaperInk, TextAnchor.MiddleRight, bold: true).rectTransform.Inset(120, 0, 12, 0);
                ry += 46;
            }

            // 도장
            string stampText = !unlocked ? L.T("counter.stampLocked") : done ? L.T("counter.stampDone") : L.T("counter.stampOpen");
            var stamp = Ui.Stamp(sheet, stampText, !unlocked ? Ui.Dim : done ? Bronze : Ui.Wax, 120, stampText.Replace("\n", "").Length > 4 ? 15 : 24);
            stamp.anchorMin = stamp.anchorMax = new Vector2(1, 1);
            stamp.pivot = new Vector2(0.5f, 0.5f);
            stamp.anchoredPosition = new Vector2(-300, -760);
            stamp.Rotate(-12);

            // 아래 버튼
            var party = Ui.FrameButton(sheet, L.T("counter.party"), Ui.Body, () => { ShowPlaza(); }, out _);
            ((RectTransform)party.transform).BottomLeft(36, 28, 190, 48);
            var deck = Ui.FrameButton(sheet, L.T("counter.deck"), Ui.Body, ShowDeck, out var deckLabel);
            deckLabel.color = Ui.Dim;
            ((RectTransform)deck.transform).BottomLeft(236, 28, 120, 48);
            var hint = Ui.Label(sheet, L.T("counter.acceptHint"), Ui.Caption, Ui.PaperFaint, TextAnchor.MiddleRight);
            hint.rectTransform.BottomRight(206, 40, 200, 40);
            var accept = Ui.RoundButton(sheet, L.T("counter.accept"), 36, unlocked ? Ui.Wax : Ui.Dim, () =>
            {
                if (!unlocked)
                {
                    Toast(L.F("battle.quest.needFirst", QuestCatalog.Get(q.Requires)?.Name));
                    return;
                }
                Sound.Play("sfx_stamp", "sfx_button");
                setupRegion = null;
                ShowSetup();
            }, out _);
            ((RectTransform)accept.transform).BottomRight(40, 28, 150, 150);
            StartCoroutine(Pop(sheet));
        }

        /// <summary>호버하면 밝아지는 금색 테두리 (MakeButton의 glow). 상자를 덮지 않아 글씨가 가려지지 않는다.</summary>
        private static Image HoverRing(Transform parent)
        {
            var ring = Ui.Rect(parent, "Glow").gameObject.AddComponent<Image>();
            ring.sprite = UiSprites.Ring(2);
            ring.type = Image.Type.Sliced;
            ring.color = Ui.GoldHi.WithAlpha(0);
            ring.rectTransform.Fill();
            ring.raycastTarget = false;
            return ring;
        }

        private static string RankWord(QuestDef q)
        {
            if (q.Kind == QuestKind.Raid) return q.Rank.ToUpperInvariant();
            return q.RankKey == "rank.gold" ? "GOLD" : q.RankKey == "rank.silver" ? "SILVER" : "BRONZE";
        }

        private static void PaperSection(Transform parent, string text, float x, float y)
        {
            var label = Ui.Label(parent, text, Ui.Caption, Ui.PaperFaint, TextAnchor.UpperLeft, bold: true);
            label.rectTransform.TopLeft(x, y, 300, 18);
        }
    }
}
