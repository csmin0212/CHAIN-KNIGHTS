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
                    tutorialQueue.Enqueue(new Tip { Text = "어서 오세요, 첫 의뢰네요! 아래가 <b>손패</b>예요. 카드를 누르면 고르고, 다시 누르면 빼요.\n카드 왼쪽 위 숫자가 <b>코스트</b>. 이번 턴 코스트(왼쪽 아래 COST) 안에서 여러 장 낼 수 있어요.", AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, Highlight = "Hand" });
                    tutorialQueue.Enqueue(new Tip { Text = "카드 아래 <b>큰 숫자</b>가 위력이에요. 적을 누르면 <b>대상</b>이 바뀌고, 「▼ 대상」이 붙어요.\n오른쪽 위 <b>상성 바퀴</b>를 보세요. 밝게 커진 속성이 지금 적에게 2배로 들어가요.", AnchorX = 0.5f, AnchorY = 1, X = 0, Y = -560, Highlight = "Enemies" });
                    tutorialQueue.Enqueue(new Tip { Text = "동료가 무슨 카드를 냈는지는 <b>공개 전까지 보이지 않아요</b>. 대신 <b>신호</b>로 의도를 전해요. 한 턴에 3번까지.\n동료 말풍선도 신호예요. 「화 체인 가자」가 보이면 화 속성 카드를 맞춰 보세요.", AnchorX = 1, AnchorY = 0, X = -560, Y = 400, Highlight = "Controls" });
                    tutorialQueue.Enqueue(new Tip { Text = "카드를 고르고 빨간 <b>확정</b>을 누르면 이번 턴 끝. 모두가 확정하면 카드가 한 번에 공개돼요.\n제한 시간이 끝나면 고른 카드 그대로 나가요. 자, 첫 턴을 시작해 볼까요?", AnchorX = 1, AnchorY = 0, X = -520, Y = 180 });
                    break;
                case 2:
                    tutorialQueue.Enqueue(new Tip { Text = "<b>체인</b>: 서로 다른 동료가 같은 턴에 <b>같은 속성</b> 카드를 내면 피해·회복이 ×1.2 → ×1.4 → ×1.6!\n내 카드끼리는 안 돼요. 동료의 「○ 체인 가자」 신호를 믿고 속성을 맞추는 게 이 게임의 핵심이에요.", AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560 });
                    break;
                case 3:
                    tutorialQueue.Enqueue(new Tip { Text = "적 위의 <b>꼬리표</b>가 이번 턴 적의 행동 예고예요. 「→ 나」면 내가 맞아요.\n붉은 테두리는 전체 공격. 보스는 <b>부위</b>를 부수면 그 부위의 패턴이 끊겨요. 이제 혼자서도 괜찮겠죠? 행운을 빌어요!", AnchorX = 0.5f, AnchorY = 1, X = 0, Y = -560 });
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
            tutorialBox.At(tip.AnchorX, tip.AnchorY, tip.X, tip.Y, 640, 150);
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
            var who = Ui.Label(bubble.transform, "마르그리트 · 길드 접수원", Ui.Caption, Ui.PaperInk, TextAnchor.UpperLeft, bold: true);
            who.rectTransform.TopLeft(104, 12, 400, 16);
            var text = Ui.Label(bubble.transform, tip.Text, Ui.Small, Ui.Hex("#2B2A30"), TextAnchor.UpperLeft);
            text.rectTransform.Inset(104, 40, 20, 32);
            text.lineSpacing = 1.3f;
            var next = Ui.PrimaryButton(bubble.transform, tutorialQueue.Count > 0 ? "다음" : "알겠어요", Ui.Small, ShowNextTip, out _);
            ((RectTransform)next.transform).BottomRight(16, 10, 110, 30);
            var skip = Ui.Label(bubble.transform, "안내 건너뛰기", Ui.Caption, Ui.PaperFaint, TextAnchor.MiddleLeft);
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
            // 옅은 금빛 덮개 + 테두리 선 (안이 비치게)
            var ring = Ui.Box(overlayLayer, "Highlight", Ui.GoldHi.WithAlpha(0.14f), 10);
            ring.raycastTarget = false;
            var edge = Ui.Rect(ring.transform, "Edge").gameObject.AddComponent<Image>();
            edge.sprite = UiSprites.Rounded(10);
            edge.type = Image.Type.Sliced;
            edge.color = Ui.GoldHi.WithAlpha(0.9f);
            edge.rectTransform.Fill();
            edge.raycastTarget = false;
            var inner = Ui.Box(edge.transform, "Inner", Ui.Ink.WithAlpha(0f), 8);
            inner.rectTransform.Fill(inset: 3);
            inner.raycastTarget = false;
            edge.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var line = Ui.Box(ring.transform, "Line", Ui.GoldHi.WithAlpha(0.95f), 10);
            line.rectTransform.Fill();
            line.raycastTarget = false;
            var cut = Ui.Box(line.transform, "Cut", Ui.Ink, 8);
            cut.rectTransform.Fill(inset: 3);
            cut.raycastTarget = false;
            cut.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Destroy(edge.gameObject);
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
