using System;
using System.Collections;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using ChainKnights.Core.Town;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 접수대 (메인 메뉴) 리링크풍. Docs/UI_목업_리링크.html ①을 1.2배로 옮겼다.
    /// 왼쪽 메뉴 띠, 가운데 마르그리트, 오른쪽 위 재화 띠, 오른쪽 의뢰 일지(받은 의뢰만)와 파티 네 사람, 아래 장 표시와 키 안내.
    /// 메뉴 띠 옆 꼬리표는 덱에 빈 칸이 있을 때만 (보이는 것을 다시 적지 않는다).
    /// </summary>
    public static class DeskScreen
    {
        public sealed class Actions
        {
            public Action Solo;
            public Action Party;
            public Action Deck;
            public Action Supply;
            public Action Archive;
            public Action Settings;
            public Action Back;
            /// <summary>참이면 메뉴가 키를 받지 않는다 (설정 창이 떠 있을 때).</summary>
            public Func<bool> Blocked;
        }

        public static void Build(Transform layer, PlayerProfile profile, MonoBehaviour host, Actions actions)
        {
            // 배경 위 어둠: 왼쪽(메뉴)과 오른쪽(파티)만 어둡고 가운데(접수원)는 맑게
            var shade = Kit.Fade(layer, "Shade", Kit.Night, (0, 0.82f), (0.36f, 0.35f), (0.55f, 0.05f), (0.75f, 0.45f), (1, 0.8f));
            shade.rectTransform.Fill();

            Clerk(layer, host);
            Kit.TitleBlock(layer, L.T("desk.title"), L.F("desk.sub", profile.Name, profile.AdventurerLevel, profile.Renown));
            Kit.Wallet(layer,
                (Kit.Coin.Material, profile.Materials.ToString("N0"), false),
                (Kit.Coin.Token, profile.Tokens.ToString("N0"), false),
                (Kit.Coin.Gold, profile.Gold.ToString("N0"), true));
            Menu(layer, profile, host, actions);
            Journal(layer, profile);
            Party(layer, profile, host);
            Chapter(layer, profile);

            Kit.Sparkle(layer, 624, 768, 1f, host);
            Kit.Sparkle(layer, 1416, 360, 0.6f, host);
            Kit.Sparkle(layer, 720, 288, 0.5f, host);
            Kit.KeyPrompts(layer, ("↑↓", L.T("desk.keySelect")), ("Enter", L.T("desk.keyGo")), ("Esc", L.T("desk.keyBack")));
        }

        /// <summary>가운데 접수원 전신 (목업 left 540 · top 70 · 높이 1000). 숨 쉬듯 천천히 위아래로.</summary>
        private static void Clerk(Transform layer, MonoBehaviour host)
        {
            var art = Art.Get("Characters/npc_clerk_full");
            if (art == null)
                return;
            var image = Ui.Rect(layer, "Clerk").gameObject.AddComponent<Image>();
            image.sprite = art;
            image.preserveAspect = true;
            image.raycastTarget = false;
            float h = 1200, w = h * art.rect.width / art.rect.height;
            image.rectTransform.TopLeft(648, 84, w, h);
            host.StartCoroutine(Breathe(image.rectTransform));
        }

        private static IEnumerator Breathe(RectTransform figure)
        {
            var home = figure.anchoredPosition;
            while (figure != null)
            {
                figure.anchoredPosition = home + new Vector2(0, 3 * Mathf.Sin(Time.time * 1.1f));
                yield return null;
            }
        }

        /// <summary>왼쪽 메뉴 띠 (목업 .menu: left 120 · top 150 · 간격 10, 마지막 "돌아가기"만 24 더 띄운다).</summary>
        private static void Menu(Transform layer, PlayerProfile profile, MonoBehaviour host, Actions actions)
        {
            var root = Ui.Rect(layer, "Menu");
            root.TopLeft(144, 180, KitBand.Width + 20, 900);
            var menu = root.gameObject.AddComponent<KitMenu>();
            menu.Blocked = actions.Blocked;
            menu.Back = actions.Back;

            string deckProblem = DeckRules.ValidateAll(profile);
            var entries = new (string icon, string title, string note, Color? tint, Action onClick)[]
            {
                ("solo", L.T("home.solo"), null, null, actions.Solo),
                ("party", L.T("home.plaza"), null, null, actions.Party),
                ("deck", L.T("home.deck"), deckProblem != null ? L.T("desk.deckProblem") : null, deckProblem != null ? Kit.Wax : (Color?)null, actions.Deck),
                ("supply", L.T("home.supply"), null, null, actions.Supply),
                ("archive", L.T("home.archive"), null, null, actions.Archive),
                ("settings", L.T("home.settings"), null, null, actions.Settings),
                ("back", L.T("desk.back2"), null, null, actions.Back),
            };
            float y = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                var (icon, title, note, tint, onClick) = entries[i];
                if (i == entries.Length - 1)
                    y += 29;
                var band = KitBand.Create(root, icon, title, note, tint, onClick);
                var rect = (RectTransform)band.transform;
                rect.TopLeft(0, y, KitBand.Width, KitBand.Height);
                menu.Add(band);
                host.StartCoroutine(SlideIn(rect, 0.04f * i, -36));
                y += KitBand.Height + 12;
            }
        }

        /// <summary>
        /// 오른쪽 위 의뢰 일지 (세계 지도의 것과 같은 줄): 보고할 것 → 진행 중 → 받을 수 있는 것, 최대 세 줄.
        /// 받은 의뢰가 하나도 없으면 아무것도 그리지 않는다. 「다음 의뢰」 같은 안내 줄은 두지 않는다.
        /// </summary>
        private static void Journal(Transform layer, PlayerProfile profile)
        {
            var rows = new System.Collections.Generic.List<(TownQuest q, string status, Color color)>();
            foreach (var q in TownData.Quests)
                if (TownProgress.Accepted(profile, q) && !TownProgress.Reported(profile, q) && TownProgress.Cleared(profile, q))
                    rows.Add((q, L.T("lobby.map.log.report"), Kit.Gold));
            foreach (var q in TownData.Quests)
                if (TownProgress.Accepted(profile, q) && !TownProgress.Reported(profile, q) && !TownProgress.Cleared(profile, q))
                    rows.Add((q, L.T("lobby.map.log.going"), Kit.Cyan));
            foreach (var npc in TownData.Npcs)
            {
                var q = TownProgress.CurrentQuest(profile, npc.Key);
                if (q != null && !TownProgress.Accepted(profile, q) && !rows.Exists(r => r.q == q))
                    rows.Add((q, L.T("lobby.map.log.offer"), Kit.Dim));
            }
            if (rows.Count == 0)
                return;

            const float right = 72, width = 600;
            var head = Kit.Label(layer, L.T("lobby.map.log"), 22, Kit.Gold, TextAlignmentOptions.MidlineRight, Kit.Face.Bold);
            head.rectTransform.TopRight(right, 150, width, 30);
            var rule = Kit.Fade(layer, "JournalRule", Color.white, (0, 0), (1, 0.6f));
            rule.rectTransform.TopRight(right, 184, width, 1);
            float y = 194;
            foreach (var (q, status, color) in rows.GetRange(0, Math.Min(3, rows.Count)))
            {
                var npc = TownData.Npc(q.Npc);
                string who = (npc != null ? L.T(npc.NameKey) : q.Npc) + " · " + ShortName(QuestCatalog.Get(q.QuestId));
                string where = npc != null ? L.T(TownData.Map(npc.Map)?.NameKey ?? "") : "";
                var line = Kit.Label(layer, $"{who}  <size=16><color=#B8C0CD>{where}</color></size>", 22, Kit.Text, TextAlignmentOptions.MidlineRight);
                line.rectTransform.TopRight(right + 78, y, width - 78, 32);
                var chip = Ui.Box(layer, "JournalChip", color.WithAlpha(0.18f), 4);
                chip.rectTransform.TopRight(right, y + 5, 64, 22);
                chip.raycastTarget = false;
                var chipText = Kit.Label(chip.transform, status, 13, color, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain);
                chipText.rectTransform.Fill();
                chipText.raycastTarget = false;
                y += 40;
            }
        }

        /// <summary>의뢰 이름에서 앞의 "지역 · "을 뗀다. 던전·레이드 이름은 그대로.</summary>
        private static string ShortName(QuestDef quest)
        {
            if (quest == null)
                return "";
            string prefix = (QuestCatalog.RegionOf(quest)?.Name ?? "") + " · ";
            return prefix.Length > 3 && quest.Name.StartsWith(prefix) ? quest.Name.Substring(prefix.Length) : quest.Name;
        }

        /// <summary>
        /// 오른쪽 파티 네 사람 (목업 .team: right 46 · top 300 · 폭 500, 한 사람 높이 112).
        /// 마름모 반신, 이름 · 직업, 실선, HP(초록)와 방어(주황), 아래 Lv(하늘색), 왼쪽 위 속성.
        /// </summary>
        private static void Party(Transform layer, PlayerProfile profile, MonoBehaviour host)
        {
            var team = Ui.Rect(layer, "Party");
            team.TopRight(55, 360, 600, 600);

            var head = Kit.Label(team, "PARTY", 24, Ui.Hex("#DFE8F5"), face: Kit.Face.Title, spacing: 20);
            head.rectTransform.TopLeft(0, 0, 130, 30);
            float headWidth = Kit.Width(head);
            var tagText = Kit.Label(team, profile.Name, 16, Kit.Ink, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain, spacing: 6);
            float tagWidth = Kit.Width(tagText) + 40;
            var tag = Ui.Rect(team, "Tag").gameObject.AddComponent<Image>();
            tag.sprite = KitArt.Chevron((int)tagWidth, 22, 9, (0, 1), (1, 1));
            tag.color = Ui.Hex("#E9C47A");
            tag.raycastTarget = false;
            tag.rectTransform.TopLeft(headWidth + 14, 4, tagWidth, 22);
            tag.transform.SetSiblingIndex(tagText.transform.GetSiblingIndex());
            tagText.rectTransform.TopLeft(headWidth + 14, 4, tagWidth, 22);

            var jobs = PlayerProfile.Jobs;
            for (int i = 0; i < jobs.Length; i++)
            {
                var job = jobs[i];
                var row = Ui.Rect(team, "Member:" + job);
                row.TopLeft(0, 40 + i * 134, 600, 134);
                Member(row, profile, job, job == profile.MainJob);
                host.StartCoroutine(SlideIn(row, 0.12f + 0.05f * i, 36));
            }
        }

        private static void Member(RectTransform row, PlayerProfile profile, Job job, bool me)
        {
            var deck = profile.BattleDeck(job);
            int hp = ArthurStats.MaxHp(job, deck);
            int defense = ArthurStats.Defense(job, deck);
            int level = deck.Count > 0 ? Mathf.RoundToInt((float)deck.Average(c => c.Level)) : 1;

            var portrait = Kit.DiamondPortrait(row, Art.Get($"Characters/arthur_bust_{Ui.JobKey(job)}"), 101, me);
            portrait.TopLeft(17, 17, 101, 101);

            // 속성: 덱에서 가장 많은 속성 (목업 .el, 왼쪽 위)
            var element = deck.Count > 0
                ? deck.GroupBy(c => CardCatalog.Get(c.CardId).Element).OrderByDescending(g => g.Count()).First().Key
                : Element.Fire;
            var mark = Ui.Icon(row, $"Icons/icon_element_{Ui.ElementKey(element)}", 36);
            if (mark != null)
                mark.rectTransform.TopLeft(0, 7, 36, 36);

            var lv = Kit.Label(row, L.F("desk.lv", level), 24, Kit.Cyan, TextAlignmentOptions.Center, Kit.Face.Title);
            lv.rectTransform.TopLeft(17, 109, 101, 30);

            string name = $"{L.T("hero." + Ui.JobKey(job))} · {CardText.JobName(job)}";
            Kit.Label(row, name, 29, Kit.Text).rectTransform.TopLeft(163, 8, 437, 40);
            Kit.Hairline(row, 163, 50, 437, 0.55f);
            string stats = $"<color=#9BE38F>{hp:N0}<size=22><color=#C9EEC2> / {hp:N0}</color></size></color>"
                + $"     <size=18><color=#B8C0CD>{L.T("desk.def")}</color></size> <color=#F5B863>{defense:N0}</color>";
            Kit.Label(row, stats, 31, Kit.Text).rectTransform.TopLeft(163, 58, 437, 44);
        }

        /// <summary>왼쪽 아래 장 표시 (목업 .chapter): "제1장 · 시작의 대지" + QUEST 알약 + 아래 사라지는 실선.</summary>
        private static void Chapter(Transform layer, PlayerProfile profile)
        {
            var next = QuestCatalog.NextNormal(profile.ClearedQuests);
            var regions = QuestCatalog.Regions;
            var region = next != null ? QuestCatalog.RegionOf(next) : regions[regions.Count - 1];
            int number = Math.Max(1, regions.ToList().IndexOf(region) + 1);
            var label = Kit.Label(layer, L.F("desk.chapter", number, region?.Name ?? ""), 26, Kit.Text);
            label.rectTransform.BottomLeft(132, 128, 600, 36);
            float width = Kit.Width(label);

            var pillText = Kit.Label(layer, L.F("desk.quests", profile.ClearedQuests.Count, QuestCatalog.All.Count), 16, Kit.Text, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain, spacing: 10);
            float pillWidth = Kit.Width(pillText) + 38;
            var pill = Ui.Frame(layer, "QuestPill", Kit.Navy.WithAlpha(0.85f), Kit.Edge.WithAlpha(0.22f), 12, 1);
            var pillRect = (RectTransform)pill.transform.parent;
            pillRect.BottomLeft(132 + width + 12, 135, pillWidth, 24);
            pillText.transform.SetParent(pillRect, false);
            pillText.rectTransform.Fill();

            Kit.Hairline(layer, 132, 1080 - 118, 624, 0.6f);
        }

        /// <summary>들어올 때 옆에서 미끄러지며 나타난다.</summary>
        private static IEnumerator SlideIn(RectTransform rect, float delay, float from)
        {
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            var end = rect.anchoredPosition;
            rect.anchoredPosition = end + new Vector2(from, 0);
            yield return new WaitForSecondsRealtime(delay);
            yield return Anim.Tween(0.28f, t =>
            {
                if (rect == null)
                    return;
                float k = Anim.Ease(t);
                group.alpha = k;
                rect.anchoredPosition = end + new Vector2(from * (1 - k), 0);
            });
        }
    }
}
