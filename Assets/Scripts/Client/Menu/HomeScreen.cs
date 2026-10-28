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
    /// 메인 메뉴 v2: 길드 접수대. 왼쪽에 캐릭터(지금은 주 직업의 카드 그림, 전신 그림이 오면 교체)와 말풍선,
    /// 오른쪽에 큰 타일 메뉴 (영문 소제목 + 큰 한글 제목 + 상태 한 줄). 구도는 Docs/아트_컨셉.md v2 "메인".
    /// </summary>
    public static class HomeScreen
    {
        public sealed class Actions
        {
            public Action Solo;
            public Action Deck;
            public Action Gacha;
            public Action Collection;
            public Action Settings;
            public Action<string> Toast;
        }

        private sealed class Tile
        {
            public string Eyebrow, Title, Status, Icon;
            public bool Primary;
            public Action OnClick;
        }

        private const float ColumnX = 880, ColumnWidth = 1016, TileGap = 12;

        public static void Build(Transform layer, PlayerProfile profile, MonoBehaviour host, Actions actions)
        {
            // 바닥과 오른쪽을 어둡게: 타일 글씨가 그림 위에서 읽히게
            var floor = Ui.Scrim(layer, "Floor", Ui.Ink.WithAlpha(0.85f), Ui.Side.Bottom);
            floor.rectTransform.Fill(0, 0, 1, 0);
            floor.rectTransform.offsetMax = new Vector2(0, 420);
            var right = Ui.Scrim(layer, "Right", Ui.Ink.WithAlpha(0.7f), Ui.Side.Right);
            right.rectTransform.Fill(1, 0, 1, 1);
            right.rectTransform.offsetMin = new Vector2(-1200, 0);

            Character(layer, profile, host);
            Wallet(layer, profile);

            // 로고: 오른쪽 열 위
            var logo = Ui.Icon(layer, "UI/logo_chain_knights", 360);
            if (logo != null)
            {
                logo.rectTransform.TopLeft(ColumnX - 4, 86, 360, 113);
                logo.AddShadow(0.7f, 3);
            }
            else
            {
                Ui.Heading(layer, "CHAIN KNIGHTS", Ui.H1, Ui.GoldHi).rectTransform.TopLeft(ColumnX, 100, 600, 60);
            }
            var tagline = Ui.Label(layer, "모험가 길드 접수대", Ui.Small, Ui.Dim, TextAnchor.MiddleLeft);
            tagline.rectTransform.TopLeft(ColumnX + 380, 150, 400, 24);

            string deckProblem = DeckRules.ValidateAll(profile);
            var tiles = new[]
            {
                new Tile { Eyebrow = "QUEST", Title = "혼자 출격", Status = deckProblem != null ? $"{deckProblem} · 덱 편성에서 채우기" : NextQuestStatus(profile), Icon = "Icons/icon_signal_attack", Primary = true, OnClick = actions.Solo },
                new Tile { Eyebrow = "PLAZA", Title = "광장", Status = "준비 중 · 다른 모험가와 파티 모집", Icon = "Lobby/lobby_quest_board", OnClick = () => actions.Toast("광장(멀티플레이)은 준비 중입니다") },
                new Tile { Eyebrow = "DECK", Title = "덱 편성", Status = $"직업마다 10장 · {CardText.JobName(profile.MainJob)} 조작", Icon = "Cards/card_back", OnClick = actions.Deck },
                new Tile { Eyebrow = "SUPPLY", Title = "길드 보급", Status = $"카드 뽑기 · 길드 증표 {profile.Tokens}", Icon = "Gacha/gacha_chest", OnClick = actions.Gacha },
                new Tile { Eyebrow = "ARCHIVE", Title = "카드 도감", Status = $"수집 {profile.Cards.Count} / {CardCatalog.All.Count} · 강화", Icon = "Icons/icon_signal_chain", OnClick = actions.Collection },
                new Tile { Eyebrow = "OPTIONS", Title = "설정", Status = "소리 · 화면 · 전투 · 저장", Icon = "UI/ui_cost_coin", OnClick = actions.Settings },
            };

            // 배치: 출격 타일은 가로 전체·높이 150, 나머지는 2열 그리드 높이 118
            float y = 200;
            float halfWidth = (ColumnWidth - TileGap) / 2;
            var primary = MenuTile(layer, tiles[0], ColumnX, y, ColumnWidth, 150);
            host.StartCoroutine(SlideIn(primary, 0f));
            y += 150 + TileGap;
            for (int i = 1; i < tiles.Length; i++)
            {
                int col = (i - 1) % 2, row = (i - 1) / 2;
                var tile = MenuTile(layer, tiles[i], ColumnX + col * (halfWidth + TileGap), y + row * (118 + TileGap), halfWidth, 118);
                host.StartCoroutine(SlideIn(tile, 0.05f * i));
            }

            Registration(layer, profile);

            var version = Ui.Label(layer, "CHAIN KNIGHTS · 기획 단계 빌드", Ui.Caption, Ui.Dim.WithAlpha(0.6f), TextAnchor.MiddleRight);
            version.rectTransform.BottomRight(Ui.Margin, 10, 400, 18);
        }

        private static string NextQuestStatus(PlayerProfile profile)
        {
            var next = ChainKnights.Core.Battle.QuestCatalog.NextNormal(profile.ClearedQuests);
            int total = ChainKnights.Core.Battle.QuestCatalog.All.Count;
            return next != null ? $"다음 의뢰 · {next.Name}  ·  깬 의뢰 {profile.ClearedQuests.Count} / {total}" : $"모든 지역 완료 · 레이드와 재료 던전  ·  깬 의뢰 {profile.ClearedQuests.Count} / {total}";
        }

        /// <summary>
        /// 왼쪽 캐릭터와 말풍선. 전신 그림(Characters/arthur_full_{job})이 있으면 그것을, 없으면 카드 공용 그림을 크게 세운다.
        /// 말풍선은 "접수원의 메모": 지금 할 일을 한두 줄로.
        /// </summary>
        private static void Character(Transform layer, PlayerProfile profile, MonoBehaviour host)
        {
            var window = Ui.Figure(layer, profile.MainJob, 700, 820, out var figure, clerk: true);
            window.BottomLeft(60, 0, 700, 820);
            host.StartCoroutine(Breathe(figure.rectTransform));

            // 말풍선 (접수원의 메모)
            string problem = DeckRules.ValidateAll(profile);
            string text = problem != null
                ? $"{problem}. 덱 편성에서 채워 주세요."
                : NextMemo(profile);
            var bubble = Ui.Bubble(layer, "Speech");
            bubble.rectTransform.TopLeft(470, 150, 380, 128);
            bubble.AddShadow(0.5f, 4);
            var who = Ui.Label(bubble.transform, "마르그리트 · 길드 접수원", Ui.Caption, Ui.PaperInk, TextAnchor.UpperLeft, bold: true);
            who.rectTransform.TopLeft(22, 14, 300, 16);
            var body = Ui.Label(bubble.transform, text, Ui.Small, problem != null ? Ui.Wax : Ui.Hex("#2B2A30"), TextAnchor.UpperLeft);
            body.rectTransform.Inset(22, 24, 18, 34);
            body.lineSpacing = 1.3f;
        }

        private static string NextMemo(PlayerProfile profile)
        {
            var next = ChainKnights.Core.Battle.QuestCatalog.NextNormal(profile.ClearedQuests);
            if (next == null)
                return "지역 의뢰를 모두 끝냈어요. 레이드와 재료 던전이 기다리고 있어요.";
            if (profile.ClearedQuests.Count == 0)
                return $"어서 오세요. 첫 의뢰 「{next.Name}」가 게시판에 붙어 있어요. 혼자 출격으로 시작해 보세요.";
            return next.IsBoss ? $"「{next.Name}」 의뢰예요. 기사를 처음 쓰러뜨리면 전리품 카드를 받아요." : $"다음 의뢰는 「{next.Name}」예요. 보수로 강화 재료를 받아요.";
        }

        /// <summary>천천히 숨 쉬듯 위아래로 2px.</summary>
        private static IEnumerator Breathe(RectTransform figure)
        {
            var home = figure.anchoredPosition;
            while (figure != null)
            {
                figure.anchoredPosition = home + new Vector2(0, 3 * Mathf.Sin(Time.time * 1.1f));
                yield return null;
            }
        }

        /// <summary>메뉴 타일: 왼쪽 위 영문 소제목, 큰 한글 제목, 아래 상태 한 줄, 오른쪽 둥근 메달 아이콘. 호버하면 테두리가 금빛.</summary>
        private static RectTransform MenuTile(Transform layer, Tile tile, float x, float y, float w, float h)
        {
            var slot = Ui.Rect(layer, tile.Title);
            slot.TopLeft(x, y, w, h);
            var plate = Ui.Plate(slot, "Plate", 0.96f, 12, Ui.PanelColor, tile.Primary ? Ui.Gold : (Color?)null);
            plate.rectTransform.Fill();
            var glow = Ui.Box(plate.transform, "Glow", Ui.GoldHi, 8);
            glow.rectTransform.Fill();
            glow.raycastTarget = false;
            glow.color = Ui.GoldHi.WithAlpha(0);
            glow.transform.SetSiblingIndex(0);

            var eyebrow = Ui.Banner(plate.transform, tile.Eyebrow, Ui.Caption, Ui.Gold, TextAnchor.UpperLeft);
            eyebrow.rectTransform.TopLeft(22, 14, 300, 16);
            var title = Ui.Heading(plate.transform, tile.Title, tile.Primary ? Ui.H1 : Ui.H2, tile.Primary ? Ui.GoldHi : Ui.Text, TextAnchor.UpperLeft);
            title.rectTransform.TopLeft(22, tile.Primary ? 34 : 30, w - 120, tile.Primary ? 56 : 40);
            var status = Ui.Label(plate.transform, tile.Status, Ui.Small, Ui.Dim, TextAnchor.LowerLeft);
            status.rectTransform.Inset(24, 14, 110, 0);
            status.rectTransform.anchorMax = new Vector2(1, 0);
            status.rectTransform.offsetMax = new Vector2(-110, 36);

            float medal = tile.Primary ? 84 : 60;
            var ring = Ui.Circle(plate.transform, "Medal", Ui.Hex("#15161B"));
            ring.rectTransform.At(1, 0.5f, -(24 + medal / 2), 0, medal, medal);
            ring.raycastTarget = false;
            var rim = Ui.Rect(ring.transform, "Rim").gameObject.AddComponent<Image>();
            rim.sprite = UiSprites.Ring(7);
            rim.color = tile.Primary ? Ui.GoldHi : Ui.Gold.WithAlpha(0.8f);
            Art.TryApply(rim, "UI/ui_medal", Color.white);
            rim.rectTransform.Fill();
            rim.raycastTarget = false;
            var icon = Ui.Icon(ring.transform, tile.Icon, medal * 0.6f);
            if (icon != null)
                icon.rectTransform.At(0.5f, 0.5f, 0, 0, medal * 0.6f, medal * 0.6f);

            Ui.MakeButton(plate, tile.OnClick, glow, 1.015f);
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
                slot.anchoredPosition = end + new Vector2(30 * (1 - k), 0);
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

        /// <summary>왼쪽 위 내 등록증 (작게): 이름 · 직업 · 레벨 · 명성.</summary>
        private static void Registration(Transform layer, PlayerProfile profile)
        {
            var card = Ui.Plate(layer, "Registration", 0.9f, 6, null, Ui.Gold);
            card.rectTransform.TopLeft(Ui.Margin, Ui.Margin, 380, 92);
            card.raycastTarget = false;
            var band = Ui.Box(card.transform, "Band", Ui.Gold, 1);
            band.rectTransform.Fill(0, 0, 0, 1, 1);
            band.rectTransform.offsetMax = new Vector2(4, -1);
            band.raycastTarget = false;

            var portrait = Ui.Portrait(card.transform, profile.MainJob, 66, 4);
            portrait.rectTransform.At(0, 0.5f, 48, 0, 66, 66);

            var kind = Ui.Label(card.transform, "모험가 등록증", Ui.Caption, Ui.Gold, TextAnchor.UpperLeft, bold: true);
            kind.rectTransform.TopLeft(96, 12, 280, 16);
            var name = Ui.Label(card.transform, $"{profile.Name} · {CardText.JobName(profile.MainJob)}", Ui.Body, Ui.GoldHi, TextAnchor.UpperLeft, bold: true);
            name.rectTransform.TopLeft(96, 30, 280, 24);
            string record = profile.BattlesWon + profile.BattlesLost > 0 ? $" · 토벌 {profile.BattlesWon}승 {profile.BattlesLost}패" + (profile.BestChain >= 2 ? $" · 최대 {profile.BestChain}체인" : "") : "";
            var info = Ui.Label(card.transform, $"Lv {profile.AdventurerLevel} · 명성 {profile.Renown:N0}{record}", Ui.Caption, Ui.Text, TextAnchor.UpperLeft);
            info.rectTransform.TopLeft(96, 56, 280, 16);
            var barRect = Ui.Rect(card.transform, "Progress");
            barRect.TopLeft(96, 76, 260, 6);
            var fill = Ui.Bar(barRect, Ui.Gold);
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((profile.Renown % 1000) / 1000f), 1);
        }
    }
}
