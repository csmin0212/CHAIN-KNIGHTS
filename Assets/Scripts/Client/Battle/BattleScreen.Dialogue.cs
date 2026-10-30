using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using ChainKnights.Core.Town;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 마을 대화 (Docs/UI_목업_마을.html, 설계_마을.md §4). 탑뷰 맵 위에서 NPC 옆에 일러스트 카드가 「촤라락」 펼쳐지고,
    /// 반대쪽에 대표 캐릭터 카드가 작게 서며, 말하는 쪽 카드 위에 작은 말풍선이 글자를 한 자씩 찍는다.
    /// 선택지는 대표 카드 위에. 노드·대사·효과 문자열은 Core.Town.TownScript, 진행 표식은 PlayerProfile.TownFlags.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private sealed class DialogueView
        {
            public TownNpc Npc;
            public LobbyActor Actor;
            public Vector2 Anchor;
            public DialogueNode Node;
            public string StartNode;
            public int Line;
            public bool Typing, ChoicesShown, Closing;
            public float Side;
            public RectTransform Root, NpcCard, HeroCard, Bubble, Choices;
            public Vector2 NpcAt, HeroAt; // 펼쳐진 뒤의 자리 (말풍선·선택지는 여기 기준)
            public RectTransform[] Ghosts;
            public Text BubbleName, BubbleText, Hint;
            public Image NpcArt, HeroArt;
            public CanvasGroup NpcGroup, HeroGroup;
            public readonly List<(DialogueChoice choice, Action pick)> ChoiceActions = new List<(DialogueChoice, Action)>();
            public Action AfterClose;
            public Coroutine Typewriter;
        }

        private DialogueView dialogue;
        private const float DialogueCps = 38f;

        /// <summary>대화 시작. npc가 없으면(이스터에그) anchor 월드 좌표 옆에 대표 카드만 선다.</summary>
        private void StartDialogue(string nodeId, TownNpc npc, Vector2? anchor = null)
        {
            var node = TownScript.Get(nodeId);
            if (node == null || dialogue != null || lobbyHud == null)
                return;
            CloseInteractList();
            var actor = npc != null ? lobbyActors.FirstOrDefault(a => a.Npc == npc) : null;
            if (actor != null)
                actor.Facing = lobbyMe.Pos.x < actor.Pos.x ? 1 : 2;
            lobbyMe.Moving = false;
            if (actor != null)
                lobbyMe.Facing = lobbyMe.Pos.x < actor.Pos.x ? 2 : 1;
            lobbyPrompt.gameObject.SetActive(false);
            lobbyNear = null;

            var view = new DialogueView { Npc = npc, Actor = actor, Anchor = actor?.Pos ?? anchor ?? lobbyMe.Pos, Node = node, StartNode = nodeId };
            var at = LobbyScreen(view.Anchor);
            view.Side = at.x <= 0 ? 1 : -1;
            dialogue = view;

            view.Root = Ui.Rect(lobbyHud, "Dialogue").Fill();
            var catcher = Ui.Rect(view.Root, "Catch").gameObject.AddComponent<Image>();
            catcher.color = Color.clear;
            catcher.rectTransform.Fill(inset: -600);
            Ui.MakeButton(catcher, AdvanceDialogue, hoverScale: 1f, sound: false);

            // NPC 카드 (크게) — 기준점 옆, 발끝 높이에서 선다. 뒤에 유령 카드 둘이 펼쳐지는 느낌을 낸다.
            float cardW = 340, cardH = 470;
            var npcAt = ClampCard(at + new Vector2(view.Side * 330, -60), cardW, cardH);
            if (npc != null)
            {
                view.Ghosts = new RectTransform[2];
                for (int i = 0; i < 2; i++)
                {
                    var ghost = Ui.Rect(view.Root, "Ghost" + i);
                    ghost.pivot = new Vector2(0.5f, 0);
                    ghost.sizeDelta = new Vector2(cardW, cardH);
                    ghost.anchoredPosition = npcAt;
                    var paper = Ui.PaperBox(ghost, "Paper", 6);
                    paper.rectTransform.Fill();
                    paper.raycastTarget = false;
                    paper.color = paper.color.WithAlpha(0.75f);
                    paper.AddShadow(0.5f, 6);
                    view.Ghosts[i] = ghost;
                }
                view.NpcCard = BuildDialogueCard(view.Root, cardW, cardH, npc, out view.NpcArt, out view.NpcGroup);
                view.NpcCard.anchoredPosition = npcAt;
                view.NpcAt = npcAt;
            }

            // 대표 카드 (작게) — 반대쪽
            float heroW = 230, heroH = 320;
            var heroAt = ClampCard(at + new Vector2(-view.Side * 300, -60), heroW, heroH);
            if (npc == null)
                heroAt = ClampCard(at + new Vector2(view.Side * 280, -60), heroW, heroH);
            view.HeroCard = BuildDialogueCard(view.Root, heroW, heroH, null, out view.HeroArt, out view.HeroGroup);
            view.HeroCard.anchoredPosition = heroAt;
            view.HeroAt = heroAt;

            // 말풍선 (말하는 카드 위)
            view.Bubble = Ui.Rect(view.Root, "Bubble");
            view.Bubble.pivot = new Vector2(0.5f, 0);
            view.Bubble.sizeDelta = new Vector2(440, 90);
            var bubbleBg = Ui.Plate(view.Bubble, "Bg", 0.95f, 10, Ui.Ink, Ui.GoldDark);
            bubbleBg.rectTransform.Fill();
            bubbleBg.raycastTarget = false;
            bubbleBg.AddShadow(0.6f, 5);
            var tail = Ui.Rect(view.Bubble, "Tail").gameObject.AddComponent<Image>();
            tail.sprite = UiSprites.SpeechTail;
            tail.color = Ui.Ink.WithAlpha(0.95f);
            tail.rectTransform.At(0.5f, 0, 0, -8, 26, 18);
            tail.raycastTarget = false;
            view.BubbleName = Ui.Label(view.Bubble, "", Ui.Caption, Ui.Gold, TextAnchor.UpperLeft, bold: true);
            view.BubbleName.rectTransform.TopLeft(18, 10, 300, 16);
            view.BubbleName.raycastTarget = false;
            view.BubbleText = Ui.Label(view.Bubble, "", Ui.Body, Ui.Paper, TextAnchor.UpperLeft);
            view.BubbleText.rectTransform.Inset(18, 26, 18, 30);
            view.BubbleText.lineSpacing = 1.3f;
            view.BubbleText.raycastTarget = false;
            view.Hint = Ui.Label(view.Bubble, L.T("town.dialog.hint"), Ui.Caption, Ui.Dim.WithAlpha(0.8f), TextAnchor.LowerRight);
            view.Hint.rectTransform.Inset(0, 8, 14, 0);
            view.Hint.raycastTarget = false;
            view.Bubble.gameObject.SetActive(false);

            StartCoroutine(UnfoldDialogue(view));
            ApplyDialogueEffect(node.Effect);
            ShowDialogueLine();
        }

        private static Vector2 ClampCard(Vector2 bottomCenter, float w, float h)
        {
            bottomCenter.x = Mathf.Clamp(bottomCenter.x, -960 + w / 2 + 16, 960 - w / 2 - 16);
            bottomCenter.y = Mathf.Clamp(bottomCenter.y, -540 + 24, 540 - h - 110);
            return bottomCenter;
        }

        /// <summary>
        /// 일러스트 카드 한 장: 길드 종이 위에 전신 그림, 아래 이름판. npc가 null이면 대표 캐릭터.
        /// NPC 전신 그림이 아직 없으면 도트 아바타를 크게 세운다 (에셋_목록 §10).
        /// </summary>
        private RectTransform BuildDialogueCard(RectTransform parent, float w, float h, TownNpc npc, out Image art, out CanvasGroup group)
        {
            var card = Ui.Rect(parent, npc != null ? "NpcCard" : "HeroCard");
            card.pivot = new Vector2(0.5f, 0);
            card.sizeDelta = new Vector2(w, h);
            group = card.gameObject.AddComponent<CanvasGroup>();
            var paper = Ui.PaperBox(card, "Paper", 6);
            paper.rectTransform.Fill();
            paper.raycastTarget = false;
            paper.AddShadow(0.65f, 8);
            var frame = Ui.Rect(card, "Frame").gameObject.AddComponent<Image>();
            frame.sprite = UiSprites.Ring(2);
            frame.color = Ui.GoldDark.WithAlpha(0.8f);
            frame.rectTransform.Fill(inset: 10);
            frame.raycastTarget = false;

            var window = Ui.Rect(card, "Window");
            window.Fill(0, 0, 1, 1, 16);
            window.offsetMin = new Vector2(16, 58);
            window.gameObject.AddComponent<RectMask2D>();
            art = null;
            string name, role;
            if (npc == null)
            {
                name = Ui.CharacterName(myJob);
                role = CardText.JobName(myJob);
                var figure = Ui.Figure(window, myJob, w - 32, h - 74, out art);
                figure.anchorMin = figure.anchorMax = new Vector2(0.5f, 0);
                figure.pivot = new Vector2(0.5f, 0);
                figure.anchoredPosition = new Vector2(0, -6);
            }
            else
            {
                name = npc.Name;
                role = npc.Role;
                var full = Art.Get("Characters/npc_" + npc.ArtKey + "_full");
                if (full != null)
                {
                    art = Ui.Rect(window, "Image").gameObject.AddComponent<Image>();
                    art.sprite = full;
                    art.preserveAspect = true;
                    art.raycastTarget = false;
                    art.rectTransform.Fill();
                }
                else
                {
                    var actor = lobbyActors.FirstOrDefault(a => a.Npc == npc);
                    var frames = actor?.Frames;
                    var backdrop = Ui.Box(window, "Back", Ui.Hex("#2B3550").WithAlpha(0.35f), 8);
                    backdrop.rectTransform.Fill();
                    backdrop.raycastTarget = false;
                    art = Ui.Rect(window, "Image").gameObject.AddComponent<Image>();
                    art.raycastTarget = false;
                    if (frames != null)
                    {
                        art.sprite = frames[0];
                        art.color = actor.Image.color;
                        float scale = Mathf.Min((w - 80) / 32f, (h - 120) / 48f);
                        art.rectTransform.anchorMin = art.rectTransform.anchorMax = new Vector2(0.5f, 0);
                        art.rectTransform.pivot = new Vector2(0.5f, 0);
                        art.rectTransform.anchoredPosition = new Vector2(0, 20);
                        art.rectTransform.sizeDelta = new Vector2(32 * scale, 48 * scale);
                    }
                    else
                    {
                        art.color = Ui.Hex("#2B3550");
                        art.rectTransform.Fill();
                    }
                }
            }

            var plate = Ui.Plate(card, "Name", 0.95f, 4, Ui.Ink, Ui.GoldDark);
            plate.rectTransform.At(0.5f, 0, 0, 14, w - 40, 40);
            plate.raycastTarget = false;
            var nameLabel = Ui.Label(plate.transform, name, npc != null ? Ui.H3 : Ui.Body, Ui.GoldHi, TextAnchor.MiddleLeft, bold: true);
            nameLabel.rectTransform.Inset(14, 0, 90, 0);
            nameLabel.raycastTarget = false;
            var roleLabel = Ui.Label(plate.transform, role, Ui.Caption, Ui.Dim, TextAnchor.MiddleRight);
            roleLabel.rectTransform.Inset(0, 0, 12, 0);
            roleLabel.raycastTarget = false;
            return card;
        }

        /// <summary>촤라락: 기준점에서 카드가 옆으로 펼쳐지며 선다. 유령 카드는 살짝 비껴 깔린다.</summary>
        private IEnumerator UnfoldDialogue(DialogueView view)
        {
            Sound.Play("sfx_card_flip", "sfx_card_play", 0.7f);
            if (view.NpcCard != null)
            {
                var card = view.NpcCard;
                var end = card.anchoredPosition;
                var start = LobbyScreen(view.Anchor) + new Vector2(0, -40);
                var ghostOffsets = new[] { new Vector2(-24, -6), new Vector2(18, -12) };
                var ghostAngles = new[] { -11f, 7f };
                card.anchoredPosition = start;
                card.localScale = new Vector3(0.05f, 0.9f, 1);
                card.localEulerAngles = new Vector3(0, 0, -16);
                foreach (var g in view.Ghosts)
                {
                    g.anchoredPosition = start;
                    g.localScale = new Vector3(0.05f, 0.9f, 1);
                }
                bool second = false;
                yield return Tween(0.28f, t =>
                {
                    float e = 1 - Mathf.Pow(1 - t, 3);
                    float sx = e < 0.8f ? Mathf.Lerp(0.05f, 1.06f, e / 0.8f) : Mathf.Lerp(1.06f, 1f, (e - 0.8f) / 0.2f);
                    card.anchoredPosition = Vector2.Lerp(start, end, e);
                    card.localScale = new Vector3(sx, Mathf.Lerp(0.9f, 1f, e), 1);
                    card.localEulerAngles = new Vector3(0, 0, Mathf.Lerp(-16, -2.5f, e));
                    for (int i = 0; i < view.Ghosts.Length; i++)
                    {
                        float ge = Mathf.Clamp01((e - 0.15f * (i + 1)) / (1 - 0.15f * (i + 1)));
                        view.Ghosts[i].anchoredPosition = Vector2.Lerp(start, end + ghostOffsets[i], ge);
                        view.Ghosts[i].localScale = new Vector3(Mathf.Lerp(0.05f, 1f, ge), Mathf.Lerp(0.9f, 1f, ge), 1);
                        view.Ghosts[i].localEulerAngles = new Vector3(0, 0, Mathf.Lerp(-16, ghostAngles[i], ge));
                    }
                    if (!second && t > 0.1f)
                    {
                        second = true;
                        Sound.Play("sfx_card_flip", "sfx_card_play", 0.45f);
                    }
                });
            }
            var hero = view.HeroCard;
            var heroEnd = hero.anchoredPosition;
            hero.localScale = new Vector3(0.4f, 0.4f, 1);
            yield return Tween(0.2f, t =>
            {
                float e = 1 - Mathf.Pow(1 - t, 2);
                hero.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, e);
                hero.anchoredPosition = heroEnd + new Vector2(0, (1 - e) * 36);
                hero.localEulerAngles = new Vector3(0, 0, Mathf.Lerp(6, 2, e));
            });
        }

        private void ShowDialogueLine()
        {
            var view = dialogue;
            if (view == null || view.Node.Lines.Count == 0)
                return;
            var line = view.Node.Lines[Mathf.Clamp(view.Line, 0, view.Node.Lines.Count - 1)];
            bool hero = line.Speaker == "hero";
            bool npcSpeaks = !hero && view.Npc != null && line.Speaker == view.Npc.Key;
            string speaker = hero ? Ui.CharacterName(myJob) : npcSpeaks ? view.Npc.Name : L.T("town.npc." + line.Speaker);
            string text = line.For(myJob);

            // 표정
            if (npcSpeaks && view.NpcArt != null)
            {
                var sprite = Art.Get("Characters/npc_" + view.Npc.ArtKey + "_full" + (string.IsNullOrEmpty(line.Expression) ? "" : "_" + line.Expression))
                    ?? Art.Get("Characters/npc_" + view.Npc.ArtKey + "_full");
                if (sprite != null)
                    view.NpcArt.sprite = sprite;
            }
            // 말하는 쪽을 밝게
            if (view.NpcGroup != null)
            {
                view.NpcGroup.alpha = hero ? 0.72f : 1f;
                view.NpcCard.localScale = Vector3.one * (hero ? 0.97f : 1f);
            }
            view.HeroGroup.alpha = hero || view.Npc == null ? 1f : 0.72f;
            view.HeroCard.localScale = Vector3.one * (hero || view.Npc == null ? 1f : 0.97f);

            bool overHero = hero || view.NpcCard == null;
            var over = overHero ? view.HeroCard : view.NpcCard;
            float width = hero && view.Npc != null ? 400 : 440;
            int perLine = Mathf.Max(8, (int)((width - 36) / 17f));
            int lines = Mathf.Max(1, Mathf.CeilToInt(text.Length / (float)perLine));
            view.Bubble.sizeDelta = new Vector2(width, 58 + lines * 24);
            var pos = (overHero ? view.HeroAt : view.NpcAt) + new Vector2(0, over.sizeDelta.y + 14);
            pos.x = Mathf.Clamp(pos.x, -960 + width / 2 + 12, 960 - width / 2 - 12);
            pos.y = Mathf.Min(pos.y, 540 - view.Bubble.sizeDelta.y - 12);
            view.Bubble.anchoredPosition = pos;
            view.Bubble.gameObject.SetActive(true);
            view.Bubble.SetAsLastSibling();
            view.BubbleName.text = speaker;
            view.Hint.text = L.T("town.dialog.hint");
            if (view.Typewriter != null)
                StopCoroutine(view.Typewriter);
            view.Typewriter = StartCoroutine(TypeDialogue(view, text));
            if (view.Choices != null)
            {
                Destroy(view.Choices.gameObject);
                view.Choices = null;
            }
            view.ChoicesShown = false;
        }

        private IEnumerator TypeDialogue(DialogueView view, string text)
        {
            view.Typing = true;
            view.BubbleText.text = "";
            float shown = 0;
            while (shown < text.Length)
            {
                shown += Time.unscaledDeltaTime * DialogueCps * GameSettings.BattleSpeed;
                int n = Mathf.Min(text.Length, (int)shown);
                view.BubbleText.text = text.Substring(0, n);
                yield return null;
            }
            view.BubbleText.text = text;
            view.Typing = false;
            view.Typewriter = null;
            if (view.Line >= view.Node.Lines.Count - 1 && view.Node.Choices.Count > 0)
                ShowDialogueChoices();
        }

        private IEnumerable<DialogueChoice> VisibleChoices(DialogueNode node) =>
            node.Choices.Where(c => c.Only == null || c.Only == myJob);

        /// <summary>선택지: 대표 카드 위, 번호 칩과 함께. 못 치르는 거래는 잠겨 보인다.</summary>
        private void ShowDialogueChoices()
        {
            var view = dialogue;
            if (view == null || view.ChoicesShown)
                return;
            view.ChoicesShown = true;
            view.ChoiceActions.Clear();
            var choices = VisibleChoices(view.Node).ToList();
            float w = 330, rowH = 44;
            view.Choices = Ui.Rect(view.Root, "Choices");
            view.Choices.pivot = new Vector2(0.5f, 0);
            view.Choices.sizeDelta = new Vector2(w, choices.Count * (rowH + 6) + 10);
            var at = view.HeroAt + new Vector2(0, view.HeroCard.sizeDelta.y + 14);
            if (view.Bubble.gameObject.activeSelf && Mathf.Abs(view.Bubble.anchoredPosition.x - at.x) < 400 && view.Bubble.anchoredPosition.y < at.y + view.Choices.sizeDelta.y)
            {
                // 말풍선이 대표 카드 위에 있으면 (대표가 말한 뒤) 선택지는 말풍선 위로
                at = view.Bubble.anchoredPosition + new Vector2(0, view.Bubble.sizeDelta.y + 10);
            }
            // 위쪽 HUD(장소판·접속자 목록)와 겹치지 않게 가운데 쪽으로
            at.x = Mathf.Clamp(at.x, -960 + w / 2 + 420, 960 - w / 2 - 330);
            at.y = Mathf.Min(at.y, 540 - view.Choices.sizeDelta.y - 12);
            view.Choices.anchoredPosition = at;
            for (int i = 0; i < choices.Count; i++)
            {
                var choice = choices[i];
                bool locked = !CanAffordEffect(choice.Effect, out string why);
                var row = Ui.Plate(view.Choices, "Choice", 0.95f, 6, locked ? Ui.Panel2 : Ui.PanelColor, locked ? Ui.Line : Ui.GoldDark);
                row.rectTransform.anchorMin = row.rectTransform.anchorMax = new Vector2(0.5f, 1);
                row.rectTransform.pivot = new Vector2(0.5f, 1);
                row.rectTransform.anchoredPosition = new Vector2(0, -5 - i * (rowH + 6));
                row.rectTransform.sizeDelta = new Vector2(w, rowH);
                row.AddShadow(0.5f, 3);
                var key = Ui.Plate(row.transform, "Key", 1f, 4, locked ? Ui.Panel2 : Ui.Wax, null);
                key.rectTransform.At(0, 0.5f, 22, 0, 26, 26);
                key.raycastTarget = false;
                Ui.Label(key.transform, (i + 1).ToString(), Ui.Small, Color.white, TextAnchor.MiddleCenter, bold: true).rectTransform.Fill();
                string label = choice.For(myJob);
                if (locked && why != null)
                    label += $"  <color=#9A9AA6>{why}</color>";
                var text = Ui.Label(row.transform, label, Ui.Small, locked ? Ui.Dim : Ui.Text, TextAnchor.MiddleLeft, bold: !locked);
                text.rectTransform.Inset(48, 0, 10, 0);
                text.raycastTarget = false;
                if (locked)
                {
                    row.raycastTarget = false;
                    view.ChoiceActions.Add((choice, null));
                }
                else
                {
                    var pick = choice;
                    Action act = () => PickDialogueChoice(pick);
                    Ui.MakeButton(row, act, hoverScale: 1.02f);
                    view.ChoiceActions.Add((choice, act));
                }
            }
            view.Hint.text = L.T("town.dialog.choose");
            StartCoroutine(Pop(view.Choices));
        }

        private void PickDialogueChoice(DialogueChoice choice)
        {
            var view = dialogue;
            if (view == null || view.Closing)
                return;
            Sound.Play("sfx_button");
            ApplyDialogueEffect(choice.Effect);
            GoToDialogueNode(choice.Next);
        }

        /// <summary>확인용 실행이 쓴다: n번째 보이는 선택지.</summary>
        private void PickDialogueChoice(int index)
        {
            var view = dialogue;
            if (view == null || !view.ChoicesShown || index < 0 || index >= view.ChoiceActions.Count)
                return;
            view.ChoiceActions[index].pick?.Invoke();
        }

        private void GoToDialogueNode(string nodeId)
        {
            var view = dialogue;
            var node = TownScript.Get(nodeId);
            if (view == null || node == null)
            {
                CloseDialogue();
                return;
            }
            view.Node = node;
            view.Line = 0;
            ApplyDialogueEffect(node.Effect);
            ShowDialogueLine();
        }

        /// <summary>E·Space·클릭: 찍는 중이면 다 보여주고, 아니면 다음 줄 → 선택지 → 다음 노드 → 끝.</summary>
        private void AdvanceDialogue()
        {
            var view = dialogue;
            if (view == null || view.Closing)
                return;
            if (view.Typing)
            {
                if (view.Typewriter != null)
                    StopCoroutine(view.Typewriter);
                view.Typewriter = null;
                view.Typing = false;
                var line = view.Node.Lines[Mathf.Clamp(view.Line, 0, view.Node.Lines.Count - 1)];
                view.BubbleText.text = line.For(myJob);
                if (view.Line >= view.Node.Lines.Count - 1 && view.Node.Choices.Count > 0)
                    ShowDialogueChoices();
                return;
            }
            if (view.ChoicesShown)
                return;
            if (view.Line + 1 < view.Node.Lines.Count)
            {
                view.Line++;
                ShowDialogueLine();
                return;
            }
            if (view.Node.Choices.Count > 0)
            {
                ShowDialogueChoices();
                return;
            }
            if (view.Node.Next != null)
            {
                GoToDialogueNode(view.Node.Next);
                return;
            }
            CloseDialogue();
        }

        private void CloseDialogue()
        {
            var view = dialogue;
            if (view == null || view.Closing)
                return;
            view.Closing = true;
            if (view.Typewriter != null)
                StopCoroutine(view.Typewriter);
            StartCoroutine(FoldDialogue(view));
        }

        private IEnumerator FoldDialogue(DialogueView view)
        {
            view.Bubble.gameObject.SetActive(false);
            if (view.Choices != null)
                view.Choices.gameObject.SetActive(false);
            Sound.Play("sfx_card_flip", "sfx_card_play", 0.5f);
            var cards = new List<RectTransform> { view.HeroCard };
            if (view.NpcCard != null) cards.Add(view.NpcCard);
            if (view.Ghosts != null) cards.AddRange(view.Ghosts);
            var scales = cards.Select(c => c.localScale).ToList();
            yield return Tween(0.16f, t =>
            {
                for (int i = 0; i < cards.Count; i++)
                    if (cards[i] != null)
                        cards[i].localScale = new Vector3(scales[i].x * (1 - t), scales[i].y, 1);
            });
            if (view.Root != null)
                Destroy(view.Root.gameObject);
            if (dialogue == view)
                dialogue = null;
            if (view.StartNode == "clerk.talk" && lobbyClerk != null)
                TalkToClerk();
            view.AfterClose?.Invoke();
        }

        private void UpdateDialogue(Keyboard keyboard, Gamepad pad)
        {
            var view = dialogue;
            if (view == null || keyboard == null)
                return;
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                CloseDialogue();
                return;
            }
            if (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || (pad != null && pad.buttonSouth.wasPressedThisFrame))
                AdvanceDialogue();
            if (view.ChoicesShown)
            {
                var digits = new[] { keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key };
                for (int i = 0; i < digits.Length; i++)
                    if (digits[i].wasPressedThisFrame)
                    {
                        PickDialogueChoice(i);
                        break;
                    }
            }
        }

        // ───────────────────────── 효과 ─────────────────────────

        /// <summary>거래처럼 조건이 있는 효과를 지금 치를 수 있는지. 못 치르면 왜인지 짧게.</summary>
        private bool CanAffordEffect(string effect, out string why)
        {
            why = null;
            if (string.IsNullOrEmpty(effect))
                return true;
            foreach (var token in effect.Split('|'))
            {
                var parts = token.Split(':');
                if (parts[0] == "trade" && parts.Length >= 2 && parts[1].StartsWith("mat"))
                {
                    int need = int.Parse(parts[1].Substring(3));
                    if (profile.Materials < need)
                    {
                        why = L.F("town.toast.needMat", need);
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>
        /// 노드에 들어올 때·선택지를 고를 때. accept/report는 의뢰 줄기, gold/mat/token은 바로 보상, flag는 표식,
        /// trade는 재료↔골드, spar는 대화가 끝난 뒤 출격 준비로, hint는 숨은 상자를 드러내고, shake는 화면을 흔든다.
        /// </summary>
        private void ApplyDialogueEffect(string effect)
        {
            if (string.IsNullOrEmpty(effect))
                return;
            bool changed = false;
            foreach (var token in effect.Split('|'))
            {
                var parts = token.Split(':');
                string rest = token.Length > parts[0].Length ? token.Substring(parts[0].Length + 1) : "";
                switch (parts[0])
                {
                    case "accept":
                    {
                        var q = TownData.Quest(rest);
                        if (q == null) break;
                        TownProgress.Set(profile, $"q:{q.Id}:accepted");
                        Toast(L.F("town.toast.accepted", QuestCatalog.Get(q.QuestId)?.Name ?? q.Id));
                        Sound.Play("sfx_stamp", "sfx_button");
                        changed = true;
                        break;
                    }
                    case "report":
                    {
                        var q = TownData.Quest(rest);
                        if (q == null || TownProgress.Reported(profile, q)) break;
                        TownProgress.Set(profile, $"q:{q.Id}:done");
                        string got = GrantTownReward(q.RewardGold, q.RewardMaterials, q.RewardTokens, 0);
                        Toast(L.F("town.toast.reported", QuestCatalog.Get(q.QuestId)?.Name ?? q.Id, got));
                        Sound.Play("sfx_reward", "sfx_button");
                        changed = true;
                        break;
                    }
                    case "gold":
                    case "mat":
                    case "token":
                    {
                        int n = int.Parse(rest);
                        string got = GrantTownReward(parts[0] == "gold" ? n : 0, parts[0] == "mat" ? n : 0, parts[0] == "token" ? n : 0, 0);
                        Toast(L.F("town.toast.got", got));
                        Sound.Play("sfx_reward", "sfx_button");
                        changed = true;
                        break;
                    }
                    case "flag":
                        TownProgress.Set(profile, rest);
                        changed = true;
                        break;
                    case "trade":
                    {
                        // trade:mat5:gold400
                        int need = int.Parse(parts[1].Substring(3));
                        int gold = int.Parse(parts[2].Substring(4));
                        if (profile.Materials < need)
                        {
                            Toast(L.F("town.toast.needMat", need));
                            break;
                        }
                        profile.Materials -= need;
                        profile.Gold += gold;
                        Toast(L.F("town.toast.trade", $"{L.T("home.materials")} -{need} → {L.T("home.gold")} +{gold:N0}"));
                        Sound.Play("sfx_reward", "sfx_button");
                        changed = true;
                        break;
                    }
                    case "spar":
                    {
                        var sparQuest = QuestCatalog.Get("spar-" + rest);
                        if (sparQuest != null && dialogue != null)
                            dialogue.AfterClose = () =>
                            {
                                quest = sparQuest;
                                setupRegion = null;
                                ShowSetup();
                            };
                        break;
                    }
                    case "hint":
                        if (!TownProgress.Hinted(profile, rest))
                        {
                            TownProgress.Set(profile, "hint:" + rest);
                            Toast(L.T("town.toast.hint"));
                            changed = true;
                        }
                        break;
                    case "shake":
                        StartCoroutine(ShakeTown());
                        break;
                }
            }
            if (changed)
            {
                ProfileStore.Save(profile);
                RefreshTownMarkers();
                RefreshTownThings();
            }
        }

        private IEnumerator ShakeTown()
        {
            var layer = battleLayer;
            var origin = Vector2.zero;
            yield return Tween(0.45f, t =>
            {
                float amp = (1 - t) * 14;
                layer.anchoredPosition = origin + new Vector2(Mathf.Sin(t * 60) * amp, Mathf.Cos(t * 47) * amp * 0.6f);
            });
            layer.anchoredPosition = origin;
        }
    }
}
