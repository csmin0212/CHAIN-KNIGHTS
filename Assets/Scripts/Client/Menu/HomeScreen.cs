using System;
using System.Collections;
using ChainKnights.Client.UI;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 메인 메뉴: 길드 접수대. 왼쪽에 압정으로 꽂힌 의뢰서 메뉴, 오른쪽 아래에 내 등록증.
    /// 화면 설계는 아트 컨셉 캔버스의 "S1 메인 메뉴".
    /// </summary>
    public static class HomeScreen
    {
        public sealed class Actions
        {
            public Action Solo;
            public Action Deck;
            public Action<string> Toast;
        }

        private sealed class Entry
        {
            public string Title, Sub, Icon;
            public bool Recommended;
            public Action OnClick;
        }

        public static void Build(Transform layer, PlayerProfile profile, MonoBehaviour host, Actions actions)
        {
            // 왼쪽 접수대 기둥
            var column = Ui.Box(layer, "Desk", Ui.Ink.WithAlpha(0.74f), 1);
            column.rectTransform.Fill(0, 0, 0, 1);
            column.rectTransform.offsetMax = new Vector2(720, 0);
            column.raycastTarget = false;
            var rule = Ui.Box(layer, "DeskEdge", Ui.GoldDark, 1);
            rule.rectTransform.Fill(0, 0, 0, 1);
            rule.rectTransform.offsetMin = new Vector2(720, 0);
            rule.rectTransform.offsetMax = new Vector2(723, 0);
            rule.raycastTarget = false;

            var logo = Ui.Icon(layer, "UI/logo_chain_knights", 540);
            if (logo != null)
                logo.rectTransform.At(0, 1, 360, -118, 540, 169);
            else
                Ui.Label(layer, "CHAIN KNIGHTS", 54, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true, serifFont: true).rectTransform.At(0, 1, 360, -118, 600, 80);
            var subtitle = Ui.Label(layer, "모험가 길드 접수대", 21, Ui.Gold, TextAnchor.MiddleCenter, serifFont: true);
            subtitle.rectTransform.At(0, 1, 360, -222, 520, 30);
            subtitle.AddOutline(0.9f, 1.5f);

            string lobbyHint = "준비 중 · 다른 모험가와 파티 모집";
            var entries = new[]
            {
                new Entry { Title = "광장으로", Sub = lobbyHint, Icon = "Lobby/lobby_quest_board", OnClick = () => actions.Toast("광장(멀티플레이)은 준비 중입니다") },
                new Entry { Title = "혼자 출격", Sub = "AI 동료 셋과 의뢰 수행", Icon = $"Icons/icon_job_{Ui.JobKey(profile.MainJob)}", Recommended = true, OnClick = actions.Solo },
                new Entry { Title = "덱 편성", Sub = "직업마다 덱 10장", Icon = "Cards/card_back", OnClick = actions.Deck },
                new Entry { Title = "길드 보급", Sub = "카드 뽑기 · 준비 중", Icon = "Gacha/gacha_chest", OnClick = () => actions.Toast("카드 뽑기는 준비 중입니다") },
                new Entry { Title = "카드 도감", Sub = $"수집 {profile.Cards.Count} / {CardCatalog.All.Count} · 강화", Icon = "Icons/icon_signal_chain", OnClick = () => actions.Toast("카드 도감은 준비 중입니다") },
                new Entry { Title = "설정", Sub = "소리 · 화면 · 준비 중", Icon = "UI/ui_cost_coin", OnClick = () => actions.Toast("설정은 준비 중입니다") },
            };
            for (int i = 0; i < entries.Length; i++)
            {
                var slip = MenuSlip(layer, entries[i], i);
                host.StartCoroutine(SlideIn(slip, 0.08f * i));
            }

            Wallet(layer, profile);
            Registration(layer, profile);
            Memo(layer, profile);
        }

        /// <summary>메뉴 한 줄: 압정에 꽂힌 의뢰서. 추천 메뉴는 황동 테두리와 "추천" 도장.</summary>
        private static RectTransform MenuSlip(Transform layer, Entry entry, int index)
        {
            var slip = Ui.Rect(layer, entry.Title);
            slip.At(0, 1, 360, -300 - index * 112, 540, 90).Rotate(index % 2 == 0 ? -0.8f : 0.8f);
            if (entry.Recommended)
            {
                var glow = Ui.Box(slip, "Glow", Ui.GoldHi, 8);
                glow.rectTransform.Fill(inset: -4);
                glow.raycastTarget = false;
            }
            var paper = Ui.GuildPaper(slip, "Paper", "ui_quest_paper", Ui.Paper);
            paper.rectTransform.Fill();
            if (!entry.Recommended)
                paper.color = new Color(0.9f, 0.88f, 0.84f);

            var icon = Ui.Icon(paper.transform, entry.Icon, 56);
            if (icon != null)
                icon.rectTransform.At(0, 0.5f, 52, 0, 56, 56);
            var title = Ui.Label(paper.transform, entry.Title, 28, Ui.PaperInk, TextAnchor.UpperLeft, bold: true, serifFont: true);
            title.rectTransform.offsetMin = new Vector2(98, 0);
            title.rectTransform.offsetMax = new Vector2(-100, -14);
            var sub = Ui.Label(paper.transform, entry.Sub, 16, Ui.PaperFaint, TextAnchor.LowerLeft);
            sub.rectTransform.offsetMin = new Vector2(100, 14);
            sub.rectTransform.offsetMax = new Vector2(-100, 0);
            if (entry.Recommended)
            {
                var stamp = Ui.Stamp(paper.transform, "추천", Ui.Wax, 66, 18);
                stamp.At(1, 0.5f, -52, 0, 66, 66).Rotate(12);
            }
            Ui.Pin(slip, 0, -2, 20);

            Ui.MakeButton(paper, entry.OnClick);
            var hover = paper.gameObject.AddComponent<HoverNotify>();
            hover.Target = slip;
            hover.Scale = 1.03f;
            return slip;
        }

        private static IEnumerator SlideIn(RectTransform slip, float delay)
        {
            var group = slip.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            var end = slip.anchoredPosition;
            yield return new WaitForSeconds(delay);
            for (float t = 0; t < 0.28f; t += Time.deltaTime)
            {
                float k = 1 - Mathf.Pow(1 - t / 0.28f, 3);
                group.alpha = k;
                slip.anchoredPosition = end + new Vector2(-80 * (1 - k), 0);
                yield return null;
            }
            group.alpha = 1;
            slip.anchoredPosition = end;
        }

        /// <summary>오른쪽 위 재화: 골드, 길드 증표, 강화 재료.</summary>
        private static void Wallet(Transform layer, PlayerProfile profile)
        {
            var items = new[]
            {
                ("골드", profile.Gold.ToString("N0"), "UI/ui_cost_coin", Ui.Gold),
                ("길드 증표", profile.Tokens.ToString("N0"), "UI/ui_wax_seal", Ui.Wax),
                ("강화 재료", profile.Materials.ToString("N0"), "Icons/icon_skill_support", Ui.ElementColor(Element.Ice)),
            };
            for (int i = 0; i < items.Length; i++)
            {
                var (name, value, icon, color) = items[i];
                var chip = Ui.Box(layer, name, Ui.GoldDark, 24);
                chip.rectTransform.At(1, 1, -140 - (items.Length - 1 - i) * 236, -44, 220, 50);
                chip.raycastTarget = false;
                var inner = Ui.Box(chip.transform, "Inner", Ui.Ink.WithAlpha(0.92f), 22);
                inner.rectTransform.Fill(inset: 1);
                inner.raycastTarget = false;
                var mark = Ui.Icon(inner.transform, icon, 34);
                if (mark == null)
                {
                    mark = Ui.Circle(inner.transform, "Mark", color);
                    mark.raycastTarget = false;
                }
                mark.rectTransform.At(0, 0.5f, 26, 0, 34, 34);
                var label = Ui.Label(inner.transform, name, 14, Ui.Dim, TextAnchor.MiddleLeft);
                label.rectTransform.offsetMin = new Vector2(52, 0);
                var amount = Ui.Label(inner.transform, value, 21, Ui.Paper, TextAnchor.MiddleRight, bold: true);
                amount.rectTransform.offsetMax = new Vector2(-18, 0);
            }
        }

        /// <summary>오른쪽 아래 내 등록증.</summary>
        private static void Registration(Transform layer, PlayerProfile profile)
        {
            var card = Ui.Frame(layer, "Registration");
            ((RectTransform)card.transform.parent).At(1, 0, -290, 110, 500, 160);

            var edge = Ui.Box(card.transform, "PortraitEdge", Ui.GoldDark, 8);
            edge.rectTransform.At(0, 0.5f, 66, 0, 112, 112);
            edge.raycastTarget = false;
            var portrait = Ui.Box(edge.transform, "Portrait", Ui.JobColor(profile.MainJob), 6);
            portrait.rectTransform.Fill(inset: 2);
            portrait.raycastTarget = false;
            if (Art.TryApply(portrait, $"Arthurs/arthur_portrait_{Ui.JobKey(profile.MainJob)}", Color.white))
                portrait.preserveAspect = false;

            var kind = Ui.Label(card.transform, "모험가 등록증", 15, Ui.Gold, TextAnchor.UpperLeft, bold: true);
            kind.rectTransform.offsetMin = new Vector2(138, 0);
            kind.rectTransform.offsetMax = new Vector2(-90, -14);
            var name = Ui.Label(card.transform, $"{profile.Name} · {CardText.JobName(profile.MainJob)}", 26, Ui.Paper, TextAnchor.UpperLeft, bold: true, serifFont: true);
            name.rectTransform.offsetMin = new Vector2(138, 0);
            name.rectTransform.offsetMax = new Vector2(-90, -38);
            var info = Ui.Label(card.transform, $"모험가 Lv {profile.AdventurerLevel} · 명성 {profile.Renown:N0}", 16, Ui.Text, TextAnchor.LowerLeft);
            info.rectTransform.offsetMin = new Vector2(138, 38);

            var barRect = Ui.Rect(card.transform, "Progress");
            barRect.Fill(0, 0, 1, 0);
            barRect.offsetMin = new Vector2(138, 18);
            barRect.offsetMax = new Vector2(-24, 28);
            var fill = Ui.Bar(barRect, Ui.Gold);
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((profile.Renown % 1000) / 1000f), 1);

            var stamp = Ui.Stamp(card.transform, "동", Ui.Hex("#8A5A1A"), 62, 24);
            stamp.At(1, 1, -46, -42, 62, 62).Rotate(10);
        }

        /// <summary>가운데 아래 접수원의 메모: 지금 해야 할 일을 한두 줄로.</summary>
        private static void Memo(Transform layer, PlayerProfile profile)
        {
            string problem = DeckRules.ValidateAll(profile);
            string text = problem != null
                ? $"{problem}.\n덱 편성에서 채워 주세요."
                : "빙결룡 글라키에스 토벌 의뢰가 게시판에 붙었어요.\n혼자 출격으로 실력을 확인해 보세요.";
            var memo = Ui.Rect(layer, "Memo");
            memo.At(0, 0, 1050, 116, 560, 132).Rotate(-1f);
            var paper = Ui.GuildPaper(memo, "Paper", "ui_quest_paper", Ui.Paper);
            paper.rectTransform.Fill();
            paper.raycastTarget = false;
            var title = Ui.Label(paper.transform, "접수원의 메모", 19, Ui.PaperInk, TextAnchor.UpperLeft, bold: true, serifFont: true);
            title.rectTransform.offsetMin = new Vector2(26, 0);
            title.rectTransform.offsetMax = new Vector2(-20, -16);
            var body = Ui.Label(paper.transform, text, 16, problem != null ? Ui.Wax : Ui.PaperInk, TextAnchor.UpperLeft, serifFont: true);
            body.rectTransform.offsetMin = new Vector2(26, 14);
            body.rectTransform.offsetMax = new Vector2(-20, -48);
            body.lineSpacing = 1.2f;
            Ui.Pin(memo, 0, -2, 18);
        }
    }
}
