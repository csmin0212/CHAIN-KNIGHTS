using ChainKnights.Core.Text;
using System;
using System.Collections.Generic;
using ChainKnights.Client.Menu;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 첫 전투 안내. 접수원 마르그리트가 말풍선으로 한 단계씩 알려 준다.
    /// 안내가 떠 있는 동안 제한 시간과 AI 동료는 멈춘다. 한 번 끝내면 다시 보여주지 않는다 (설정 → 저장 초기화로 되돌릴 수 있다).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private sealed class Tip
        {
            public string Text;
            /// <summary>말풍선 위치 (안전 영역 기준 anchor 0~1, 그리고 오프셋).</summary>
            public float AnchorX, AnchorY, X, Y;
            /// <summary>강조할 화면 요소 이름 (battleLayer 아래). null이면 없음.</summary>
            public string Highlight;
        }

        private bool tutorialActive;
        private bool tutorialHold;
        private RectTransform tutorialBox;
        private readonly Queue<Tip> tutorialQueue = new Queue<Tip>();

        private void BeginTutorialIfNeeded()
        {
            // 확인용 실행(-autoshot)은 늘 안내를 보여주고, 끝났다고 저장하지 않는다.
            bool preview = Array.IndexOf(Environment.GetCommandLineArgs(), "-autoshot") >= 0;
            tutorialActive = (preview || !GameSettings.TutorialDone) && CurrentQuest.Id == "start-1";
        }

        /// <summary>턴이 시작될 때 그 턴의 안내를 큐에 넣고 첫 말풍선을 띄운다.</summary>
        private void TutorialOnTurn(int turn)
        {
            if (!tutorialActive)
                return;
            tutorialQueue.Clear();
            switch (turn)
            {
                case 1:
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.1a"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, Highlight = "Hand" });
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.1b"), AnchorX = 0.5f, AnchorY = 1, X = 0, Y = -560, Highlight = "Enemies" });
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.1c"), AnchorX = 1, AnchorY = 0, X = -560, Y = 400, Highlight = "Controls" });
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.1d"), AnchorX = 1, AnchorY = 0, X = -520, Y = 180 });
                    break;
                case 2:
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.2"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560 });
                    break;
                case 3:
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.3"), AnchorX = 0.5f, AnchorY = 1, X = 0, Y = -560 });
                    break;
                default:
                    return;
            }
            ShowNextTip();
        }

        private void ShowNextTip()
        {
            if (tutorialBox != null)
                Destroy(tutorialBox.gameObject);
            tutorialBox = null;
            ClearHighlight();
            if (tutorialQueue.Count == 0)
            {
                tutorialHold = false;
                if (session != null && session.Turn >= 3)
                {
                    tutorialActive = false;
                    MarkTutorialDone();
                }
                return;
            }
            tutorialHold = true;
            var tip = tutorialQueue.Dequeue();
            if (tip.Highlight != null)
                Highlight(tip.Highlight);

            tutorialBox = Ui.Rect(overlayLayer, "Tutorial");
            bool wide = L.Language != "ko";
            tutorialBox.At(tip.AnchorX, tip.AnchorY, tip.X, tip.Y, wide ? 760 : 640, wide ? 176 : 150);
            var bubble = Ui.Bubble(tutorialBox, "Bubble");
            bubble.rectTransform.Fill();
            bubble.raycastTarget = true;
            bubble.AddShadow(0.6f, 6);
            var portrait = Ui.Rect(bubble.transform, "Clerk").gameObject.AddComponent<Image>();
            portrait.rectTransform.At(0, 0.5f, 52, 0, 72, 72);
            portrait.raycastTarget = false;
            var face = Art.Get("Characters/npc_clerk_bust") ?? Art.Get("Arthurs/arthur_portrait_priest");
            if (face != null)
            {
                portrait.sprite = face;
                portrait.preserveAspect = true;
            }
            else
            {
                portrait.color = Ui.Gold;
            }
            var who = Ui.Label(bubble.transform, L.T("tut.clerk"), Ui.Caption, Ui.PaperInk, TextAnchor.UpperLeft, bold: true);
            who.rectTransform.TopLeft(104, 12, 400, 16);
            var text = Ui.Label(bubble.transform, tip.Text, Ui.Small, Ui.Hex("#2B2A30"), TextAnchor.UpperLeft);
            text.rectTransform.Inset(104, 40, 20, 32);
            text.lineSpacing = 1.3f;
            var next = Ui.PrimaryButton(bubble.transform, tutorialQueue.Count > 0 ? L.T("tut.next") : L.T("tut.ok"), Ui.Small, ShowNextTip, out _);
            ((RectTransform)next.transform).BottomRight(16, 10, 110, 30);
            var skip = Ui.Label(bubble.transform, L.T("tut.skip"), Ui.Caption, Ui.PaperFaint, TextAnchor.MiddleLeft);
            skip.rectTransform.BottomLeft(104, 12, 160, 24);
            var skipHit = Ui.Box(bubble.transform, "SkipHit", Color.clear, 1);
            skipHit.rectTransform.BottomLeft(100, 8, 140, 30);
            Ui.MakeButton(skipHit, () =>
            {
                tutorialQueue.Clear();
                tutorialActive = false;
                MarkTutorialDone();
                ShowNextTip();
            }, null, 1f);
            StartCoroutine(Pop(tutorialBox));
        }

        private static void MarkTutorialDone()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-autoshot") >= 0)
                return;
            GameSettings.TutorialDone = true;
            GameSettings.Save();
        }

        private RectTransform highlightRing;

        private void Highlight(string name)
        {
            var target = battleLayer.Find(name) as RectTransform;
            if (target == null)
                return;
            // 네 변의 가는 금선으로 된 틀 (안은 비친다)
            var ring = Ui.Rect(overlayLayer, "Highlight").gameObject.AddComponent<Image>();
            ring.color = Color.clear;
            ring.raycastTarget = false;
            foreach (var (name2, xMin, yMin, xMax, yMax, w, h) in new[]
            {
                ("Top", 0f, 1f, 1f, 1f, 0f, 3f), ("Bottom", 0f, 0f, 1f, 0f, 0f, 3f), ("Left", 0f, 0f, 0f, 1f, 3f, 0f), ("Right", 1f, 0f, 1f, 1f, 3f, 0f),
            })
            {
                var bar = Ui.Box(ring.transform, name2, Ui.GoldHi.WithAlpha(0.95f), 1);
                bar.rectTransform.anchorMin = new Vector2(xMin, yMin);
                bar.rectTransform.anchorMax = new Vector2(xMax, yMax);
                bar.rectTransform.offsetMin = new Vector2(xMin == xMax && xMin == 1 ? -w : 0, yMin == yMax && yMin == 1 ? -h : 0);
                bar.rectTransform.offsetMax = new Vector2(xMin == xMax && xMin == 0 ? w : 0, yMin == yMax && yMin == 0 ? h : 0);
                bar.raycastTarget = false;
            }
            ring.rectTransform.position = target.position;
            ring.rectTransform.sizeDelta = target.rect.size + new Vector2(24, 24);
            ring.rectTransform.pivot = target.pivot;
            ring.gameObject.AddComponent<CardPulse>();
            highlightRing = ring.rectTransform;
        }

        private void ClearHighlight()
        {
            if (highlightRing != null)
                Destroy(highlightRing.gameObject);
            highlightRing = null;
        }
    }
}
