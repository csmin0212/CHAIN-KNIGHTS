using ChainKnights.Core.Text;
using System;
using System.Collections.Generic;
using ChainKnights.Client.Menu;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Town;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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
            /// <summary>말하는 동료 (꿈 속 안내). null이면 접수원 마르그리트.</summary>
            public Job? Speaker;
            /// <summary>손패에서 이 종류의 카드 한 장을 짚는다 (없으면 손패 전체). Highlight보다 먼저 본다.</summary>
            public SkillCategory? HandKind;
        }

        private bool tutorialActive;
        private bool tutorialHold;
        private RectTransform tutorialBox;
        private readonly Queue<Tip> tutorialQueue = new Queue<Tip>();

        private void BeginTutorialIfNeeded()
        {
            // 확인용 실행(-autoshot)은 늘 안내를 보여주고, 끝났다고 저장하지 않는다.
            bool preview = Array.IndexOf(Environment.GetCommandLineArgs(), "-autoshot") >= 0;
            tutorialActive = DreamActive || ((preview || festival || !GameSettings.TutorialDone || ProSortieActive) && CurrentQuest.Id == "start-1");
            // 접수대에서 「해 봤어요. 짧게요.」를 골랐거나 꿈에서 이미 배웠으면 신호 · 체인 · 적의 예고만
            tutorialShort = TownProgress.Has(profile, "pro:short") || TownProgress.Has(profile, "pro:dream");
        }

        private bool tutorialShort;

        /// <summary>턴이 시작될 때 그 턴의 안내를 큐에 넣고 첫 말풍선을 띄운다.</summary>
        private void TutorialOnTurn(int turn)
        {
            if (!tutorialActive)
                return;
            tutorialQueue.Clear();
            if (DreamActive)
            {
                DreamTips(turn);
                // 안내 앞에 보스 연출 (깨진 결정 · 3턴의 흰 숨 예고)
                StartCoroutine(DreamTurnEvents(turn));
                return;
            }
            switch (turn)
            {
                // 말풍선 하나에 한 호흡 (Docs/대사_지침.md 4-1). 길면 쪼갠다.
                case 1:
                    // 11/09: 마르그리트가 따라 나와 뒤에서 말한다 (설계_프롤로그.md 4-8). 「짧게」면 신호부터
                    if (!tutorialShort)
                    {
                        tutorialQueue.Enqueue(new Tip { Text = L.T("tut.1a"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, Highlight = "Hand" });
                        tutorialQueue.Enqueue(new Tip { Text = L.T("tut.1b"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, Highlight = "Hand" });
                        // 대상 바꾸기(1c)와 보스 부위(3b)는 첫 전투에 없는 것이라 뺐다
                        tutorialQueue.Enqueue(new Tip { Text = L.T("tut.1d"), AnchorX = 0.5f, AnchorY = 1, X = 0, Y = -560, Highlight = "Enemies" });
                    }
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.1e"), AnchorX = 1, AnchorY = 0, X = -560, Y = 400, Highlight = "Controls/Actions/SignalArea" });
                    tutorialQueue.Enqueue(new Tip { Text = OpeningChainTip(), AnchorX = 1, AnchorY = 0, X = -560, Y = 400, Highlight = "Controls/Actions/SignalArea" });
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.1g"), AnchorX = 1, AnchorY = 0, X = -520, Y = 330, Highlight = "Controls/Actions/Confirm" });
                    break;
                case 2:
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.2a"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560 });
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.2b"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560 });
                    break;
                case 3:
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.3a"), AnchorX = 0.5f, AnchorY = 1, X = 0, Y = -560 });
                    tutorialQueue.Enqueue(new Tip { Text = L.T("tut.3c"), AnchorX = 0.5f, AnchorY = 1, X = 0, Y = -560 });
                    break;
                default:
                    return;
            }
            ShowNextTip();
        }

        /// <summary>신호 읽기 안내: 개막 체인 속성이 정해져 있으면 그 속성 이름으로 (「화 체인 가자」면 화를 맞춰 보세요).</summary>
        private string OpeningChainTip()
        {
            var element = session?.OpeningChainElement;
            return element.HasValue ? L.F("tut.1fChain", CardText.ElementName(element.Value)) : L.T("tut.1f");
        }

        private float tipShownAt;

        /// <summary>안내 말풍선의 키. 막 뜬 말풍선은 0.2초 쉬어 앞 화면의 키가 그대로 넘기지 않게. 키를 썼으면 true.</summary>
        private bool TutorialKeys()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (Time.unscaledTime - tipShownAt < 0.2f)
                return false;
            if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                SkipTutorial();
                return true;
            }
            bool next = (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (!next)
                return false;
            Sound.Play("sfx_button");
            ShowNextTip();
            return true;
        }

        private void SkipTutorial()
        {
            tutorialQueue.Clear();
            tutorialActive = false;
            if (!DreamActive)
                MarkTutorialDone();
            ShowNextTip();
        }

        private void ShowNextTip()
        {
            tipShownAt = Time.unscaledTime;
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
                    if (!DreamActive)
                        MarkTutorialDone();
                }
                return;
            }
            tutorialHold = true;
            var tip = tutorialQueue.Dequeue();
            if (tip.HandKind.HasValue && session != null)
            {
                var hand = session.Arthurs[Me].Hand;
                int at = -1;
                for (int i = 0; i < hand.Count && at < 0; i++)
                    if (hand[i].Card.Category == tip.HandKind.Value)
                        at = i;
                Highlight(at >= 0 ? "Hand/HandCard" + at : "Hand");
            }
            else if (tip.Highlight != null)
                Highlight(tip.Highlight);

            // 리링크풍 안내: 어두운 유리 판 + 위 하늘빛 실선, 왼쪽에 접수원 마름모 얼굴, 아래 「안내 건너뛰기」와 하늘색 「다음」 띠
            tutorialBox = Ui.Rect(overlayLayer, "Tutorial");
            bool wide = L.Language != "ko";
            float w = wide ? 820 : 800, h = wide ? 236 : 236;
            tutorialBox.At(tip.AnchorX, tip.AnchorY, tip.X, tip.Y, w, h);
            var panel = Kit.Glass(tutorialBox, "Panel", w, h);
            panel.color = Ui.Hex("#0C1424").WithAlpha(0.94f);
            panel.raycastTarget = true;
            panel.rectTransform.Fill();
            Kit.Fade(panel.transform, "Top", Kit.Cyan, (0, 0.9f), (0.7f, 0.2f), (1, 0)).rectTransform.TopLeft(0, 0, w, 2);
            // 말하는 사람: 꿈 속에선 동료 넷, 그 밖엔 마르그리트
            var faceArt = tip.Speaker.HasValue
                ? Art.Get($"Characters/arthur_bust_{Ui.JobKey(tip.Speaker.Value)}")
                : Art.Get("Characters/npc_clerk_bust_smile") ?? Art.Get("Characters/npc_clerk_bust");
            var face = Kit.DiamondPortrait(panel.transform, faceArt, 62, true);
            face.TopLeft(30, 30, 62, 62);
            string speakerName = tip.Speaker.HasValue ? $"{Ui.CharacterName(tip.Speaker.Value)} · {CardText.JobName(tip.Speaker.Value)}" : L.T("tut.clerk");
            Kit.Label(panel.transform, speakerName, 17, Kit.Gold).rectTransform.TopLeft(122, 12, w - 140, 26);
            var text = Kit.Label(panel.transform, tip.Text, 19, Kit.Text, TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.lineSpacing = 12;
            text.rectTransform.TopLeft(122, 40, w - 146, h - 84);

            var next = Ui.Rect(panel.transform, "Next").gameObject.AddComponent<Image>();
            next.sprite = KitArt.Chevron(150, 36, 12, (0, 0.95f), (1, 0.95f));
            next.color = Ui.Hex("#7CC4E2");
            next.rectTransform.BottomRight(0, 12, 150, 36);
            var nextLabel = Kit.Label(next.transform, tutorialQueue.Count > 0 ? L.T("tut.next") : L.T("tut.ok"), 17, Ui.Hex("#0F2638"), TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain);
            nextLabel.rectTransform.TopLeft(12, 0, 138, 36);
            var nextPress = next.gameObject.AddComponent<KitPress>();
            nextPress.Label = nextLabel;
            nextPress.Rest = nextPress.Hover = nextLabel.color;
            nextPress.Run = ShowNextTip;

            var skip = Ui.Rect(panel.transform, "Skip").gameObject.AddComponent<Image>();
            skip.color = Color.clear;
            skip.rectTransform.BottomLeft(118, 12, 180, 36);
            var skipLabel = Kit.Label(skip.transform, L.T("tut.skip"), 15, Kit.Dim, look: Kit.Look.Plain);
            skipLabel.rectTransform.Fill();
            skipLabel.rectTransform.offsetMin = new Vector2(4, 0);
            var skipPress = skip.gameObject.AddComponent<KitPress>();
            skipPress.Label = skipLabel;
            skipPress.Rest = Kit.Dim;
            skipPress.Run = SkipTutorial;
            StartCoroutine(Pop(tutorialBox));
        }

        private static void MarkTutorialDone()
        {
            // 확인용 실행과 체험 모드는 저장을 쓰지 않는다 (다음 사람도 안내를 본다)
            if (ProfileStore.ReadOnly)
                return;
            GameSettings.TutorialDone = true;
            GameSettings.Save();
        }

        private RectTransform highlightRing;

        private void Highlight(string name)
        {
            var target = battleLayer.Find(name) as RectTransform;
            // 화면을 통째로 채운 층(Controls 등)은 틀을 그려도 의미가 없다
            if (target == null)
                return;
            // 네 변의 하늘색 실선으로 된 틀 (안은 비친다)
            var ring = Ui.Rect(overlayLayer, "Highlight").gameObject.AddComponent<Image>();
            ring.color = Color.clear;
            ring.raycastTarget = false;
            foreach (var (name2, xMin, yMin, xMax, yMax, w, h) in new[]
            {
                ("Top", 0f, 1f, 1f, 1f, 0f, 3f), ("Bottom", 0f, 0f, 1f, 0f, 0f, 3f), ("Left", 0f, 0f, 0f, 1f, 3f, 0f), ("Right", 1f, 0f, 1f, 1f, 3f, 0f),
            })
            {
                var bar = Ui.Box(ring.transform, name2, Kit.Cyan.WithAlpha(0.95f), 1);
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
