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
    /// 메인 메뉴: 길드 접수대. 왼쪽 스크림 위에 로고와 메뉴 목록, 오른쪽 위 재화, 왼쪽 아래 내 등록증, 오른쪽 아래 접수원 메모.
    /// PC 게임 타이틀 메뉴 문법 (글자 메뉴 + 호버 반응). 규칙은 Docs/UI_스타일.md.
    /// </summary>
    public static class HomeScreen
    {
        public sealed class Actions
        {
            public Action Solo;
            public Action Deck;
            public Action Gacha;
            public Action Collection;
            public Action<string> Toast;
        }

        private sealed class Entry
        {
            public string Title, Sub;
            public bool Recommended;
            public Action OnClick;
        }

        private const float MenuX = Ui.Margin, MenuY = 280, MenuWidth = 520, MenuHeight = 72, MenuGap = Ui.Gap;

        public static void Build(Transform layer, PlayerProfile profile, MonoBehaviour host, Actions actions)
        {
            // 왼쪽 스크림: 그림 위에 글을 올리기 위한 어둠. 아래쪽도 살짝.
            var scrim = Ui.Scrim(layer, "Scrim", Ui.Ink.WithAlpha(0.96f), Ui.Side.Left);
            scrim.rectTransform.Fill(0, 0, 0, 1);
            scrim.rectTransform.offsetMax = new Vector2(640, 0);
            var floor = Ui.Scrim(layer, "Floor", Ui.Ink.WithAlpha(0.9f), Ui.Side.Bottom);
            floor.rectTransform.Fill(0, 0, 1, 0);
            floor.rectTransform.offsetMax = new Vector2(0, 300);

            var logo = Ui.Icon(layer, "UI/logo_chain_knights", 520);
            if (logo != null)
            {
                logo.rectTransform.TopLeft(MenuX, 48, 520, 163);
                logo.AddShadow(0.7f, 4);
            }
            else
            {
                Ui.Heading(layer, "CHAIN KNIGHTS", Ui.Display, Ui.GoldHi).rectTransform.TopLeft(MenuX, 80, 600, 70);
            }
            Ui.Section(layer, "모험가 길드 접수대", MenuX + 14, 236, MenuWidth - 14);

            string lobbyHint = "준비 중 · 다른 모험가와 파티 모집";
            var entries = new[]
            {
                new Entry { Title = "혼자 출격", Sub = "AI 동료 셋과 의뢰 수행", Recommended = true, OnClick = actions.Solo },
                new Entry { Title = "광장으로", Sub = lobbyHint, OnClick = () => actions.Toast("광장(멀티플레이)은 준비 중입니다") },
                new Entry { Title = "덱 편성", Sub = "직업마다 덱 10장", OnClick = actions.Deck },
                new Entry { Title = "길드 보급", Sub = $"카드 뽑기 · 증표 {profile.Tokens}", OnClick = actions.Gacha },
                new Entry { Title = "카드 도감", Sub = $"수집 {profile.Cards.Count} / {CardCatalog.All.Count} · 강화", OnClick = actions.Collection },
                new Entry { Title = "설정", Sub = "소리 · 화면 · 준비 중", OnClick = () => actions.Toast("설정은 준비 중입니다") },
            };
            for (int i = 0; i < entries.Length; i++)
            {
                var slot = MenuRow(layer, entries[i], i);
                host.StartCoroutine(SlideIn(slot, 0.05f * i));
            }

            Wallet(layer, profile);
            Registration(layer, profile);
            Memo(layer, profile);

            var version = Ui.Label(layer, "CHAIN KNIGHTS · 기획 단계 빌드", Ui.Caption, Ui.Dim.WithAlpha(0.6f), TextAnchor.MiddleCenter);
            version.rectTransform.BottomLeft(760, 14, 400, 18);
        }

        /// <summary>메뉴 한 줄. 추천 메뉴에는 봉랍색 "추천" 도장.</summary>
        private static RectTransform MenuRow(Transform layer, Entry entry, int index)
        {
            var slot = Ui.Rect(layer, "Slot");
            slot.TopLeft(MenuX, MenuY + index * (MenuHeight + MenuGap), MenuWidth, MenuHeight);
            var button = Ui.MenuButton(slot, entry.Title, entry.Sub, entry.OnClick, out var title);
            ((RectTransform)button.transform).Fill();
            if (entry.Recommended)
            {
                title.color = Ui.GoldHi;
                var stamp = Ui.Stamp(button.transform, "추천", Ui.Wax, 52, 15);
                stamp.At(0, 0.5f, 52 + entry.Title.Length * Ui.H2 + 44, 4, 52, 52).Rotate(12);
            }
            return slot;
        }

        private static IEnumerator SlideIn(RectTransform slot, float delay)
        {
            var group = slot.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            var end = slot.anchoredPosition;
            yield return new WaitForSeconds(delay);
            for (float t = 0; t < 0.26f; t += Time.deltaTime)
            {
                float k = 1 - Mathf.Pow(1 - t / 0.26f, 3);
                group.alpha = k;
                slot.anchoredPosition = end + new Vector2(-40 * (1 - k), 0);
                yield return null;
            }
            group.alpha = 1;
            slot.anchoredPosition = end;
        }

        /// <summary>오른쪽 위 재화 한 줄: 골드 · 길드 증표 · 강화 재료.</summary>
        private static void Wallet(Transform layer, PlayerProfile profile)
        {
            var items = new[]
            {
                ("골드", profile.Gold.ToString("N0"), "UI/ui_cost_coin", Ui.Gold),
                ("길드 증표", profile.Tokens.ToString("N0"), "UI/ui_wax_seal", Ui.Wax),
                ("강화 재료", profile.Materials.ToString("N0"), "Icons/icon_skill_support", Ui.ElementColor(Element.Ice)),
            };
            const float itemWidth = 200;
            var plate = Ui.Plate(layer, "Wallet", 0.88f, 5);
            plate.rectTransform.TopRight(24, 24, itemWidth * items.Length + 8, 46);
            plate.raycastTarget = false;
            for (int i = 0; i < items.Length; i++)
            {
                var (name, value, icon, color) = items[i];
                var cell = Ui.Rect(plate.transform, name);
                cell.TopLeft(4 + i * itemWidth, 0, itemWidth, 46);
                if (i > 0)
                {
                    var divider = Ui.Box(cell, "Divider", Ui.Line, 1);
                    divider.rectTransform.At(0, 0.5f, 0, 0, 1, 26);
                    divider.raycastTarget = false;
                }
                var mark = Ui.Icon(cell, icon, 26);
                if (mark == null)
                {
                    mark = Ui.Circle(cell, "Mark", color);
                    mark.raycastTarget = false;
                }
                mark.rectTransform.At(0, 0.5f, 26, 0, 26, 26);
                var label = Ui.Label(cell, name, Ui.Caption, Ui.Dim);
                label.rectTransform.Inset(46, 0, 0, 0);
                var amount = Ui.Number(cell, value, Ui.Body, Ui.Paper, TextAnchor.MiddleRight);
                amount.rectTransform.Inset(46, 0, 16, 0);
            }
        }

        /// <summary>왼쪽 아래 내 등록증.</summary>
        private static void Registration(Transform layer, PlayerProfile profile)
        {
            var card = Ui.Plate(layer, "Registration", 0.9f, 6, null, Ui.Gold);
            card.rectTransform.BottomLeft(Ui.Margin, Ui.Margin, 440, 118);
            card.raycastTarget = false;
            var band = Ui.Box(card.transform, "Band", Ui.Gold, 1);
            band.rectTransform.Fill(0, 0, 0, 1, 1);
            band.rectTransform.offsetMax = new Vector2(4, -1);
            band.raycastTarget = false;

            var portrait = Ui.Portrait(card.transform, profile.MainJob, 88, 4);
            portrait.rectTransform.At(0, 0.5f, 60, 0, 88, 88);

            var kind = Ui.Label(card.transform, "모험가 등록증", Ui.Caption, Ui.Gold, TextAnchor.UpperLeft, bold: true);
            kind.rectTransform.TopLeft(120, 14, 280, 16);
            var name = Ui.Heading(card.transform, $"{profile.Name} · {CardText.JobName(profile.MainJob)}", Ui.H3 + 1, Ui.GoldHi, TextAnchor.UpperLeft);
            name.rectTransform.TopLeft(120, 32, 280, 28);
            var info = Ui.Label(card.transform, $"모험가 Lv {profile.AdventurerLevel} · 명성 {profile.Renown:N0}", Ui.Small, Ui.Text, TextAnchor.UpperLeft);
            info.rectTransform.TopLeft(120, 64, 280, 18);

            var barRect = Ui.Rect(card.transform, "Progress");
            barRect.TopLeft(120, 92, 290, 8);
            var fill = Ui.Bar(barRect, Ui.Gold);
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((profile.Renown % 1000) / 1000f), 1);

            var stamp = Ui.Stamp(card.transform, "동", Ui.Hex("#8A5A1A"), 48, 18);
            stamp.At(1, 1, -34, -30, 48, 48).Rotate(10);
        }

        /// <summary>오른쪽 아래 접수원의 메모: 지금 해야 할 일을 한두 줄로.</summary>
        private static void Memo(Transform layer, PlayerProfile profile)
        {
            string problem = DeckRules.ValidateAll(profile);
            string text = problem != null
                ? $"{problem}.\n덱 편성에서 채워 주세요."
                : "빙결룡 글라키에스 토벌 의뢰가 게시판에 붙었어요.\n혼자 출격으로 실력을 확인해 보세요.";
            var memo = Ui.Rect(layer, "Memo");
            memo.BottomRight(Ui.Margin, Ui.Margin, 470, 118);
            memo.Rotate(-1f);
            var paper = Ui.GuildPaper(memo, "Paper", "ui_quest_paper", Ui.Paper);
            paper.rectTransform.Fill();
            paper.raycastTarget = false;
            paper.AddShadow(0.5f, 5);
            var title = Ui.Heading(paper.transform, "접수원의 메모", Ui.Body, Ui.PaperInk, TextAnchor.UpperLeft);
            title.rectTransform.TopLeft(26, 14, 400, 22);
            var body = Ui.Label(paper.transform, text, Ui.Small, problem != null ? Ui.Wax : Ui.PaperInk, TextAnchor.UpperLeft);
            body.rectTransform.TopLeft(26, 44, 420, 60);
            body.lineSpacing = 1.25f;
            Ui.Pin(memo, 0, -2, 18);
        }
    }
}
