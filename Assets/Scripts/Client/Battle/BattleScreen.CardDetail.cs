using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 전투 중 카드 상세 (리링크풍): 손패 카드를 오른쪽 버튼으로 누르면 유리 판 위에 큰 카드와 효과 전문이 뜬다.
    /// 왼쪽 큰 카드 · 오른쪽 이름(얇고 크게) · 별 · 직업 · 속성 · 분류 · 코스트 · 레벨 · 통상과 각성 두 갈래 · 지금 대상과의 상성 띠.
    /// 지금 나가는 쪽(내 직업이면 각성)이 밝고 앞에 마름모가 붙는다. 시간은 멈추지 않는다 (제한 시간 안에 판단하는 것도 게임).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private RectTransform cardDetail;

        private const float DetailW = 1180, DetailH = 580, DetailTextX = 452, DetailTextW = DetailW - DetailTextX - 52;

        private void ShowCardDetail(CardInstance card)
        {
            CloseCardDetail();
            var def = card.Card;
            var me = session.Arthurs[Me];
            cardDetail = Ui.Rect(overlayLayer, "CardDetail").Fill();
            var dim = Ui.Rect(cardDetail, "Dim").gameObject.AddComponent<Image>();
            dim.color = Kit.Night.WithAlpha(0.7f);
            dim.rectTransform.Fill();
            Ui.MakeButton(dim, CloseCardDetail, null, 1f, sound: false);

            var holder = Ui.Rect(cardDetail, "Holder");
            holder.At(0.5f, 0.5f, 0, 20, DetailW, DetailH);
            var panel = Kit.Glass(holder, "Panel", DetailW, DetailH);
            // 읽는 창이라 뒤 전투 글씨가 비치지 않게 불투명하게
            panel.color = Ui.Hex("#0C1424");
            panel.raycastTarget = true;
            panel.rectTransform.Fill();
            var t = panel.transform;

            // 왼쪽: 큰 카드 + 뒤 하늘빛
            var glow = Ui.Rect(t, "Glow").gameObject.AddComponent<Image>();
            glow.sprite = KitArt.Glow;
            glow.color = Kit.Sky.WithAlpha(0.28f);
            glow.raycastTarget = false;
            glow.rectTransform.TopLeft(-30, -10, 460, 600);
            var big = CardFace.Build(t, def, 360, 504, new CardFace.Options { Level = card.Level, ViewerJob = me.Job, ShowLevel = true });
            big.anchorMin = big.anchorMax = new Vector2(0, 0.5f);
            big.anchoredPosition = new Vector2(44 + 180, 0);
            foreach (var graphic in big.GetComponentsInChildren<Graphic>())
                graphic.raycastTarget = false;

            // 오른쪽 위: 이름 · 별 · 직업 · 속성 · 분류 | COST · Lv
            float x = DetailTextX, w = DetailTextW;
            Kit.Fit(Kit.Label(t, def.NameKo, 46, Kit.Text), 28).rectTransform.TopLeft(x, 30, w, 60);
            var meta = Kit.Label(t, $"<color=#E9C97F>{CardText.Stars(def.Rarity)}</color>    {L.F("detail.metaLine", CardText.JobName(def.Job), CardText.ElementName(def.Element), CardFace.CategoryName(def.Category))}",
                19, Kit.Dim, look: Kit.Look.Plain);
            meta.rectTransform.TopLeft(x + 2, 94, w, 30);
            var icon = Ui.Icon(t, $"Icons/icon_element_{Ui.ElementKey(def.Element)}", 30);
            if (icon != null)
                icon.rectTransform.TopRight(52, 34, 30, 30);
            Kit.Label(t, $"<size=70%><color=#B8C0CD>COST</color></size> {def.Cost}    <size=70%><color=#B8C0CD>Lv</color></size> {card.Level}<size=70%><color=#B8C0CD> / {def.MaxLevel}</color></size>",
                26, Kit.Gold, TextAlignmentOptions.MidlineRight, Kit.Face.Title, Kit.Look.Plain).rectTransform.TopRight(52, 88, 360, 40);
            Kit.Hairline(t, x, 140, w, 0.55f);

            // 통상 · 각성: 지금 나가는 쪽이 밝다
            bool awakened = def.IsAwakenedFor(me.Job);
            float y = 162;
            y = SkillBlock(t, x, y, w, "NORMAL", L.T("detail.normal"), def.Normal, card, !awakened, Kit.Cyan, null);
            if (def.Awakened != null)
            {
                Kit.Hairline(t, x, y + 4, w, 0.25f);
                y = SkillBlock(t, x, y + 22, w, "AWAKENED", L.F("detail.awakened", CardText.JobName(def.Job)), def.Awakened, card, awakened, Kit.Gold,
                    awakened ? null : L.F("detail.awakenNote", CardText.JobName(def.Job)));
            }

            // 지금 대상과의 상성: 아래 가로 띠 (유리 초록 · 불리 붉음 · 보통 남색)
            var enemy = enemyTarget.Side == BattleSide.Enemy && enemyTarget.Index >= 0 ? session.Enemies[enemyTarget.Index] : null;
            if (enemy != null && def.Category != SkillCategory.Heal && def.Category != SkillCategory.Support && def.Category != SkillCategory.Defense)
            {
                double multiplier = ElementChart.Multiplier(def.Element, enemy.Element);
                string verdict = multiplier > 1 ? L.F("detail.good", multiplier) : multiplier < 1 ? L.F("detail.bad", multiplier) : L.T("detail.even");
                var tone = multiplier > 1 ? Kit.Hp : multiplier < 1 ? Ui.Hex("#E2735A") : Kit.Dim;
                var band = Kit.Fade(t, "Versus", multiplier > 1 ? Ui.Hex("#1E4A2E") : multiplier < 1 ? Ui.Hex("#4A2220") : Kit.Navy, (0, 0.9f), (0.75f, 0.6f), (1, 0));
                band.rectTransform.TopLeft(x, DetailH - 112, w, 46);
                var vsIcon = Ui.Icon(band.transform, $"Icons/icon_element_{Ui.ElementKey(enemy.Element)}", 26);
                if (vsIcon != null)
                    vsIcon.rectTransform.TopLeft(16, 10, 26, 26);
                Kit.Fit(Kit.Label(band.transform, L.F("detail.vs", enemy.Name, CardText.ElementName(enemy.Element), $"<color=#{ColorUtility.ToHtmlStringRGB(tone)}>{verdict}</color>"),
                    20, Kit.Text, look: Kit.Look.Plain), 14).rectTransform.TopLeft(54, 0, w - 70, 46);
            }

            Kit.Label(t, L.T("detail.hint"), 15, Kit.Dim.WithAlpha(0.8f), TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain).rectTransform.BottomRight(52, 18, w, 30);
            cardDetail.gameObject.AddComponent<EscapeToClose>().OnEscape = CloseCardDetail;
            StartCoroutine(Pop(holder));
        }

        /// <summary>
        /// 스킬 한 갈래: 머리(Cinzel 영문 + 한국어 이름, 지금 나가는 쪽이면 마름모와 「지금 나가는 효과」) + 효과 줄들.
        /// 다음 갈래를 그릴 y를 돌려준다.
        /// </summary>
        private static float SkillBlock(Transform t, float x, float y, float w, string kicker, string title, CardSkill skill, CardInstance card,
            bool active, Color tint, string note)
        {
            float textX = x;
            if (active)
            {
                var mark = Kit.Diamond(t, "Active", tint, 12);
                mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = new Vector2(0, 1);
                mark.rectTransform.anchoredPosition = new Vector2(x + 6, -(y + 15));
                textX = x + 24;
            }
            var head = Kit.Label(t, kicker, 14, active ? tint : tint.WithAlpha(0.55f), face: Kit.Face.Title, look: Kit.Look.Plain, spacing: 25);
            head.rectTransform.TopLeft(textX, y, 200, 30);
            var name = Kit.Label(t, title, 21, active ? Kit.Text : Kit.Dim, look: Kit.Look.Plain);
            name.rectTransform.TopLeft(textX + Kit.Width(head) + 16, y, w - 260, 30);
            if (active)
                Kit.Label(t, L.T("detail.active"), 15, tint, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain).rectTransform.TopLeft(x, y, w, 30);
            y += 38;
            foreach (var line in CardText.DescribeSkill(skill, card.Level, card.Card.MaxLevel))
            {
                var label = Kit.Label(t, line, 25, active ? Color.white : Kit.Dim.WithAlpha(0.8f), TextAlignmentOptions.TopLeft, look: active ? Kit.Look.Shadow : Kit.Look.Plain);
                label.textWrappingMode = TextWrappingModes.Normal;
                label.rectTransform.TopLeft(x + 24, y, w - 24, 36);
                float h = Mathf.Max(34, label.GetPreferredValues(line, w - 24, 0).y);
                label.rectTransform.sizeDelta = new Vector2(w - 24, h);
                y += h + 4;
            }
            if (note != null)
            {
                Kit.Label(t, note, 16, Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(x + 24, y, w - 24, 26);
                y += 28;
            }
            return y + 6;
        }

        private void CloseCardDetail()
        {
            if (cardDetail != null)
                Destroy(cardDetail.gameObject);
            cardDetail = null;
        }
    }
}
