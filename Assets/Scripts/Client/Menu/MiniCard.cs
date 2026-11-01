using System;
using ChainKnights.Client.Battle;
using ChainKnights.Client.UI;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>목록용 작은 카드 (덱 칸, 보유 카드, 도감). 손패 카드(CardFace v2)를 줄여 그린다.</summary>
    public static class MiniCard
    {
        public static RectTransform Build(Transform parent, CardDefinition def, int level, Job viewerJob, float w, float h, string effect = null)
        {
            // 손패 카드와 같은 앞면(CardFace v2)을 줄여 그린다. effect 글은 이제 숫자 판이 대신한다.
            return CardFace.Build(parent, def, w, h, new CardFace.Options { Level = level, ViewerJob = viewerJob, ShowLevel = true });
        }

        /// <summary>아직 못 얻은 카드 (도감): 어두운 실루엣에 성과 "미발견"만.</summary>
        public static RectTransform BuildUnknown(Transform parent, CardDefinition def, float w, float h)
        {
            var root = Ui.Rect(parent, "Unknown");
            root.sizeDelta = new Vector2(w, h);
            var edge = Ui.Box(root, "Edge", Ui.GoldDark.WithAlpha(0.55f), 6);
            edge.rectTransform.Fill();
            var body = Ui.Box(edge.transform, "Body", Ui.Hex("#15161B"), 5);
            body.rectTransform.Fill(inset: 1);
            body.raycastTarget = false;

            float artHeight = Mathf.Round(h * 0.5f);
            var window = Ui.Box(body.transform, "Art", Ui.Hex("#1F2026"), 6);
            window.rectTransform.Fill(0, 1, 1, 1);
            window.rectTransform.offsetMin = new Vector2(0, -artHeight);
            window.raycastTarget = false;
            var shadow = Ui.Icon(window.transform, def.Job == Job.None ? "Enemies/enemy_golem" : $"Icons/icon_job_{Ui.JobKey(def.Job)}", artHeight * 0.7f);
            if (shadow != null)
            {
                shadow.rectTransform.At(0.5f, 0.5f, 0, 0, artHeight * 0.7f, artHeight * 0.7f);
                shadow.color = new Color(0, 0, 0, 0.75f);
            }
            var mark = Ui.Label(window.transform, "?", (int)(artHeight * 0.45f), Ui.GoldDark, TextAnchor.MiddleCenter, bold: true, serifFont: true);
            mark.color = Ui.GoldDark.WithAlpha(0.8f);

            var plate = Ui.Box(body.transform, "Plate", Ui.Hex("#2A2620"), 3);
            plate.rectTransform.At(0.5f, 1, 0, -artHeight - 2, w - 6, 22);
            plate.raycastTarget = false;
            Ui.Label(plate.transform, "? ? ?", 12, Ui.Hex("#B9AE96"), TextAnchor.MiddleCenter, bold: true);

            var line = Ui.Label(body.transform, L.F("mini.unknownLine", CardText.Stars(def.Rarity)), 11, Ui.Dim, TextAnchor.MiddleCenter);
            line.rectTransform.Fill(0, 0, 1, 0);
            line.rectTransform.offsetMin = new Vector2(2, 4);
            line.rectTransform.offsetMax = new Vector2(-2, 22);
            var number = Ui.Label(body.transform, $"No. {def.Id}", 11, Ui.GoldDark, TextAnchor.UpperLeft);
            number.rectTransform.offsetMin = new Vector2(8, 0);
            number.rectTransform.offsetMax = new Vector2(0, -6);
            return root;
        }

        /// <summary>오른쪽 위 작은 딱지 ("덱" 같은).</summary>
        public static void Badge(RectTransform card, string text)
        {
            // 리링크풍: 붉은 밀랍은 결정 버튼에만 쓰므로 표시 딱지는 하늘색
            var badge = Ui.Box(card, "Badge", Kit.Sky, 3);
            badge.rectTransform.At(1, 1, -18, -13, 30, 20);
            badge.raycastTarget = false;
            Ui.Label(badge.transform, text, 12, Ui.Hex("#0F2638"), TextAnchor.MiddleCenter, bold: true);
        }

        /// <summary>어둡게 덮는다 (덱에 이미 든 보유 카드).</summary>
        public static void Shade(RectTransform card, float alpha = 0.5f)
        {
            var shade = Ui.Box(card, "Shade", Kit.Night.WithAlpha(alpha), 6);
            shade.rectTransform.Fill();
            shade.raycastTarget = false;
        }

        /// <summary>누를 수 있게 하고, 마우스를 올리면 hover를 부른다. 투명한 판을 맨 위에 깐다.</summary>
        public static void MakeInteractive(RectTransform card, Action onClick, Action onHover)
        {
            var hit = Ui.Box(card, "Hit", Color.clear, 6);
            hit.rectTransform.Fill();
            var highlight = Ui.Box(hit.transform, "Highlight", Kit.Cyan.WithAlpha(0), 6);
            highlight.rectTransform.Fill();
            highlight.raycastTarget = false;
            Ui.MakeButton(hit, onClick, highlight, 1.05f, feedbackTarget: card);
            hit.GetComponent<ButtonFx>().GlowAlpha = 0.08f;
            var notify = hit.gameObject.AddComponent<HoverNotify>();
            notify.Enter = onHover;
        }
    }

    /// <summary>카드 미리보기에 마우스 진입·이탈을 알린다. 시각 반응은 Ui.MakeButton이 맡는다.</summary>
    public sealed class HoverNotify : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action Enter;
        public Action Exit;

        public void OnPointerEnter(PointerEventData eventData)
        {
            Enter?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Exit?.Invoke();
        }

    }
}
