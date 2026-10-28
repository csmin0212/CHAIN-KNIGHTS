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
    /// 카드 도감과 강화. 왼쪽 열은 수집 현황과 필터, 가운데는 84장 전부 (못 얻은 카드는 실루엣),
    /// 오른쪽은 고른 카드의 실제 모습과 강화. 강화하면 무엇이 얼마나 오르는지(통상·각성) 미리 보여 준다.
    /// 뼈대는 Docs/UI_스타일.md "덱 편성 / 도감 / 보급".
    /// </summary>
    public sealed class CollectionScreen
    {
        private const float GridWidth = 148, GridHeight = 208;
        private const float ColumnX = 24, ColumnWidth = 260, Top = 124;

        private readonly PlayerProfile profile;
        private readonly MonoBehaviour host;
        private readonly Action<string> toast;
        private readonly Action onBack;

        private Job? jobFilter;
        private Element? elementFilter;
        private int selectedId;

        private RectTransform gridContent, detail, jobColumn, elementRows;
        private Text countLabel, goldLabel, materialLabel;
        private Image countFill;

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
            Ui.Backdrop(layer, 0.82f);
            Ui.Header(layer, "카드 도감", "출시 카드 84장 · 고른 카드는 오른쪽에서 강화한다", "◀ 접수대", onBack);

            BuildColumn(layer);
            BuildGrid(layer);

            var panel = Ui.Frame(layer, "Detail");
            ((RectTransform)panel.transform.parent).TopRight(24, Top, 564, 916);
            detail = (RectTransform)panel.transform;

            Refresh();
        }

        // ───────────────────────── 왼쪽 열: 현황과 필터 ─────────────────────────

        private void BuildColumn(Transform layer)
        {
            Ui.Section(layer, "수집", ColumnX, Top, ColumnWidth);
            countLabel = Ui.Number(layer, "", Ui.H3, Ui.GoldHi);
            countLabel.rectTransform.TopLeft(ColumnX, Top + 26, ColumnWidth, 30);
            var total = Ui.Label(layer, $"/ {CardCatalog.All.Count}", Ui.Small, Ui.Dim, TextAnchor.MiddleRight);
            total.rectTransform.TopLeft(ColumnX, Top + 26, ColumnWidth, 30);
            var barRect = Ui.Rect(layer, "Progress");
            barRect.TopLeft(ColumnX, Top + 62, ColumnWidth, 10);
            countFill = Ui.Bar(barRect, Ui.Gold);

            goldLabel = WalletRow(layer, "골드", "UI/ui_cost_coin", Top + 88);
            materialLabel = WalletRow(layer, "강화 재료", "Icons/icon_skill_support", Top + 136);

            Ui.Section(layer, "직업", ColumnX, Top + 192, ColumnWidth);
            jobColumn = Ui.Rect(layer, "Jobs");
            jobColumn.TopLeft(ColumnX, Top + 218, ColumnWidth, 6 * 72);

            Ui.Section(layer, "속성", ColumnX, Top + 666, ColumnWidth);
            elementRows = Ui.Rect(layer, "Elements");
            elementRows.TopLeft(ColumnX, Top + 692, ColumnWidth, 80);
        }

        /// <summary>재화 한 줄: 플레이트에 아이콘, 이름, 수량.</summary>
        private static Text WalletRow(Transform layer, string name, string icon, float y)
        {
            var row = Ui.Plate(layer, name, 0.9f, 4);
            row.rectTransform.TopLeft(ColumnX, y, ColumnWidth, 40);
            row.raycastTarget = false;
            var mark = Ui.Icon(row.transform, icon, 24);
            if (mark != null)
                mark.rectTransform.At(0, 0.5f, 22, 0, 24, 24);
            var label = Ui.Label(row.transform, name, Ui.Small, Ui.Dim);
            label.rectTransform.Inset(42, 0, 12, 0);
            var amount = Ui.Number(row.transform, "", Ui.Body, Ui.Paper, TextAnchor.MiddleRight);
            amount.rectTransform.Inset(42, 0, 14, 0);
            return amount;
        }

        private void RefreshFilters()
        {
            Ui.Clear(jobColumn);
            float y = 0;
            JobRow(jobColumn, "전체", null, jobFilter == null, y, () => jobFilter = null);
            y += 72;
            foreach (var job in PlayerProfile.Jobs.Concat(new[] { Job.None }))
            {
                var value = job;
                JobRow(jobColumn, CardText.JobName(job), job, jobFilter == job, y, () => jobFilter = value);
                y += 72;
            }

            Ui.Clear(elementRows);
            var all = Ui.Chip(elementRows, "모든 속성", elementFilter == null, () => PickElement(null), ColumnWidth);
            ((RectTransform)all.transform).TopLeft(0, 0, ColumnWidth, 32);
            float chipWidth = (ColumnWidth - 4 * 8) / 5f;
            int i = 0;
            foreach (Element element in Enum.GetValues(typeof(Element)))
            {
                var value = element;
                var chip = Ui.Chip(elementRows, CardText.ElementName(element), elementFilter == element, () => PickElement(value), chipWidth);
                ((RectTransform)chip.transform).TopLeft(i * (chipWidth + 8), 40, chipWidth, 32);
                // 선택한 속성 칩은 황동 대신 그 속성 색으로
                if (elementFilter == element)
                {
                    var fill = chip.transform.Find("Fill")?.GetComponent<Image>();
                    if (fill != null)
                        fill.color = Ui.ElementColor(element);
                    var label = chip.GetComponentInChildren<Text>();
                    if (label != null)
                        label.color = Ui.Memo;
                }
                i++;
            }
        }

        /// <summary>직업 필터 한 줄: 플레이트에 초상화(없으면 마름모·구골)와 이름. 선택은 황동 선.</summary>
        private void JobRow(Transform parent, string name, Job? job, bool on, float y, Action pick)
        {
            var row = Ui.Plate(parent, name, on ? 0.98f : 0.86f, 4, on ? Ui.Panel2 : null, on ? Ui.Gold : null);
            row.rectTransform.TopLeft(0, y, ColumnWidth, 64);
            var glow = Ui.Box(row.transform, "Glow", Ui.GoldHi, 4);
            glow.rectTransform.Fill();
            glow.raycastTarget = false;
            glow.color = Ui.GoldHi.WithAlpha(0);
            glow.transform.SetSiblingIndex(0);

            if (job == null)
            {
                Ui.Diamond(row.transform, on ? Ui.GoldHi : Ui.GoldDark, 12).rectTransform.At(0, 0.5f, 32, 0, 12, 12).Rotate(45);
            }
            else if (job == Job.None)
            {
                var golem = Ui.Icon(row.transform, "Enemies/enemy_golem", 44);
                if (golem != null)
                {
                    golem.rectTransform.At(0, 0.5f, 32, 0, 44, 44);
                    golem.color = on ? Color.white : new Color(0.75f, 0.75f, 0.75f);
                }
                else
                    Ui.Diamond(row.transform, Ui.GoldDark, 12).rectTransform.At(0, 0.5f, 32, 0, 12, 12).Rotate(45);
            }
            else
            {
                var portrait = Ui.Portrait(row.transform, job.Value, 44, 3);
                portrait.rectTransform.At(0, 0.5f, 32, 0, 44, 44);
            }
            var label = Ui.Heading(row.transform, name, Ui.H3, on ? Ui.GoldHi : Ui.Text);
            label.rectTransform.Inset(64, 0, 12, 0);
            int count = job == null ? profile.Cards.Count : profile.Cards.Count(c => CardCatalog.Get(c.CardId).Job == job);
            int total = job == null ? CardCatalog.All.Count : CardCatalog.All.Count(c => c.Job == job);
            var tally = Ui.Number(row.transform, $"{count}/{total}", Ui.Caption, Ui.Dim, TextAnchor.MiddleRight);
            tally.rectTransform.Inset(64, 0, 14, 0);

            Ui.MakeButton(row, () =>
            {
                pick();
                RefreshFilters();
                RefreshGrid();
            }, glow, 1.01f);
        }

        private void PickElement(Element? element)
        {
            elementFilter = element;
            RefreshFilters();
            RefreshGrid();
        }

        // ───────────────────────── 가운데: 카드 격자 ─────────────────────────

        private void BuildGrid(Transform layer)
        {
            var panel = Ui.Frame(layer, "Cards");
            ((RectTransform)panel.transform.parent).TopLeft(308, Top, 1000, 916);

            var viewport = Ui.Rect(panel.transform, "Viewport");
            viewport.Fill();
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
            grid.padding = new RectOffset(10, 10, 10, 10);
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
            countLabel.text = profile.Cards.Count.ToString();
            countFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(profile.Cards.Count / (float)CardCatalog.All.Count), 1);
            goldLabel.text = profile.Gold.ToString("N0");
            materialLabel.text = profile.Materials.ToString("N0");
            RefreshFilters();
            RefreshGrid();
            RefreshDetail();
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
                    var ring = Ui.Box(card, "Selected", Ui.GoldHi, 6);
                    ring.rectTransform.Fill(inset: -3);
                    ring.raycastTarget = false;
                    ring.transform.SetAsFirstSibling();
                }
                if (owned != null && owned.Level >= def.MaxLevel)
                    MiniCard.Badge(card, "MAX");
                MiniCard.MakeInteractive(card, () =>
                {
                    selectedId = id;
                    RefreshGrid();
                    RefreshDetail();
                }, null);
            }
            if (cards.Count == 0)
            {
                var empty = Ui.Label(gridContent, "조건에 맞는 카드가 없습니다", Ui.Small, Ui.Dim, TextAnchor.UpperCenter);
                empty.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                empty.rectTransform.Fill(0, 1, 1, 1);
                empty.rectTransform.offsetMin = new Vector2(0, -60);
            }
        }

        /// <summary>오른쪽: 실제 카드, 정보, 강화하면 오르는 수치, 비용, 강화 버튼.</summary>
        private void RefreshDetail()
        {
            Ui.Clear(detail);
            if (selectedId == 0 || !CardCatalog.TryGet(selectedId, out var def))
            {
                var empty = Ui.Label(detail, "카드를 고르면 여기에 자세히 보인다", Ui.Small, Ui.Dim, TextAnchor.MiddleCenter);
                empty.rectTransform.Fill();
                return;
            }
            var owned = profile.Find(def.Id);
            int level = owned?.Level ?? 1;

            var cardHolder = Ui.Rect(detail, "Card");
            cardHolder.anchorMin = cardHolder.anchorMax = new Vector2(0.5f, 1);
            cardHolder.pivot = new Vector2(0.5f, 1);
            cardHolder.anchoredPosition = new Vector2(0, -24);
            cardHolder.sizeDelta = new Vector2(CardWidget.Width, CardWidget.Height);
            var card = CardWidget.Build(cardHolder, new CardInstance(0, def, level), def.Job, false, true, () => { });
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;
            foreach (var graphic in card.GetComponentsInChildren<Graphic>())
                graphic.raycastTarget = false;
            if (owned == null)
            {
                MiniCard.Shade(card, 0.7f);
                var stamp = Ui.Stamp(card, "미발견", Ui.Wax, 140, 28);
                stamp.At(0.5f, 0.5f, 0, 0, 140, 140).Rotate(-14);
            }

            BuildInfo(def, owned, level);
            BuildUpgradePreview(def, owned);
            BuildCosts(def, owned);
        }

        /// <summary>정보 플레이트: 이름, 분류, 번호·획득, 보유, 레벨 바.</summary>
        private void BuildInfo(CardDefinition def, OwnedCard owned, int level)
        {
            var plate = Ui.Plate(detail, "Info", 0.9f, 4);
            plate.rectTransform.TopLeft(16, 366, 516, 150);
            plate.raycastTarget = false;
            var t = plate.transform;

            var name = Ui.Heading(t, def.NameKo, Ui.H3, Ui.GoldHi);
            name.rectTransform.TopLeft(16, 10, 360, 30);
            var stars = Ui.Label(t, owned != null ? $"{CardText.Stars(def.Rarity)} · Lv {level} / {def.MaxLevel}" : CardText.Stars(def.Rarity), Ui.Small, def.Rarity >= 4 ? Ui.GoldHi : Ui.Dim, TextAnchor.MiddleRight, bold: true);
            stars.rectTransform.TopRight(16, 10, 200, 30);

            Row(t, "분류", $"{CardText.JobName(def.Job)} · {CardText.ElementName(def.Element)} · {CategoryName(def.Category)} · 코스트 {def.Cost}", 46);
            Row(t, "획득", $"No. {def.Id} · {SourceName(def.Source)}", 70);
            if (owned != null)
            {
                Row(t, "보유", owned.Copies > 1 ? $"{owned.Copies}장 · 겹친 {owned.Copies - 1}장은 명성으로" : "1장", 94);
                var barRect = Ui.Rect(t, "Level");
                barRect.TopLeft(16, 126, 484, 10);
                var fill = Ui.Bar(barRect, Ui.Gold);
                fill.rectTransform.anchorMax = new Vector2(level / (float)def.MaxLevel, 1);
            }
            else
            {
                var missing = Ui.Label(t, "아직 얻지 못한 카드", Ui.Small, Ui.Danger, TextAnchor.MiddleLeft, bold: true);
                missing.rectTransform.TopLeft(16, 94, 200, 22);
                string how = def.Source == CardSource.Gacha ? "길드 보급에서 나온다" : def.Source == CardSource.RaidDrop ? "레이드 보상으로 얻는다" : "";
                var hint = Ui.Label(t, how, Ui.Caption, Ui.Dim);
                hint.rectTransform.TopLeft(16, 118, 484, 20);
            }
        }

        /// <summary>이름표 / 값 한 줄.</summary>
        private static void Row(Transform parent, string key, string value, float y)
        {
            var label = Ui.Label(parent, key, Ui.Caption, Ui.Dim, TextAnchor.MiddleLeft, bold: true);
            label.rectTransform.TopLeft(16, y, 44, 22);
            var text = Ui.Label(parent, value, Ui.Small, Ui.Text);
            text.rectTransform.TopLeft(64, y, 436, 22);
        }

        /// <summary>강화하면 (Lv n → n+1) 통상과 각성 효과가 각각 얼마나 오르는지.</summary>
        private void BuildUpgradePreview(CardDefinition def, OwnedCard owned)
        {
            var plate = Ui.Plate(detail, "Preview", 0.9f, 4);
            plate.rectTransform.TopLeft(16, 532, 516, 190);
            plate.raycastTarget = false;
            var t = plate.transform;

            int level = owned?.Level ?? 1;
            bool maxed = owned != null && level >= def.MaxLevel;
            string head = owned == null ? "레벨 1 효과" : maxed ? $"최대 레벨 ({level})" : $"강화하면 · Lv {level} → {level + 1}";
            var title = Ui.Label(t, head, Ui.Small, Ui.Gold, TextAnchor.MiddleLeft, bold: true);
            title.rectTransform.TopLeft(16, 10, 484, 22);
            Ui.Rule(t, 16, 38, 484);

            var rows = new List<(string label, Color color, CardSkill skill)> { ("통상", Ui.Dim, def.Normal) };
            if (def.Awakened != null)
                rows.Add(($"각성 · {CardText.JobName(def.Job)}", Ui.GoldHi, def.Awakened));

            float y = 48;
            foreach (var (label, color, skill) in rows)
            {
                var name = Ui.Label(t, label, Ui.Caption, color, TextAnchor.MiddleLeft, bold: true);
                name.rectTransform.TopLeft(16, y, 110, 22);
                foreach (var effect in skill.Effects)
                {
                    int now = effect.ValueAt(level, def.MaxLevel);
                    int next = effect.ValueAt(Math.Min(level + 1, def.MaxLevel), def.MaxLevel);
                    var text = Ui.Label(t, CardText.Describe(effect, now), Ui.Small, Ui.Text);
                    text.rectTransform.TopLeft(130, y, 260, 22);
                    if (owned != null && !maxed && next != now)
                    {
                        var up = Ui.Number(t, $"→ {next:N0}", Ui.Small, Ui.Good, TextAnchor.MiddleRight);
                        up.rectTransform.TopRight(16, y, 100, 22);
                    }
                    y += 24;
                }
                y += 6;
            }
            if (def.Awakened != null)
            {
                var note = Ui.Label(t, $"{CardText.JobName(def.Job)}가 쓰면 각성 스킬이 나간다.", Ui.Caption, Ui.Dim);
                note.rectTransform.anchorMin = new Vector2(0, 0);
                note.rectTransform.anchorMax = new Vector2(1, 0);
                note.rectTransform.offsetMin = new Vector2(16, 8);
                note.rectTransform.offsetMax = new Vector2(-16, 28);
            }
        }

        private void BuildCosts(CardDefinition def, OwnedCard owned)
        {
            var plate = Ui.Plate(detail, "Costs", 0.9f, 4);
            plate.rectTransform.TopLeft(16, 738, 516, 92);
            plate.raycastTarget = false;
            var t = plate.transform;
            var title = Ui.Label(t, "필요한 것", Ui.Small, Ui.Gold, TextAnchor.MiddleLeft, bold: true);
            title.rectTransform.TopLeft(16, 8, 200, 22);
            var source = Ui.Label(t, "재료는 경험치 던전, 골드는 골드 던전에서 · 출격 준비 → 재료 던전", Ui.Caption, Ui.Dim, TextAnchor.MiddleRight);
            source.rectTransform.TopRight(16, 8, 330, 22);

            bool canLevel = owned != null && owned.Level < def.MaxLevel;
            int materials = canLevel ? CardUpgrade.MaterialCost(def, owned.Level) : 0;
            int gold = canLevel ? CardUpgrade.GoldCost(owned.Level) : 0;
            CostRow(t, "강화 재료", "Icons/icon_skill_support", canLevel ? $"× {materials}" : "—", profile.Materials, !canLevel || profile.Materials >= materials, 36);
            CostRow(t, "골드", "UI/ui_cost_coin", canLevel ? gold.ToString("N0") : "—", profile.Gold, !canLevel || profile.Gold >= gold, 60);

            var many = Ui.FrameButton(detail, "5레벨 한 번에", Ui.Body, () => Upgrade(5), out _);
            ((RectTransform)many.transform).BottomLeft(16, 16, 180, 48);
            var once = Ui.PrimaryButton(detail, "강화", Ui.Body, () => Upgrade(1), out _);
            ((RectTransform)once.transform).BottomRight(16, 16, 200, 48);
            bool enabled = CardUpgrade.CanUpgrade(profile, def.Id) == null;
            many.interactable = once.interactable = enabled;
        }

        private static void CostRow(Transform parent, string name, string icon, string need, int have, bool enough, float y)
        {
            var mark = Ui.Icon(parent, icon, 20);
            if (mark != null)
                mark.rectTransform.TopLeft(16, y + 1, 20, 20);
            var label = Ui.Label(parent, name, Ui.Small, Ui.Text);
            label.rectTransform.TopLeft(44, y, 140, 22);
            var needLabel = Ui.Number(parent, need, Ui.Small, enough ? Ui.Good : Ui.Danger, TextAnchor.MiddleRight);
            needLabel.rectTransform.TopRight(130, y, 120, 22);
            var haveLabel = Ui.Label(parent, $"보유 {have:N0}", Ui.Caption, Ui.Dim, TextAnchor.MiddleRight);
            haveLabel.rectTransform.TopRight(16, y, 100, 22);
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
                    burst.rectTransform.position = holder.position;
                    host.StartCoroutine(Anim.Burst(burst, Ui.GoldHi, 0.5f));
                }
                // "Lv 19 → 24" 가 위로 떠오른다
                int after = profile.Find(selectedId).Level;
                var rise = Ui.Number(detail, $"Lv {before} → {after}", Ui.H2, Ui.GoldHi, TextAnchor.MiddleCenter);
                rise.rectTransform.sizeDelta = new Vector2(400, 48);
                rise.rectTransform.position = holder.position;
                rise.AddOutline(0.9f, 2);
                host.StartCoroutine(FloatUp(rise.rectTransform));
            }
            toast(gained < times ? $"Lv {before} → {before + gained} · 재화가 모자라 여기까지" : $"Lv {before} → {before + gained}");
        }

        private static string CategoryName(SkillCategory category)
        {
            switch (category)
            {
                case SkillCategory.Physical: return "물리";
                case SkillCategory.Magic: return "마법";
                case SkillCategory.Support: return "지원";
                case SkillCategory.Defense: return "방어";
                case SkillCategory.Heal: return "치유";
                default: return "방해";
            }
        }

        private static string SourceName(CardSource source)
        {
            switch (source)
            {
                case CardSource.Starter: return "스타터";
                case CardSource.Gacha: return "길드 보급";
                default: return "레이드";
            }
        }
    }
}
