using System;
using ChainKnights.Client.Battle;
using ChainKnights.Client.UI;
using ChainKnights.Core.Cards;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 목록용 작은 카드 (덱 칸, 보유 카드, 도감). 전투 손패 카드와 같은 그림 규칙(일러스트 창, 속성 띠, 이름표)을
    /// 줄여서 그린다. 효과문은 effect가 있을 때만 (자리가 넉넉한 덱 칸).
    /// </summary>
    public static class MiniCard
    {
        public static RectTransform Build(Transform parent, CardDefinition def, int level, Job viewerJob, float w, float h, string effect = null)
        {
            var root = Ui.Rect(parent, def.NameKo);
            root.sizeDelta = new Vector2(w, h);

            var edge = Ui.Box(root, "Edge", def.Rarity >= 5 ? Ui.GoldHi : def.Rarity >= 4 ? Ui.Gold : Ui.GoldDark, 10);
            edge.rectTransform.Fill();
            var body = Ui.Box(edge.transform, "Body", Ui.PanelColor, 8);
            body.rectTransform.Fill(inset: def.Rarity >= 4 ? 3 : 2);
            body.raycastTarget = false;

            float artHeight = Mathf.Round(h * 0.5f);
            var window = Ui.Rect(body.transform, "Art");
            window.Fill(0, 1, 1, 1);
            window.offsetMin = new Vector2(0, -artHeight);
            window.offsetMax = Vector2.zero;
            window.gameObject.AddComponent<RectMask2D>();
            CardWidget.BuildArt(window, def);

            var strip = Ui.Box(body.transform, "Element", Ui.ElementColor(def.Element), 1);
            strip.rectTransform.Fill(0, 1, 1, 1);
            strip.rectTransform.offsetMin = new Vector2(0, -artHeight - 4);
            strip.rectTransform.offsetMax = new Vector2(0, -artHeight);
            strip.raycastTarget = false;

            int nameSize = def.NameKo.Length > 9 ? (w < 130 ? 10 : 12) : (w < 130 ? 12 : 13);
            Ui.Pill(body.transform, def.NameKo, nameSize, out var plate);
            plate.rectTransform.At(0.5f, 1, 0, -artHeight - 2, w - 14, 22);
            plate.raycastTarget = false;

            float y = artHeight + 18;
            if (effect != null)
            {
                var paper = Ui.PaperBox(body.transform, "Effect", 4);
                paper.rectTransform.Fill(0, 1, 1, 1);
                paper.rectTransform.offsetMin = new Vector2(8, -(y + 44));
                paper.rectTransform.offsetMax = new Vector2(-8, -(y + 4));
                paper.raycastTarget = false;
                var text = Ui.Label(paper.transform, effect, 11, Ui.PaperInk, TextAnchor.MiddleCenter, serifFont: true);
                text.rectTransform.Fill(inset: 3);
            }

            string awaken = def.IsAwakenedFor(viewerJob) ? "  <color=#E6C98A>◆</color>" : "";
            var line = Ui.Label(body.transform, $"{CardText.Stars(def.Rarity)} · Lv {level}{awaken}", 11, def.Rarity >= 4 ? Ui.GoldHi : Ui.Dim, TextAnchor.MiddleCenter);
            line.rectTransform.Fill(0, 0, 1, 0);
            line.rectTransform.offsetMin = new Vector2(2, 4);
            line.rectTransform.offsetMax = new Vector2(-2, 22);

            var coin = Ui.Coin(root, w < 130 ? 28 : 32);
            coin.rectTransform.At(0, 1, 17, -17, coin.rectTransform.sizeDelta.x, coin.rectTransform.sizeDelta.y);
            Ui.Label(coin.transform, def.Cost.ToString(), w < 130 ? 15 : 17, Ui.Memo, TextAnchor.MiddleCenter, bold: true, serifFont: true).AddOutline(0.9f, 1.5f);
            return root;
        }

        /// <summary>오른쪽 위 작은 딱지 ("덱" 같은).</summary>
        public static void Badge(RectTransform card, string text)
        {
            var badge = Ui.Box(card, "Badge", Ui.Wax, 4);
            badge.rectTransform.At(1, 1, -20, -14, 32, 20);
            badge.raycastTarget = false;
            Ui.Label(badge.transform, text, 12, Ui.Memo, TextAnchor.MiddleCenter, bold: true);
        }

        /// <summary>어둡게 덮는다 (덱에 이미 든 보유 카드).</summary>
        public static void Shade(RectTransform card, float alpha = 0.5f)
        {
            var shade = Ui.Box(card, "Shade", Ui.Ink.WithAlpha(alpha), 10);
            shade.rectTransform.Fill();
            shade.raycastTarget = false;
        }

        /// <summary>누를 수 있게 하고, 마우스를 올리면 hover를 부른다. 투명한 판을 맨 위에 깐다.</summary>
        public static void MakeInteractive(RectTransform card, Action onClick, Action onHover)
        {
            var hit = Ui.Box(card, "Hit", Color.clear, 10);
            hit.rectTransform.Fill();
            Ui.MakeButton(hit, onClick);
            var notify = hit.gameObject.AddComponent<HoverNotify>();
            notify.Enter = onHover;
            notify.Target = card;
        }
    }

    /// <summary>마우스가 올라오면 알려 주고, 대상을 살짝 키운다.</summary>
    public sealed class HoverNotify : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action Enter;
        public Action Exit;
        public RectTransform Target;
        public float Scale = 1.05f;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Target != null)
                Target.localScale = Vector3.one * Scale;
            Enter?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (Target != null)
                Target.localScale = Vector3.one;
            Exit?.Invoke();
        }
    }
}
