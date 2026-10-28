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

            var edge = Ui.Box(root, "Edge", def.Rarity >= 5 ? Ui.GoldHi : def.Rarity >= 4 ? Ui.Gold : Ui.GoldDark, 6);
            edge.rectTransform.Fill();
            var body = Ui.Box(edge.transform, "Body", Ui.Hex("#1B1C24"), 5);
            body.rectTransform.Fill(inset: def.Rarity >= 4 ? 2 : 1);
            body.raycastTarget = false;

            float artHeight = Mathf.Round(h * 0.52f);
            var window = Ui.Rect(body.transform, "Art");
            window.Fill(0, 1, 1, 1);
            window.offsetMin = new Vector2(3, -artHeight);
            window.offsetMax = new Vector2(-3, -3);
            window.gameObject.AddComponent<RectMask2D>();
            CardWidget.BuildArt(window, def);
            var fade = Ui.Scrim(window, "Fade", Ui.Ink.WithAlpha(0.7f), Ui.Side.Bottom);
            fade.rectTransform.Fill(0, 0, 1, 0.35f);

            int nameSize = def.NameKo.Length > 9 ? (w < 130 ? 10 : 12) : (w < 130 ? 12 : 13);
            Ui.Pill(body.transform, def.NameKo, nameSize, out var plate);
            plate.rectTransform.Fill(0, 1, 1, 1);
            plate.rectTransform.offsetMin = new Vector2(3, -(artHeight + 18));
            plate.rectTransform.offsetMax = new Vector2(-3, -(artHeight - 4));
            plate.raycastTarget = false;
            var strip = Ui.Box(body.transform, "Element", Ui.ElementColor(def.Element), 1);
            strip.rectTransform.Fill(0, 1, 1, 1);
            strip.rectTransform.offsetMin = new Vector2(3, -(artHeight + 20));
            strip.rectTransform.offsetMax = new Vector2(-3, -(artHeight + 18));
            strip.raycastTarget = false;

            float y = artHeight + 20;
            if (effect != null)
            {
                var paper = Ui.PaperBox(body.transform, "Effect", 2);
                paper.rectTransform.Fill(0, 1, 1, 1);
                paper.rectTransform.offsetMin = new Vector2(7, -(y + 46));
                paper.rectTransform.offsetMax = new Vector2(-7, -(y + 6));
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
            coin.rectTransform.At(0, 1, 16, -16, coin.rectTransform.sizeDelta.x, coin.rectTransform.sizeDelta.y);
            coin.AddShadow(0.5f, 2);
            Ui.Number(coin.transform, def.Cost.ToString(), w < 130 ? 15 : 17, Ui.Memo, TextAnchor.MiddleCenter).AddOutline(0.9f, 1.5f);
            return root;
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

            var line = Ui.Label(body.transform, $"{CardText.Stars(def.Rarity)} · 미발견", 11, Ui.Dim, TextAnchor.MiddleCenter);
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
            var badge = Ui.Box(card, "Badge", Ui.Wax, 3);
            badge.rectTransform.At(1, 1, -18, -13, 30, 20);
            badge.raycastTarget = false;
            Ui.Label(badge.transform, text, 12, Ui.Memo, TextAnchor.MiddleCenter, bold: true);
        }

        /// <summary>어둡게 덮는다 (덱에 이미 든 보유 카드).</summary>
        public static void Shade(RectTransform card, float alpha = 0.5f)
        {
            var shade = Ui.Box(card, "Shade", Ui.Ink.WithAlpha(alpha), 6);
            shade.rectTransform.Fill();
            shade.raycastTarget = false;
        }

        /// <summary>누를 수 있게 하고, 마우스를 올리면 hover를 부른다. 투명한 판을 맨 위에 깐다.</summary>
        public static void MakeInteractive(RectTransform card, Action onClick, Action onHover)
        {
            var hit = Ui.Box(card, "Hit", Color.clear, 6);
            hit.rectTransform.Fill();
            // 카드 전체는 HoverNotify가 키우므로 버튼 자체의 크기 반응은 끈다.
            Ui.MakeButton(hit, onClick, null, 1f);
            var notify = hit.gameObject.AddComponent<HoverNotify>();
            notify.Enter = onHover;
            notify.Target = card;
        }
    }

    /// <summary>마우스가 올라오면 알려 주고, 대상을 부드럽게 살짝 키운다.</summary>
    public sealed class HoverNotify : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action Enter;
        public Action Exit;
        public RectTransform Target;
        public float Scale = 1.05f;
        private bool hover;

        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            Enter?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            Exit?.Invoke();
        }

        private void Update()
        {
            if (Target == null)
                return;
            float k = 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime);
            Target.localScale = Vector3.Lerp(Target.localScale, Vector3.one * (hover ? Scale : 1f), k);
        }
    }
}
