using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Net;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 의뢰 게시판 리링크풍 (Docs/UI_목업_리링크.html ③). 규칙 IX: 길드 서류라서 이 화면만 나무 틀 안의 양피지.
    /// 왼쪽 양피지에 분류 탭과 의뢰 목록, 오른쪽에 현장 그림과 의뢰 내용. 고르면 오른쪽만 바뀌고, 수주하면 출격 준비로 간다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private enum QuestCategory { Region, Boss, Dungeon, Raid }

        private QuestCategory counterCategory = QuestCategory.Region;
        private RectTransform counterList, counterPreview;
        // 파티 모집의 호스트가 같이 갈 의뢰를 고르는 중 (Enter = 방으로 돌아가 그 의뢰로, Esc = 방으로)
        private bool counterParty;

        // 목업 .board를 1.2배: left/right 70 → 84, top 100 → 120, bottom 80 → 96
        private const float BoardX = 84, BoardY = 120, BoardW = 1752, BoardH = 864, BoardPad = 31;
        private const float ListW = 850, PreviewX = ListW + BoardPad, PreviewW = 1690 - PreviewX;
        private const float RowH = 72, RowGap = 12, RowsTop = 68;

        private static readonly Color Paper = Ui.Hex("#E6D7B4");
        private static readonly Color PaperInk = Ui.Hex("#3A2F22");
        private static readonly Color PaperKey = Ui.Hex("#8A6A3A");
        private static readonly Color Brass = Ui.Hex("#C9A35E");

        private void ShowQuestCounter()
        {
            counterBack = null;
            OpenQuestCounter(false);
        }

        /// <summary>마을의 장소에서 연다 (요정 숲 → 재료 던전, 옛 관문 → 기사 토벌). 돌아가기는 그 장소로.</summary>
        private QuestCategory? counterForce;
        private Action counterBack;

        private void OpenQuestCounterAt(QuestCategory category, Action back)
        {
            counterForce = category;
            counterBack = back;
            OpenQuestCounter(false);
        }

        /// <summary>의뢰 게시판. party면 파티 모집의 호스트가 같이 갈 의뢰를 고른다 (Enter·Esc 모두 방으로 돌아간다).</summary>
        private void OpenQuestCounter(bool party)
        {
            ClearScreens();
            counterParty = party;
            ApplyBackground(Art.Get("Backgrounds/bg_guild_desk") != null ? "Backgrounds/bg_guild_desk" : "Backgrounds/bg_title");
            Sound.Music("bgm_guild");
            Kit.Blurred(overlayLayer, Art.Get("Backgrounds/bg_guild_desk") ?? Art.Get("Backgrounds/bg_title"), 0.5f);
            counterCategory = counterForce ?? CategoryOf(CurrentQuest);
            counterForce = null;

            var board = Board(overlayLayer, L.T(party ? "plaza.questTitle" : "counter.board"));
            var inner = Ui.Rect(board, "Inner");
            inner.Inset(BoardPad, BoardPad, BoardPad, BoardPad);
            var parchment = Parchment(inner, "List");
            parchment.rectTransform.TopLeft(0, 0, ListW, BoardH - BoardPad * 2);
            counterList = parchment.rectTransform;
            counterPreview = Ui.Rect(inner, "Preview");
            counterPreview.TopLeft(PreviewX, 0, PreviewW, BoardH - BoardPad * 2);
            RefreshCounter();
            StartCoroutine(Pop(board));

            Kit.KeyActions(overlayLayer, () => settingsOpen,
                new Kit.KeyAction { Cap = "Q", Key = Key.Q, Run = () => ShiftCategory(-1) },
                new Kit.KeyAction { Cap = "E", Label = L.T("counter.keyTab"), Key = Key.E, Run = () => ShiftCategory(1) },
                new Kit.KeyAction { Cap = "↑↓", Label = L.T("counter.keyPick"), Key = Key.UpArrow, Run = () => ShiftQuest(-1) },
                new Kit.KeyAction { Key = Key.DownArrow, Run = () => ShiftQuest(1) },
                new Kit.KeyAction { Key = Key.W, Run = () => ShiftQuest(-1) },
                new Kit.KeyAction { Key = Key.S, Run = () => ShiftQuest(1) },
                new Kit.KeyAction { Cap = "Esc", Label = L.T("setup.keyBack"), Key = Key.Escape, Run = party ? (Action)ShowPlaza : (counterBack ?? ShowDesk) }, // 돌아가기는 온 곳으로 (접수대, 또는 마을의 장소)
                new Kit.KeyAction { Cap = "Enter", Label = L.T(party ? "plaza.pickThis" : "counter.accept"), Key = Key.Enter, Primary = true, Run = AcceptQuest });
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

        /// <summary>접수원 한마디: 지금 고른 의뢰에 맞는 조언.</summary>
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

        // ───────────────────────── 고르기 · 수주 ─────────────────────────

        private void SelectQuest(QuestDef q)
        {
            if (q == quest)
                return;
            quest = q;
            Sound.Play("sfx_card_flip", "sfx_button", 0.3f);
            RefreshCounter();
        }

        private void ShiftQuest(int step)
        {
            var list = QuestsIn(counterCategory);
            int index = Mathf.Max(0, list.ToList().IndexOf(CurrentQuest));
            SelectQuest(list[(index + step + list.Count) % list.Count]);
        }

        private void ShiftCategory(int step)
        {
            int count = System.Enum.GetValues(typeof(QuestCategory)).Length;
            OpenCategory((QuestCategory)(((int)counterCategory + step + count) % count));
        }

        /// <summary>분류를 바꾸면 그 분류에서 아직 안 깬 첫 의뢰를 고른다.</summary>
        private void OpenCategory(QuestCategory category)
        {
            if (category == counterCategory)
                return;
            counterCategory = category;
            var list = QuestsIn(category);
            quest = list.FirstOrDefault(q => QuestCatalog.IsUnlocked(q, profile.ClearedQuests) && !profile.HasCleared(q.Id)) ?? list[0];
            Sound.Play("sfx_card_flip", "sfx_button", 0.3f);
            RefreshCounter();
        }

        private void AcceptQuest()
        {
            var q = CurrentQuest;
            if (!QuestCatalog.IsUnlocked(q, profile.ClearedQuests))
            {
                Toast(L.F("battle.quest.needFirst", QuestCatalog.Get(q.Requires)?.Name));
                return;
            }
            Sound.Play("sfx_stamp", "sfx_button");
            if (counterParty && coop != null && coop.IsHost)
            {
                coop.QuestId = q.Id;
                SteamLobby.SetQuest(q.Id);
                coop.Room.SetQuest(q.Id);
                ShowPlaza();
                return;
            }
            setupRegion = null;
            ShowSetup();
        }

        private void RefreshCounter()
        {
            for (int i = counterList.childCount - 1; i >= 0; i--)
            {
                var child = counterList.GetChild(i);
                if (child.name != "Grain")
                    Destroy(child.gameObject);
            }
            Ui.Clear(counterPreview);
            CounterTabs(counterList);
            var current = CurrentQuest;
            var list = QuestsIn(counterCategory);
            for (int i = 0; i < list.Count && i < 8; i++)
                CounterRow(counterList, list[i], list[i] == current).TopLeft(22, RowsTop + i * (RowH + RowGap), ListW - 44, RowH);
            CounterPreview(counterPreview, current);
        }

        // ───────────────────────── 나무 틀 ─────────────────────────

        /// <summary>목업 .board: 짙은 나무 + 황동 테두리 두 겹 + 네 귀퉁이 마름모 + 왼쪽 위 이름표.</summary>
        private static RectTransform Board(Transform layer, string titleText)
        {
            var board = Ui.Rect(layer, "Board");
            board.TopLeft(BoardX, BoardY, BoardW, BoardH);
            var shadow = Ui.Rect(board, "Shadow").gameObject.AddComponent<Image>();
            shadow.sprite = KitArt.Glow;
            shadow.color = Color.black.WithAlpha(0.6f);
            shadow.raycastTarget = false;
            shadow.rectTransform.Fill();
            shadow.rectTransform.offsetMin = new Vector2(-80, -110);
            shadow.rectTransform.offsetMax = new Vector2(80, 50);
            var wood = Ui.Rect(board, "Wood").gameObject.AddComponent<Image>();
            wood.color = Ui.Hex("#2E2116");
            wood.rectTransform.Fill();
            Kit.FadeUp(board, "WoodLight", Ui.Hex("#4A3624"), (0, 0), (1, 1)).rectTransform.Fill();
            Edge(board, "Rim", Brass, BoardW, BoardH, 2, 0);
            Edge(board, "InnerRim", Brass.WithAlpha(0.6f), BoardW - 16, BoardH - 16, 2, 8);

            foreach (var corner in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
            {
                var holder = Ui.Rect(board, "Corner");
                holder.anchorMin = holder.anchorMax = corner;
                holder.sizeDelta = new Vector2(48, 48);
                holder.anchoredPosition = Vector2.zero;
                Kit.Diamond(holder, "Gold", Kit.Gold, 34);
                Kit.Diamond(holder, "Wood", Ui.Hex("#3A2A1B"), 30);
            }

            var tab = Ui.Rect(board, "TitleTab").gameObject.AddComponent<Image>();
            tab.sprite = KitArt.Draw("tab", 128, 100, pen => pen.Fill(1f, 0, 0, 86, 0, 100, 50, 86, 100, 0, 100));
            tab.color = Ui.Hex("#5B3F26");
            tab.raycastTarget = false;
            var title = Kit.Label(tab.transform, titleText, 34, Ui.Hex("#FFF6DD"));
            float width = Kit.Width(title) + 31 + 52;
            tab.rectTransform.TopLeft(48, -31, width, 56);
            title.rectTransform.TopLeft(31, 0, width, 56);
            Edge(tab.transform, "TabRim", Brass, width, 56, 1, 0).sprite = KitArt.Draw("tabRim", 128, 100, pen => pen.Width(1.6f).Line(0, 0.8f, 86, 0.8f, 99, 50, 86, 99.2f, 0, 99.2f, 0, 0.8f));
            return board;
        }

        private static Image Edge(Transform parent, string name, Color color, float w, float h, float stroke, float inset)
        {
            var edge = Ui.Rect(parent, name).gameObject.AddComponent<Image>();
            edge.sprite = KitArt.Outline(Mathf.RoundToInt(w), Mathf.RoundToInt(h), 1, stroke);
            edge.color = color;
            edge.raycastTarget = false;
            edge.rectTransform.Fill(inset: inset);
            return edge;
        }

        /// <summary>양피지 바탕 (위가 밝고 아래가 누렇다).</summary>
        private static Image Parchment(Transform parent, string name)
        {
            var paper = Ui.Rect(parent, name).gameObject.AddComponent<Image>();
            paper.color = Ui.Hex("#E0CFAA");
            var light = Kit.FadeUp(paper.transform, "Grain", Ui.Hex("#EEE2C6"), (0, 0), (1, 1));
            light.rectTransform.Fill();
            return paper;
        }

        // ───────────────────────── 왼쪽: 탭과 목록 ─────────────────────────

        /// <summary>분류 탭 (목업 .tab): 육각 알약, 고른 것은 하늘색.</summary>
        private void CounterTabs(Transform parent)
        {
            var items = new[]
            {
                (QuestCategory.Region, "counter.tab.region"),
                (QuestCategory.Boss, "counter.tab.boss"),
                (QuestCategory.Dungeon, "counter.tab.dungeon"),
                (QuestCategory.Raid, "counter.tab.raid"),
            };
            float x = 22;
            foreach (var (category, key) in items)
            {
                bool on = category == counterCategory;
                var tab = Ui.Rect(parent, "Tab").gameObject.AddComponent<Image>();
                tab.sprite = KitArt.Draw("hexpill", 128, 100, pen => pen.Fill(1f, 8, 0, 92, 0, 100, 50, 92, 100, 8, 100, 0, 50));
                tab.color = on ? Ui.Hex("#7CC4E2") : Ui.Hex("#6E4A30");
                var label = Kit.Label(tab.transform, L.T(key), 18, on ? Ui.Hex("#0F2638") : Ui.Hex("#F3E6C8"), TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain, spacing: 12);
                float width = Kit.Width(label) + 62;
                tab.rectTransform.TopLeft(x, 22, width, 34);
                label.rectTransform.Fill();
                var captured = category;
                var press = tab.gameObject.AddComponent<KitPress>();
                press.Run = () => OpenCategory(captured);
                press.Label = label;
                press.Rest = label.color;
                press.Hover = on ? label.color : Color.white;
                x += width + 7;
            }
        }

        /// <summary>
        /// 목록 한 줄 (목업 .qrow): 왼쪽 갈색 띠, 굵은 이름, 아래 작은 알약(지역 · 무리 · 보스), 오른쪽 CLEAR / NEW / 잠김.
        /// 고른 줄은 하늘색에 흰 테두리와 빛.
        /// </summary>
        private RectTransform CounterRow(Transform parent, QuestDef q, bool selected)
        {
            bool unlocked = QuestCatalog.IsUnlocked(q, profile.ClearedQuests);
            bool done = profile.HasCleared(q.Id);
            float w = ListW - 44;
            var row = Ui.Rect(parent, q.Id);
            if (selected)
            {
                var glow = Ui.Rect(row, "Glow").gameObject.AddComponent<Image>();
                glow.sprite = KitArt.Glow;
                glow.color = Kit.Cyan.WithAlpha(0.7f);
                glow.raycastTarget = false;
                glow.rectTransform.Fill();
                glow.rectTransform.offsetMin = new Vector2(-40, -40);
                glow.rectTransform.offsetMax = new Vector2(40, 40);
            }
            var face = Ui.Rect(row, "Face").gameObject.AddComponent<Image>();
            face.color = selected ? Ui.Hex("#BCE5F4") : Ui.Hex("#DCCBA6");
            face.rectTransform.Fill();
            var shine = Kit.Fade(face.transform, "Shine", selected ? Ui.Hex("#E2F4FB") : Ui.Hex("#E6D9BA"), (0, 0), (1, 1));
            shine.rectTransform.Fill();
            var band = Ui.Rect(face.transform, "Band").gameObject.AddComponent<Image>();
            band.color = selected ? Ui.Hex("#2F7FA8") : PaperKey;
            band.raycastTarget = false;
            band.rectTransform.TopLeft(0, 0, 5, RowH);
            if (selected)
                Edge(face.transform, "Rim", Color.white, w, RowH, 2, 0);

            var ink = unlocked ? PaperInk : PaperInk.WithAlpha(0.55f);
            Kit.Label(face.transform, q.Name, 20, ink, face: Kit.Face.Bold, look: Kit.Look.Plain).rectTransform.TopLeft(22, 6, w - 200, 32);

            var chips = new List<(string text, bool red)>();
            var region = QuestCatalog.RegionOf(q);
            if (region != null)
                chips.Add((region.Name, false));
            else if (q.Kind == QuestKind.Dungeon)
                chips.Add((q.Id.Contains("gold") ? L.T("quest.goldDungeon") : L.T("quest.expDungeon"), false));
            chips.Add((L.F("setup.waves", q.Waves().Count), false));
            if (q.IsBoss)
                chips.Add((L.T("counter.chip.boss"), true));
            if (q.Kind == QuestKind.Raid)
                chips.Add((L.T("counter.chip.raid"), true));
            float cx = 22;
            foreach (var (text, red) in chips)
            {
                var chip = Ui.Rect(face.transform, "Chip").gameObject.AddComponent<Image>();
                chip.color = (red ? Ui.Hex("#8E3A2F") : Ui.Hex("#5D7A8C")).WithAlpha(unlocked ? 1 : 0.55f);
                chip.raycastTarget = false;
                var label = Kit.Label(chip.transform, text, 15, Color.white, TextAlignmentOptions.Center, look: Kit.Look.Plain);
                float cw = Kit.Width(label) + 20;
                chip.sprite = KitArt.Outline(Mathf.RoundToInt(cw), 22, 10, 2, filled: true);
                chip.rectTransform.TopLeft(cx, 41, cw, 22);
                label.rectTransform.Fill();
                cx += cw + 7;
            }

            if (done)
            {
                var clear = Kit.Label(face.transform, "CLEAR", 26, Ui.Hex("#2F7FA8"), TextAlignmentOptions.MidlineRight, Kit.Face.Title, Kit.Look.Plain);
                clear.fontStyle = FontStyles.Italic;
                clear.rectTransform.TopRight(22, 0, 200, RowH);
            }
            else if (!unlocked)
            {
                Kit.Label(face.transform, L.F("counter.after", QuestCatalog.Get(q.Requires)?.Name.Split('·').Last().Trim()), 16, PaperKey, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain)
                    .rectTransform.TopRight(22, 0, 260, RowH);
            }
            else
            {
                var badge = Ui.Rect(face.transform, "New").gameObject.AddComponent<Image>();
                badge.color = Kit.Wax;
                badge.raycastTarget = false;
                badge.rectTransform.TopRight(22, (RowH - 26) / 2, 64, 26);
                Kit.Label(badge.transform, L.T("counter.new"), 16, Color.white, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain).rectTransform.Fill();
            }

            var press = face.gameObject.AddComponent<CounterRowPress>();
            press.Shine = shine;
            press.Run = () =>
            {
                if (q == CurrentQuest)
                    AcceptQuest();
                else
                    SelectQuest(q);
            };
            return row;
        }

        // ───────────────────────── 오른쪽: 현장과 의뢰 내용 ─────────────────────────

        /// <summary>목업 .preview: 위 현장 그림(배경 + 적), 아래 양피지에 목적 · 무리 · 보수 · 접수원 한마디.</summary>
        private void CounterPreview(Transform parent, QuestDef q)
        {
            const float imageH = 456;
            var frame = Ui.Rect(parent, "Scene").gameObject.AddComponent<Image>();
            frame.color = Ui.Hex("#1A140E");
            frame.rectTransform.TopLeft(0, 0, PreviewW, imageH);
            frame.gameObject.AddComponent<RectMask2D>();
            // 의뢰 일러스트가 있으면 그 한 장, 없으면 지역 배경 위에 대표 적을 세운다
            var illustration = QuestArt.Get(q);
            var scene = illustration ?? Art.Get(q.Background);
            if (scene != null)
            {
                var sceneImage = Ui.Rect(frame.transform, "Field").gameObject.AddComponent<Image>();
                sceneImage.sprite = scene;
                sceneImage.raycastTarget = false;
                float scale = Mathf.Max(PreviewW / scene.rect.width, imageH / scene.rect.height);
                sceneImage.rectTransform.At(0.5f, 0.5f, 0, 0, scene.rect.width * scale, scene.rect.height * scale);
            }
            var enemy = illustration == null ? Art.Get(EnemyArtFor(q)) : null;
            if (enemy != null)
            {
                var enemyImage = Ui.Rect(frame.transform, "Enemy").gameObject.AddComponent<Image>();
                enemyImage.sprite = enemy;
                enemyImage.preserveAspect = true;
                enemyImage.raycastTarget = false;
                enemyImage.rectTransform.BottomRight(48, 12, 360, 360);
                StartCoroutine(Anim.Pop(enemyImage.transform, 0.3f));
            }
            var shade = Kit.FadeUp(frame.transform, "Shade", Color.black, (0, 0.78f), (1, 0));
            shade.rectTransform.Fill(0, 0, 1, 0);
            shade.rectTransform.offsetMax = new Vector2(0, 110);
            Kit.Label(frame.transform, q.Name, 31, Color.white).rectTransform.BottomLeft(24, 14, PreviewW - 48, 44);
            Edge(frame.transform, "Rim", Brass, PreviewW, imageH, 2, 0);

            var info = Parchment(parent, "Info");
            const float infoY = imageH + 19;
            float infoH = BoardH - BoardPad * 2 - infoY;
            info.rectTransform.TopLeft(0, infoY, PreviewW, infoH);

            var r = q.Reward;
            var parts = new List<string>();
            if (r.Gold > 0) parts.Add(L.F("battle.reward.gold", r.Gold));
            if (r.Materials > 0) parts.Add(L.F("battle.reward.materials", r.Materials));
            if (r.Tokens > 0) parts.Add(L.F("battle.reward.tokens", r.Tokens));
            if (r.Renown > 0) parts.Add(L.F("battle.reward.renown", r.Renown));
            if (r.DropCardId > 0) parts.Add(L.F("battle.reward.card", CardCatalog.Get(r.DropCardId).Name));
            int enemies = q.Waves().Sum(w => w.Count);
            var rows = new[]
            {
                (L.T("counter.pv.goal"), q.Description),
                (L.T("counter.pv.waves"), L.F("counter.pv.wavesLine", q.Waves().Count, enemies)),
                (L.T("counter.pv.reward"), $"<color=#9B2F25>{string.Join(" · ", parts)}</color>"),
                (L.T("counter.pv.clerk"), CounterTip(q)),
            };
            float y = 18;
            foreach (var (key, value) in rows)
            {
                Kit.Label(info.transform, key, 21, PaperKey, face: Kit.Face.Bold, look: Kit.Look.Plain).rectTransform.TopLeft(24, y, 100, 30);
                var text = Kit.Label(info.transform, value, 21, PaperInk, TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
                text.textWrappingMode = TextWrappingModes.Normal;
                text.rectTransform.TopLeft(128, y + 2, PreviewW - 152, 120);
                float height = text.GetPreferredValues(value, PreviewW - 152, 0).y;
                y += Mathf.Max(34, height + 12);
            }
        }
    }

    /// <summary>의뢰 목록 한 줄: 올리면 살짝 밝아지고, 누르면 고르기 (고른 줄을 또 누르면 수주).</summary>
    public sealed class CounterRowPress : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        internal System.Action Run;
        internal Image Shine;
        private Color rest;

        private void Start() => rest = Shine.color;

        public void OnPointerEnter(PointerEventData eventData) => Shine.color = Color.Lerp(rest, Color.white, 0.45f);

        public void OnPointerExit(PointerEventData eventData) => Shine.color = rest;

        public void OnPointerClick(PointerEventData eventData) => Run?.Invoke();
    }
}
