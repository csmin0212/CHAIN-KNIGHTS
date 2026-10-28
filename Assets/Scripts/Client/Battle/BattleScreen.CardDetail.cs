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
    /// 전투 중 카드 상세: 손패 카드를 오른쪽 버튼으로 누르면 큰 카드와 효과 전문(통상·각성 둘 다)이 뜬다.
    /// 시간은 멈추지 않는다 (제한 시간 안에 판단하는 것도 게임). Esc나 바깥을 누르면 닫힌다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private RectTransform cardDetail;

        private void ShowCardDetail(CardInstance card)
        {
            CloseCardDetail();
            var def = card.Card;
            var me = session.Arthurs[Me];
            cardDetail = Ui.Rect(overlayLayer, "CardDetail").Fill();
            var dim = Ui.Backdrop(cardDetail, 0.55f, blockClicks: true);
            Ui.MakeButton(dim, CloseCardDetail, null, 1f, sound: false);

            var panel = Ui.Frame(cardDetail, "Panel");
            ((RectTransform)panel.transform.parent).At(0.5f, 0.5f, 0, 20, 900, 520);
            var big = CardFace.Build(panel.transform, def, 322, 451, new CardFace.Options { Level = card.Level, ViewerJob = me.Job, ShowLevel = true });
            big.anchorMin = big.anchorMax = new Vector2(0, 0.5f);
            big.anchoredPosition = new Vector2(24 + 161, 0);
            foreach (var graphic in big.GetComponentsInChildren<Graphic>())
                graphic.raycastTarget = false;

            float x = 380;
            var name = Ui.Heading(panel.transform, def.NameKo, Ui.H2, Ui.GoldHi);
            name.rectTransform.TopLeft(x, 24, 480, 36);
            bool awakened = def.IsAwakenedFor(me.Job);
            var meta = Ui.Label(panel.transform,
                L.F("detail.meta", CardText.Stars(def.Rarity), CardText.JobName(def.Job), CardText.ElementName(def.Element), CardFace.CategoryName(def.Category), def.Cost, card.Level, def.MaxLevel),
                Ui.Small, Ui.Dim);
            meta.rectTransform.TopLeft(x, 64, 480, 22);
            Ui.Rule(panel.transform, x, 94, 480);

            float y = 106;
            foreach (var (title, skill, active) in new[] { (L.T("detail.normal"), def.Normal, !awakened), (L.F("detail.awakened", CardText.JobName(def.Job)), def.Awakened, awakened) })
            {
                if (skill == null)
                    continue;
                var head = Ui.Label(panel.transform, (active ? "▶ " : "") + title, Ui.Small, active ? Ui.GoldHi : Ui.Dim, TextAnchor.UpperLeft, bold: true);
                head.rectTransform.TopLeft(x, y, 480, 22);
                var lines = string.Join("\n", CardText.DescribeSkill(skill, card.Level, def.MaxLevel));
                var body = Ui.Label(panel.transform, lines, Ui.Body, active ? Ui.Text : Ui.Dim, TextAnchor.UpperLeft);
                body.rectTransform.TopLeft(x + 12, y + 26, 468, 90);
                body.lineSpacing = 1.3f;
                y += 26 + 22 * Mathf.Max(1, lines.Count(c => c == '\n') + 1) + 22;
            }

            // 상성 한 줄: 지금 대상에게 이 카드의 속성이 어떤가
            var enemy = enemyTarget.Side == BattleSide.Enemy && enemyTarget.Index >= 0 ? session.Enemies[enemyTarget.Index] : null;
            if (enemy != null && def.Category != SkillCategory.Heal && def.Category != SkillCategory.Support && def.Category != SkillCategory.Defense)
            {
                double multiplier = ElementChart.Multiplier(def.Element, enemy.Element);
                string verdict = multiplier > 1 ? L.F("detail.good", multiplier) : multiplier < 1 ? L.F("detail.bad", multiplier) : L.T("detail.even");
                var color = multiplier > 1 ? Ui.Good : multiplier < 1 ? Ui.Danger : Ui.Dim;
                var vs = Ui.Label(panel.transform, L.F("detail.vs", enemy.Name, CardText.ElementName(enemy.Element), verdict), Ui.Small, color, TextAnchor.UpperLeft, bold: true);
                vs.rectTransform.TopLeft(x, y + 4, 480, 22);
            }

            var hint = Ui.Label(panel.transform, L.T("detail.hint"), Ui.Caption, Ui.Dim.WithAlpha(0.8f), TextAnchor.LowerRight);
            hint.rectTransform.Inset(0, 14, 24, 0);
            hint.rectTransform.anchorMax = new Vector2(1, 0);
            hint.rectTransform.offsetMax = new Vector2(-24, 36);
            cardDetail.gameObject.AddComponent<EscapeToClose>().OnEscape = CloseCardDetail;
            StartCoroutine(Pop((RectTransform)panel.transform.parent));
        }

        private void CloseCardDetail()
        {
            if (cardDetail != null)
                Destroy(cardDetail.gameObject);
            cardDetail = null;
        }
    }
}
