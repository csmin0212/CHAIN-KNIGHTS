using System.Collections;
using System.Collections.Generic;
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
    /// 넷 체인 컷인: 네 사람이 한 속성으로 이었을 때 (꿈 3턴의 절정, 보통 전투에서도 같다).
    /// 어두운 띠 위로 넷의 반신이 왼쪽부터 차례로 미끄러져 들어오고, 가운데에 「4체인」과 배율이 찍힌다. 속성 빛으로 테두리.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private IEnumerator FullChainCutIn(Element element, List<int> members)
        {
            var tint = Ui.ElementColor(element);
            var band = Ui.Box(fxLayer, "FullChain", Ui.Ink.WithAlpha(0.94f), 1);
            band.rectTransform.At(0.5f, 0.5f, 0, 40, 2400, 400);
            band.raycastTarget = false;
            foreach (bool top in new[] { true, false })
            {
                var stripe = Ui.Box(band.transform, top ? "Top" : "Bottom", tint, 1);
                stripe.rectTransform.Fill(0, top ? 1 : 0, 1, top ? 1 : 0);
                if (top)
                    stripe.rectTransform.offsetMin = new Vector2(0, -6);
                else
                    stripe.rectTransform.offsetMax = new Vector2(0, 6);
                stripe.raycastTarget = false;
            }

            // 넷의 반신: 기울어진 칸에 나란히 (화면 가운데 1400 폭)
            const float slotW = 330, slotH = 380;
            var faces = new List<RectTransform>();
            for (int k = 0; k < members.Count && k < BattleRules.MaxArthurs; k++)
            {
                var job = session.Arthurs[members[k]].Job;
                var frame = Ui.Rect(band.transform, "Face" + k);
                frame.At(0.5f, 0.5f, -525 + k * 350, 0, slotW, slotH);
                var mask = frame.gameObject.AddComponent<RectMask2D>();
                mask.padding = Vector4.zero;
                var back = Ui.Box(frame, "Back", Color.Lerp(Ui.Ink, tint, 0.25f), 1);
                back.rectTransform.Fill();
                back.raycastTarget = false;
                var art = Art.Get($"Characters/arthur_bust_{Ui.JobKey(job)}");
                if (art != null)
                {
                    var image = Ui.Rect(frame, "Art").gameObject.AddComponent<Image>();
                    image.sprite = art;
                    image.preserveAspect = true;
                    image.raycastTarget = false;
                    image.rectTransform.At(0.5f, 0.5f, 0, -20, slotW * 1.3f, slotH * 1.3f);
                }
                var edge = Ui.Box(frame, "Edge", tint, 1);
                edge.rectTransform.Fill(0, 0, 1, 0);
                edge.rectTransform.offsetMax = new Vector2(0, 6);
                edge.raycastTarget = false;
                Kit.Label(frame, Ui.CharacterName(job), 22, Color.white, TextAlignmentOptions.BottomLeft, face: Kit.Face.Title, look: Kit.Look.Glow)
                    .rectTransform.BottomLeft(14, 12, slotW - 28, 32);
                frame.gameObject.AddComponent<CanvasGroup>().alpha = 0;
                faces.Add(frame);
            }

            // 글씨 뒤 어두운 판 (반신 위에서도 읽히게). 위아래 가는 속성 빛 줄
            var plate = Ui.Box(band.transform, "Plate", Ui.Ink.WithAlpha(0.86f), 1);
            plate.rectTransform.At(0.5f, 0.5f, 0, -10, 2400, 210);
            plate.raycastTarget = false;
            foreach (float y in new[] { 105f, -105f })
            {
                var line = Ui.Box(plate.transform, "Line", tint.WithAlpha(0.8f), 1);
                line.rectTransform.At(0.5f, 0.5f, 0, y, 2400, 3);
                line.raycastTarget = false;
            }
            var plateGroup = plate.gameObject.AddComponent<CanvasGroup>();
            plateGroup.alpha = 0;
            var title = Kit.Label(band.transform, L.F("battle.fullChain", members.Count), 120, Color.white, TextAlignmentOptions.Center, face: Kit.Face.Title, look: Kit.Look.Glow);
            title.fontStyle = FontStyles.Italic;
            title.color = Color.Lerp(Color.white, tint, 0.35f);
            title.rectTransform.At(0.5f, 0.5f, 0, 30, 1400, 150);
            var sub = Kit.Label(band.transform, L.F("battle.fullChainSub", BattleRules.ChainMultiplier(members.Count).ToString("0.0")), 30, Kit.Atk,
                TextAlignmentOptions.Center, face: Kit.Face.Title, look: Kit.Look.Glow);
            sub.rectTransform.At(0.5f, 0.5f, 0, -70, 1400, 44);
            var titleGroup = title.gameObject.AddComponent<CanvasGroup>();
            var subGroup = sub.gameObject.AddComponent<CanvasGroup>();
            titleGroup.alpha = subGroup.alpha = 0;

            var group = band.gameObject.AddComponent<CanvasGroup>();
            var rect = band.rectTransform;
            Sound.Play("sfx_cutin", "sfx_critical", 0.7f);
            yield return Tween(0.16f, t => rect.localScale = new Vector3(1, t, 1));

            // 한 사람씩 왼쪽에서 들어온다
            for (int k = 0; k < faces.Count; k++)
            {
                var face = faces[k];
                var faceGroup = face.GetComponent<CanvasGroup>();
                float x = -525 + k * 350;
                Sound.Play("sfx_chain", volume: 0.55f);
                StartCoroutine(Tween(0.18f, t =>
                {
                    faceGroup.alpha = t;
                    face.anchoredPosition = new Vector2(x - 160 * (1 - t) * (1 - t), 0);
                }));
                yield return new WaitForSeconds(0.11f);
            }
            yield return new WaitForSeconds(0.12f);

            // 넷이 다 서면 글씨가 찍히고 빛이 튄다
            Sound.Play("sfx_critical", volume: 0.8f);
            StartCoroutine(Shake(12f, 0.25f));
            Burst(title.rectTransform, "Effects/fx_critical", tint, 520);
            Particles(title.rectTransform, tint, 26, 420);
            yield return Tween(0.14f, t =>
            {
                plateGroup.alpha = t;
                titleGroup.alpha = t;
                title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, t);
            });
            yield return Tween(0.12f, t => subGroup.alpha = t);
            yield return new WaitForSeconds(1.05f);
            yield return Tween(0.22f, t => group.alpha = 1 - t);
            Destroy(band.gameObject);
        }
    }
}
