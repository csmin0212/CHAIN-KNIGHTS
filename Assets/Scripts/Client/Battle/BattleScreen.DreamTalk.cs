using System;
using System.Collections;
using ChainKnights.Client.UI;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 꿈 전투의 동료 대화 (Docs/설계_꿈.md 「턴 머리 대화」). 마을 대화와 같은 비주얼 노벨 식:
    /// 전투는 뒤에 어둡게, 말하는 둘이 왼쪽 · 오른쪽에 서고 말하는 쪽만 밝다. 아래 대사창에 얼굴 · 이름 · 한 자씩 찍히는 대사.
    /// Enter · E · Space · 클릭 다음, Esc 그 대화 끝까지 넘기기. 대화 동안 시계는 멈춘다 (bossEventHold).
    /// 대사 키는 dream.talk.{턴}.{줄} (StoryStrings), 말하는 사람과 표정은 아래 표.
    /// </summary>
    public sealed partial class BattleScreen
    {
        /// <summary>턴마다 주고받는 말: (말하는 사람, 표정 "" · "smile" · "trouble"). 줄 번호가 키 끝 번호.</summary>
        private static readonly (Job who, string face)[][] DreamTalkScript =
        {
            // 1턴: 등장 직후. 누구부터 칠지
            new[] { (Job.Guardian, ""), (Job.Warrior, "smile"), (Job.Mage, ""), (Job.Warrior, ""), (Job.Priest, "smile"), (Job.Guardian, "") },
            // 2턴: 첫 체인 뒤. 뤼미에르가 공을 챙기고, 숨을 모으는 걸 본다
            new[] { (Job.Mage, "smile"), (Job.Warrior, "trouble"), (Job.Mage, ""), (Job.Priest, "trouble"), (Job.Guardian, "") },
            // 3턴: 흰 숨 예고 뒤. 넷이 맞추자는 약속
            new[] { (Job.Priest, "trouble"), (Job.Guardian, ""), (Job.Mage, "smile"), (Job.Warrior, ""), (Job.Guardian, "smile"), (Job.Warrior, "smile") },
        };

        private const float TalkStandLeftX = -560, TalkStandRightX = 540, TalkStandBottom = -24;

        private sealed class TalkSlot
        {
            public RectTransform Stand;
            public Image Art;
            public Job Who = Job.None;
        }

        /// <summary>그 턴의 동료 대화. 대사가 하나도 없으면(번역이 비었을 때) 바로 끝난다.</summary>
        private IEnumerator DreamTalk(int turn)
        {
            if (turn < 1 || turn > DreamTalkScript.Length)
                yield break;
            var script = DreamTalkScript[turn - 1];
            bossEventName = "talk" + turn;
            skipRequested = false;

            var root = Ui.Rect(overlayLayer, "DreamTalk").Fill();
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            var veil = Ui.Box(root, "Veil", Ui.Hex("#03070D"), 1);
            veil.rectTransform.Fill(inset: -40);
            veil.color = veil.color.WithAlpha(0.92f);
            veil.raycastTarget = true;

            var left = new TalkSlot();
            var right = new TalkSlot();
            var stands = Ui.Rect(root, "Stands").Fill();

            // 대사창 (마을 대화와 같은 판)
            float w = 1560, h = 210;
            var box = Ui.Plate(root, "Box", 0.93f, 14, Ui.Ink, Ui.GoldDark);
            Art.TryApply(box, "UI/ui_dialog_box", Color.white);
            box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(0.5f, 0);
            box.rectTransform.pivot = new Vector2(0.5f, 0);
            box.rectTransform.anchoredPosition = new Vector2(0, 36);
            box.rectTransform.sizeDelta = new Vector2(w, h);
            box.AddShadow(0.7f, 10);
            var face = Ui.Box(box.transform, "Face", Ui.GoldDark, 10);
            face.rectTransform.anchorMin = face.rectTransform.anchorMax = Vector2.zero;
            face.rectTransform.pivot = Vector2.zero;
            face.rectTransform.anchoredPosition = new Vector2(22, 22);
            face.rectTransform.sizeDelta = new Vector2(240, 260);
            face.raycastTarget = false;
            face.AddShadow(0.6f, 6);
            var faceBack = Ui.Box(face.transform, "Back", Ui.Hex("#0D0E13"), 9);
            faceBack.rectTransform.Fill(inset: 2);
            faceBack.raycastTarget = false;
            faceBack.gameObject.AddComponent<RectMask2D>();
            var faceArt = Ui.Rect(faceBack.transform, "Art").gameObject.AddComponent<Image>();
            faceArt.raycastTarget = false;
            faceArt.preserveAspect = true;
            var faceRect = faceArt.rectTransform;
            faceRect.anchorMin = faceRect.anchorMax = new Vector2(0.5f, 1);
            faceRect.pivot = new Vector2(0.5f, 1);
            faceRect.anchoredPosition = new Vector2(0, 6);
            faceRect.sizeDelta = new Vector2(288, 288);

            var name = Ui.Label(box.transform, "", Ui.H2 - 4, Ui.GoldHi, TextAnchor.MiddleLeft, bold: true);
            name.rectTransform.TopLeft(300, 24, 500, 32);
            name.raycastTarget = false;
            var role = Ui.Label(box.transform, "", Ui.Caption, Ui.Dim, TextAnchor.MiddleLeft);
            role.rectTransform.TopLeft(300, 24, 500, 32);
            role.raycastTarget = false;
            var body = Ui.Label(box.transform, "", 22, Ui.Text, TextAnchor.UpperLeft);
            body.rectTransform.TopLeft(300, 70, 1060, 120);
            body.lineSpacing = 1.55f;
            body.raycastTarget = false;
            var hint = Ui.Label(box.transform, L.T("dream.boss.skip"), Ui.Caption, Ui.Text.WithAlpha(0.5f), TextAnchor.LowerRight);
            hint.rectTransform.Inset(0, 12, 30, 0);
            hint.raycastTarget = false;
            var next = Ui.Label(box.transform, "▼", Ui.Small, Ui.Gold, TextAnchor.MiddleCenter, bold: true);
            next.raycastTarget = false;
            next.rectTransform.anchorMin = next.rectTransform.anchorMax = new Vector2(1, 0);
            next.rectTransform.anchoredPosition = new Vector2(-56, 50);
            next.rectTransform.sizeDelta = new Vector2(24, 24);
            next.gameObject.SetActive(false);

            yield return Tween(0.22f, t => group.alpha = t);
            bool auto = Array.IndexOf(Environment.GetCommandLineArgs(), "-autoshot") >= 0;
            Job last = Job.None;

            for (int i = 0; i < script.Length && !skipRequested; i++)
            {
                string text = L.T($"dream.talk.{turn}.{i + 1}");
                if (string.IsNullOrEmpty(text) || text == $"dream.talk.{turn}.{i + 1}")
                    continue;
                var (who, expr) = script[i];

                // 입상: 이미 서 있으면 그 자리, 아니면 방금 말한 사람이 아닌 쪽 자리를 바꿔 세운다
                TalkSlot speaking = left.Who == who ? left : right.Who == who ? right : null;
                if (speaking == null)
                {
                    speaking = left.Who == Job.None ? left : right.Who == Job.None ? right : left.Who == last ? right : left;
                    PlaceTalkStand(stands, speaking, who, expr, speaking == right);
                }
                else
                    SetTalkExpression(speaking, expr);
                var listening = speaking == left ? right : left;
                if (speaking.Art != null) speaking.Art.color = Color.white;
                if (listening.Art != null) listening.Art.color = QuietTint;
                if (speaking.Stand != null) speaking.Stand.SetAsLastSibling();
                last = who;

                string suffix = string.IsNullOrEmpty(expr) ? "" : "_" + expr;
                string key = Ui.JobKey(who);
                faceArt.sprite = Art.Get($"Characters/arthur_bust_{key}{suffix}") ?? Art.Get($"Characters/arthur_bust_{key}");
                faceArt.color = faceArt.sprite == null ? Color.clear : Color.white;
                name.text = Ui.CharacterName(who);
                role.text = CardText.JobName(who);
                role.rectTransform.TopLeft(300 + name.preferredWidth + 12, 26, 400, 32);

                // 한 자씩. 누르면 다 찍고, 다 찍힌 뒤 누르면 다음
                next.gameObject.SetActive(false);
                body.text = "";
                yield return null;
                float shown = 0;
                bool done = false;
                while (!done)
                {
                    shown += Time.unscaledDeltaTime * 38f;
                    int n = Mathf.Min(text.Length, Mathf.FloorToInt(shown));
                    body.text = text.Substring(0, n);
                    int key2 = CutsceneKey();
                    if (key2 == 2) { skipRequested = true; break; }
                    if (key2 == 1 || n >= text.Length) done = true;
                    if (!done) yield return null;
                }
                if (skipRequested)
                    break;
                body.text = text;
                next.gameObject.SetActive(true);
                Sound.Play("sfx_button", null, 0.25f);
                float waited = 0;
                while (true)
                {
                    yield return null;
                    waited += Time.unscaledDeltaTime;
                    next.rectTransform.anchoredPosition = new Vector2(-56, 50 + Mathf.Sin(waited * 6) * 3);
                    int k = CutsceneKey();
                    if (k == 2) { skipRequested = true; break; }
                    if (k == 1 || (auto && waited > 0.55f)) break;
                }
            }

            // 3턴 「약속」 뒤 한 장 그림 (Docs/요청_꿈_대화_스토리.md 에셋 1). 그림이 없으면 건너뛴다
            var promise = turn == DreamTalkScript.Length && !skipRequested ? Art.Get(DreamPromiseArt) : null;
            if (promise != null)
            {
                var cg = Ui.Rect(root, "Promise").gameObject.AddComponent<Image>();
                cg.sprite = promise;
                cg.preserveAspect = true;
                cg.raycastTarget = false;
                cg.rectTransform.Fill();
                cg.color = new Color(1, 1, 1, 0);
                var cgBack = Ui.Box(root, "PromiseBack", Color.black, 1);
                cgBack.rectTransform.Fill(inset: -40);
                cgBack.raycastTarget = false;
                cgBack.color = new Color(0, 0, 0, 0);
                cgBack.transform.SetSiblingIndex(cg.transform.GetSiblingIndex());
                yield return Tween(0.4f, t => { cg.color = new Color(1, 1, 1, t); cgBack.color = new Color(0, 0, 0, t); });
                yield return WaitOrKey(2.4f);
            }

            yield return Tween(0.2f, t => group.alpha = 1 - t);
            Destroy(root.gameObject);
            skipRequested = false;
        }

        private const string DreamPromiseArt = "Backgrounds/cg_dream_promise";

        private void PlaceTalkStand(RectTransform parent, TalkSlot slot, Job who, string expr, bool rightSide)
        {
            if (slot.Stand != null)
                Destroy(slot.Stand.gameObject);
            var stand = Ui.Figure(parent, who, 540, 900, out var art, expression: expr);
            stand.name = rightSide ? "Right" : "Left";
            stand.anchorMin = stand.anchorMax = new Vector2(0.5f, 0);
            stand.pivot = new Vector2(0.5f, 0);
            if (rightSide)
                art.rectTransform.localScale = new Vector3(-1, 1, 1);
            if (art.sprite != null)
                art.AddShadow(0.55f, 10);
            stand.anchoredPosition = new Vector2(rightSide ? TalkStandRightX : TalkStandLeftX, TalkStandBottom);
            slot.Stand = stand;
            slot.Art = art;
            slot.Who = who;
            StartCoroutine(SlideStandIn(stand));
        }

        private static void SetTalkExpression(TalkSlot slot, string expr)
        {
            if (slot.Art == null)
                return;
            string key = Ui.JobKey(slot.Who);
            string suffix = string.IsNullOrEmpty(expr) ? "" : "_" + expr;
            var sprite = Art.Get($"Characters/arthur_full_{key}{suffix}") ?? Art.Get($"Characters/arthur_full_{key}");
            if (sprite != null)
                slot.Art.sprite = sprite;
        }
    }
}
