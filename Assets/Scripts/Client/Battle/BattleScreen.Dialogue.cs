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
    /// 마을 대화 (설계_마을.md §4) — 비주얼 노벨 식. 맵은 뒤에 어둡게 그대로 보이고, 전신 입상이 왼쪽(대표)·오른쪽(NPC)에 서며
    /// 말하는 쪽만 밝다. 아래에 대사창: 왼쪽 얼굴 창, 이름, 본문(한 자씩), 오른쪽 위 기록·자동·건너뛰기. 선택지는 화면 가운데 세로 목록.
    /// 노드·대사·효과 문자열은 Core.Town.TownScript, 진행 표식은 PlayerProfile.TownFlags.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private sealed class DialogueView
        {
            public TownNpc Npc;
            public LobbyActor Actor;
            public DialogueNode Node;
            public string StartNode;
            public int Line;
            public bool Typing, ChoicesShown, Closing, Auto, Skipping, LogOpen;
            public float AutoWait, SkipWait;
            public RectTransform Root, Box, Face, Choices, Log, Next;
            public RectTransform HeroStand, NpcStand;
            public Image HeroArt, NpcArt, FaceArt, AutoButton, SkipButton;
            public Sprite HeroBase, NpcBase;
            public Color NpcBaseColor = Color.white; // 도트 대체 입상이면 로비 색조
            public Color HeroTarget = Color.white, NpcTarget = Color.white;
            public Text Name, Role, Body, Hint;
            public readonly List<(string who, string text)> History = new List<(string, string)>();
            public readonly List<(DialogueChoice choice, Action pick)> ChoiceActions = new List<(DialogueChoice, Action)>();
            /// <summary>선택지 줄 그림 (커서 색을 바꾼다)과 커서. -1이면 아직 아무 데도 (Enter 연타로 잘못 고르지 않게).</summary>
            public readonly List<Image> ChoiceRows = new List<Image>();
            public int ChoiceCursor = -1;
            public float ChoicesAt;
            public Action AfterClose;
            public Coroutine Typewriter;
        }

        private DialogueView dialogue;
        private const float DialogueCps = 38f;
        private static readonly Color QuietTint = Ui.Hex("#6E6E7A"); // 듣는 쪽 입상
        private const float HeroStandX = -560, NpcStandX = 540, StandBottom = -24;

        /// <summary>대화 시작. npc가 없으면(이스터에그) 대표 입상만 왼쪽에 선다.</summary>
        private void StartDialogue(string nodeId, TownNpc npc, Vector2? anchor = null)
        {
            var node = TownScript.Get(nodeId);
            if (node == null || dialogue != null || lobbyHud == null)
                return;
            CloseInteractList();
            var actor = npc != null ? lobbyActors.FirstOrDefault(a => a.Npc == npc) : null;
            if (actor != null)
            {
                actor.Facing = lobbyMe.Pos.x < actor.Pos.x ? 1 : 2;
                actor.Moving = false;
                actor.Target = actor.Pos;
            }
            lobbyMe.Moving = false;
            if (actor != null)
                lobbyMe.Facing = lobbyMe.Pos.x < actor.Pos.x ? 2 : 1;
            lobbyPrompt.gameObject.SetActive(false);
            lobbyNear = null;

            var view = new DialogueView { Npc = npc, Actor = actor, Node = node, StartNode = nodeId };
            dialogue = view;

            view.Root = Ui.Rect(lobbyHud, "Dialogue").Fill();
            var catcher = Ui.Rect(view.Root, "Catch").gameObject.AddComponent<Image>();
            catcher.color = Ui.Ink.WithAlpha(0.45f);
            catcher.rectTransform.Fill(inset: -600);
            Ui.MakeButton(catcher, AdvanceDialogue, hoverScale: 1f, sound: false);

            // 입상: 대표는 왼쪽, NPC는 오른쪽. 발은 대사창 뒤로 조금 들어간다.
            view.HeroStand = BuildHeroStand(view.Root, out view.HeroArt, out view.HeroBase);
            view.HeroStand.anchoredPosition = new Vector2(npc != null ? HeroStandX : HeroStandX + 120, StandBottom);
            if (npc != null)
            {
                view.NpcStand = BuildNpcStand(view.Root, npc, out view.NpcArt, out view.NpcBase, out view.NpcBaseColor);
                view.NpcStand.anchoredPosition = new Vector2(NpcStandX, view.NpcStand.anchoredPosition.y != 0 ? view.NpcStand.anchoredPosition.y : StandBottom);
            }

            BuildDialogueBox(view);
            SetTownHudQuiet(true);
            StartCoroutine(OpenDialogue(view));
            ApplyDialogueEffect(node.Effect);
            ShowDialogueLine();
        }

        /// <summary>대표 전신 입상 (Characters/arthur_full_{job}; 표정 _smile/_trouble).</summary>
        private RectTransform BuildHeroStand(RectTransform parent, out Image art, out Sprite baseSprite)
        {
            var stand = Ui.Figure(parent, myJob, 540, 900, out art);
            stand.name = "HeroStand";
            stand.anchorMin = stand.anchorMax = new Vector2(0.5f, 0);
            stand.pivot = new Vector2(0.5f, 0);
            baseSprite = art.sprite;
            if (art.sprite != null)
                art.AddShadow(0.55f, 10);
            return stand;
        }

        /// <summary>
        /// NPC 전신 입상. Characters/npc_{art}_full이 있으면 그대로 세우고, 아직 없으면 도트 아바타를 크게 세운다 (에셋_목록 §10).
        /// </summary>
        private RectTransform BuildNpcStand(RectTransform parent, TownNpc npc, out Image art, out Sprite baseSprite, out Color baseColor)
        {
            var stand = Ui.Rect(parent, "NpcStand");
            stand.anchorMin = stand.anchorMax = new Vector2(0.5f, 0);
            stand.pivot = new Vector2(0.5f, 0);
            var full = Art.Get("Characters/npc_" + npc.ArtKey + "_full");
            art = Ui.Rect(stand, "Image").gameObject.AddComponent<Image>();
            art.raycastTarget = false;
            baseColor = Color.white;
            if (full != null)
            {
                stand.sizeDelta = new Vector2(600, 980);
                art.sprite = full;
                art.preserveAspect = true;
                art.rectTransform.Fill();
                art.AddShadow(0.55f, 10);
            }
            else
            {
                var actor = lobbyActors.FirstOrDefault(a => a.Npc == npc);
                var frames = actor?.Frames;
                // 자리표시자: 도트를 7배로, 대사창 위에 올려 세운다 (전신 그림이 오면 위 가지로)
                float scale = 7f;
                stand.sizeDelta = new Vector2(32 * scale, 48 * scale);
                stand.anchoredPosition = new Vector2(0, 36 + 210 + 8);
                var shadow = Ui.Rect(stand, "Shadow").gameObject.AddComponent<Image>();
                shadow.sprite = UiSprites.Circle;
                shadow.color = Color.black.WithAlpha(0.35f);
                shadow.rectTransform.At(0.5f, 0, 0, 10, 150, 34);
                shadow.raycastTarget = false;
                art.rectTransform.Fill();
                if (frames != null)
                {
                    art.sprite = frames[0];
                    baseColor = actor.Image.color;
                    art.color = baseColor;
                }
                else
                    art.color = baseColor = Ui.Hex("#2B3550");
            }
            baseSprite = art.sprite;
            return stand;
        }

        /// <summary>하단 대사창: 어두운 판, 왼쪽 얼굴 창(판 위로 솟음), 이름·역할, 본문, 오른쪽 위 기록·자동·건너뛰기, 안내.</summary>
        private void BuildDialogueBox(DialogueView view)
        {
            float w = 1560, h = 210;
            var box = Ui.Plate(view.Root, "Box", 0.93f, 14, Ui.Ink, Ui.GoldDark);
            Art.TryApply(box, "UI/ui_dialog_box", Color.white);
            box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(0.5f, 0);
            box.rectTransform.pivot = new Vector2(0.5f, 0);
            box.rectTransform.anchoredPosition = new Vector2(0, 36);
            box.rectTransform.sizeDelta = new Vector2(w, h);
            box.AddShadow(0.7f, 10);
            Ui.MakeButton(box, AdvanceDialogue, hoverScale: 1f, sound: false);
            view.Box = box.rectTransform;

            // 얼굴 창
            float faceW = 240, faceH = 260;
            var face = Ui.Box(box.transform, "Face", Ui.GoldDark, 10);
            face.rectTransform.anchorMin = face.rectTransform.anchorMax = new Vector2(0, 0);
            face.rectTransform.pivot = new Vector2(0, 0);
            face.rectTransform.anchoredPosition = new Vector2(22, 22);
            face.rectTransform.sizeDelta = new Vector2(faceW, faceH);
            face.raycastTarget = false;
            face.AddShadow(0.6f, 6);
            view.Face = face.rectTransform;
            var faceBack = Ui.Box(face.transform, "Back", Ui.Hex("#0D0E13"), 9);
            faceBack.rectTransform.Fill(inset: 2);
            faceBack.raycastTarget = false;
            faceBack.gameObject.AddComponent<RectMask2D>();
            view.FaceArt = Ui.Rect(faceBack.transform, "Art").gameObject.AddComponent<Image>();
            view.FaceArt.raycastTarget = false;
            view.FaceArt.preserveAspect = true;

            view.Name = Ui.Label(box.transform, "", Ui.H2 - 4, Ui.GoldHi, TextAnchor.MiddleLeft, bold: true);
            view.Name.rectTransform.TopLeft(300, 24, 500, 32);
            view.Name.raycastTarget = false;
            view.Role = Ui.Label(box.transform, "", Ui.Caption, Ui.Dim, TextAnchor.MiddleLeft);
            view.Role.rectTransform.TopLeft(300, 24, 500, 32);
            view.Role.raycastTarget = false;
            view.Body = Ui.Label(box.transform, "", 22, Ui.Text, TextAnchor.UpperLeft);
            view.Body.rectTransform.TopLeft(300, 70, 1060, 120);
            view.Body.lineSpacing = 1.55f;
            view.Body.raycastTarget = false;

            // 기록 · 자동 · 건너뛰기
            float bx = w - 28 - 44;
            view.SkipButton = DialogueControl(box.transform, "▶▶", bx, ToggleDialogueSkip);
            bx -= 50;
            view.AutoButton = DialogueControl(box.transform, L.T("town.dialog.auto"), bx, ToggleDialogueAuto);
            bx -= 50;
            DialogueControl(box.transform, L.T("town.dialog.log"), bx, ToggleDialogueLog);

            view.Hint = Ui.Label(box.transform, L.T("town.dialog.hint"), Ui.Caption, Ui.Text.WithAlpha(0.5f), TextAnchor.LowerRight);
            view.Hint.rectTransform.Inset(0, 12, 30, 0);
            view.Hint.raycastTarget = false;

            // 다음 표식 (글자가 다 찍히면 깜빡인다)
            var next = Ui.Label(box.transform, "▼", Ui.Small, Ui.Gold, TextAnchor.MiddleCenter, bold: true);
            next.raycastTarget = false;
            view.Next = next.rectTransform;
            view.Next.anchorMin = view.Next.anchorMax = new Vector2(1, 0);
            view.Next.pivot = new Vector2(0.5f, 0.5f);
            view.Next.anchoredPosition = new Vector2(-56, 50);
            view.Next.sizeDelta = new Vector2(24, 24);
            view.Next.gameObject.SetActive(false);
        }

        /// <summary>대화 중에는 채팅·조작 안내를 숨기고 머리 위 이름표를 흐리게. 끝나면 되돌린다.</summary>
        private void SetTownHudQuiet(bool quiet)
        {
            if (lobbyHud == null) return;
            foreach (var (name, alpha) in new[] { ("Chat", 0f), ("Keys", 0f), ("Labels", 0.25f), ("Players", 0f) })
            {
                var t = lobbyHud.Find(name);
                if (t == null) continue;
                var group = t.GetComponent<CanvasGroup>() ?? t.gameObject.AddComponent<CanvasGroup>();
                group.alpha = quiet ? alpha : 1f;
                group.blocksRaycasts = !quiet;
            }
        }

        private Image DialogueControl(Transform parent, string label, float x, Action onClick)
        {
            var button = Ui.Plate(parent, "Ctl", 1f, 6, Ui.Panel2, Ui.Line);
            button.rectTransform.anchorMin = button.rectTransform.anchorMax = new Vector2(0, 1);
            button.rectTransform.pivot = new Vector2(0, 1);
            button.rectTransform.anchoredPosition = new Vector2(x, -18);
            button.rectTransform.sizeDelta = new Vector2(44, 32);
            var text = Ui.Label(button.transform, label, Ui.Caption, Ui.Dim, TextAnchor.MiddleCenter, bold: true);
            text.rectTransform.Fill();
            text.raycastTarget = false;
            Ui.MakeButton(button, onClick, hoverScale: 1.05f);
            return button;
        }

        private static void SetControlOn(Image button, bool on)
        {
            if (button == null) return;
            button.color = on ? Ui.Gold : Ui.Panel2;
            var text = button.GetComponentInChildren<Text>();
            if (text != null)
                text.color = on ? Ui.Ink : Ui.Dim;
        }

        /// <summary>열림: 입상이 옆에서 미끄러져 들어오고, 대사창이 아래에서 올라온다.</summary>
        private IEnumerator OpenDialogue(DialogueView view)
        {
            Sound.Play("sfx_card_flip", "sfx_card_play", 0.45f);
            var boxEnd = view.Box.anchoredPosition;
            var heroEnd = view.HeroStand.anchoredPosition;
            var npcEnd = view.NpcStand != null ? view.NpcStand.anchoredPosition : Vector2.zero;
            var boxGroup = view.Box.gameObject.AddComponent<CanvasGroup>();
            var heroGroup = view.HeroStand.gameObject.AddComponent<CanvasGroup>();
            var npcGroup = view.NpcStand != null ? view.NpcStand.gameObject.AddComponent<CanvasGroup>() : null;
            yield return Tween(0.24f, t =>
            {
                float e = 1 - Mathf.Pow(1 - t, 3);
                if (view.Box == null) return;
                view.Box.anchoredPosition = boxEnd + new Vector2(0, -50 * (1 - e));
                boxGroup.alpha = e;
                view.HeroStand.anchoredPosition = heroEnd + new Vector2(-60 * (1 - e), 0);
                heroGroup.alpha = e;
                if (view.NpcStand != null)
                {
                    view.NpcStand.anchoredPosition = npcEnd + new Vector2(60 * (1 - e), 0);
                    npcGroup.alpha = e;
                }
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
            string role = hero ? CardText.JobName(myJob) : npcSpeaks ? view.Npc.Role : "";
            string text = line.For(myJob);
            string expr = string.IsNullOrEmpty(line.Expression) ? "" : "_" + line.Expression;

            // 표정 (입상·얼굴 창)
            if (hero && view.HeroBase != null)
                view.HeroArt.sprite = Art.Get($"Characters/arthur_full_{Ui.JobKey(myJob)}{expr}") ?? view.HeroBase;
            if (npcSpeaks && view.NpcBase != null && Art.Get("Characters/npc_" + view.Npc.ArtKey + "_full") != null)
                view.NpcArt.sprite = Art.Get("Characters/npc_" + view.Npc.ArtKey + "_full" + expr) ?? view.NpcBase;
            SetDialogueFace(view, hero, npcSpeaks ? view.Npc : null, expr);

            // 말하는 쪽을 밝게, 앞에
            bool heroLit = hero || view.Npc == null;
            view.HeroTarget = heroLit ? Color.white : QuietTint;
            view.NpcTarget = !hero ? Color.white : QuietTint;
            if (view.NpcStand != null)
                view.NpcStand.SetSiblingIndex(hero ? 1 : 2);
            view.HeroStand.SetSiblingIndex(hero ? 2 : 1);
            // 대사창·선택지·기록은 늘 입상보다 앞 (입상 발이 대사창 뒤로 들어간다)
            view.Box.SetAsLastSibling();
            if (view.Choices != null) view.Choices.SetAsLastSibling();
            if (view.Log != null) view.Log.SetAsLastSibling();

            view.Name.text = speaker;
            view.Role.text = string.IsNullOrEmpty(role) ? "" : $"<color=#00000000><b><size={Ui.H2 - 4}>{speaker}</size></b></color>   {role}";
            view.Hint.text = L.T("town.dialog.hint");
            view.History.Add((speaker, text));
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

        /// <summary>얼굴 창: 대표/NPC 반신 그림 위쪽을 크게. 반신이 없으면 입상 그림을 그대로 쓴다.</summary>
        private void SetDialogueFace(DialogueView view, bool hero, TownNpc npc, string expr)
        {
            Sprite face = null;
            bool bust = true;
            if (hero || npc == null && view.Npc == null)
                face = Art.Get($"Characters/arthur_bust_{Ui.JobKey(myJob)}{expr}") ?? Art.Get($"Characters/arthur_bust_{Ui.JobKey(myJob)}");
            else if (npc != null)
            {
                face = Art.Get("Characters/npc_" + npc.ArtKey + "_bust" + expr) ?? Art.Get("Characters/npc_" + npc.ArtKey + "_bust");
                if (face == null && view.NpcArt != null)
                {
                    face = view.NpcArt.sprite;
                    bust = false;
                }
            }
            view.FaceArt.sprite = face;
            view.FaceArt.color = face == null ? Color.clear : bust ? Color.white : view.NpcBaseColor;
            var rt = view.FaceArt.rectTransform;
            if (bust)
            {
                // 반신(1200×1200)을 창 너비의 1.2배로, 위를 맞춰
                float size = 240 * 1.2f;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
                rt.pivot = new Vector2(0.5f, 1);
                rt.anchoredPosition = new Vector2(0, 6);
                rt.sizeDelta = new Vector2(size, size);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0);
                rt.pivot = new Vector2(0.5f, 0);
                rt.anchoredPosition = new Vector2(0, 10);
                rt.sizeDelta = new Vector2(32 * 5, 48 * 5);
            }
            view.Face.gameObject.SetActive(face != null);
        }

        private IEnumerator TypeDialogue(DialogueView view, string text)
        {
            view.Typing = true;
            view.Next.gameObject.SetActive(false);
            view.Body.text = "";
            float shown = 0;
            while (shown < text.Length)
            {
                shown += Time.unscaledDeltaTime * DialogueCps * GameSettings.BattleSpeed * (view.Skipping ? 8 : 1);
                int n = Mathf.Min(text.Length, (int)shown);
                view.Body.text = text.Substring(0, n);
                yield return null;
            }
            FinishDialogueLine(view, text);
        }

        private void FinishDialogueLine(DialogueView view, string text)
        {
            view.Body.text = text;
            view.Typing = false;
            view.Typewriter = null;
            bool last = view.Line >= view.Node.Lines.Count - 1;
            if (last && view.Node.Choices.Count > 0)
                ShowDialogueChoices();
            else
            {
                view.Next.gameObject.SetActive(true);
                view.AutoWait = 1.4f + text.Length * 0.035f;
                view.SkipWait = 0.12f;
            }
        }

        private IEnumerable<DialogueChoice> VisibleChoices(DialogueNode node) =>
            node.Choices.Where(c => c.Only == null || c.Only == myJob);

        /// <summary>선택지: 화면 가운데 세로 목록, 번호 칩. 못 치르는 거래는 잠겨 보인다. 자동·건너뛰기는 여기서 멈춘다.</summary>
        private void ShowDialogueChoices()
        {
            var view = dialogue;
            if (view == null || view.ChoicesShown)
                return;
            view.ChoicesShown = true;
            view.Skipping = false;
            SetControlOn(view.SkipButton, false);
            view.Next.gameObject.SetActive(false);
            view.ChoiceActions.Clear();
            view.ChoiceRows.Clear();
            view.ChoiceCursor = -1;
            view.ChoicesAt = Time.unscaledTime;
            var choices = VisibleChoices(view.Node).ToList();
            float w = 620, rowH = 54, gap = 10;
            view.Choices = Ui.Rect(view.Root, "Choices");
            view.Choices.anchorMin = view.Choices.anchorMax = new Vector2(0.5f, 0.5f);
            view.Choices.pivot = new Vector2(0.5f, 0.5f);
            view.Choices.sizeDelta = new Vector2(w, choices.Count * (rowH + gap) - gap);
            view.Choices.anchoredPosition = new Vector2(0, 60);
            for (int i = 0; i < choices.Count; i++)
            {
                var choice = choices[i];
                bool locked = !CanAffordEffect(choice.Effect, out string why);
                var row = Ui.Plate(view.Choices, "Choice", 0.94f, 8, locked ? Ui.Panel2 : Ui.Ink, locked ? Ui.Line : Ui.GoldDark);
                row.rectTransform.anchorMin = row.rectTransform.anchorMax = new Vector2(0.5f, 1);
                row.rectTransform.pivot = new Vector2(0.5f, 1);
                row.rectTransform.anchoredPosition = new Vector2(0, -i * (rowH + gap));
                row.rectTransform.sizeDelta = new Vector2(w, rowH);
                row.AddShadow(0.6f, 5);
                var key = Ui.Plate(row.transform, "Key", 1f, 4, locked ? Ui.Panel2 : Ui.Wax, null);
                key.rectTransform.At(0, 0.5f, 28, 0, 26, 26);
                key.raycastTarget = false;
                Ui.Label(key.transform, (i + 1).ToString(), Ui.Small, Color.white, TextAnchor.MiddleCenter, bold: true).rectTransform.Fill();
                string label = choice.For(myJob);
                if (locked && why != null)
                    label += $"  <color=#9A9AA6>{why}</color>";
                var text = Ui.Label(row.transform, label, Ui.Body + 1, locked ? Ui.Dim : Ui.Text, TextAnchor.MiddleLeft, bold: !locked);
                text.rectTransform.Inset(56, 0, 14, 0);
                text.raycastTarget = false;
                view.ChoiceRows.Add(row);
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
            view.History.Add((Ui.CharacterName(myJob), "▶ " + choice.For(myJob)));
            ApplyDialogueEffect(choice.Effect);
            GoToDialogueNode(choice.Next);
        }

        /// <summary>선택지 커서를 한 칸 옮긴다 (잠긴 줄은 건너뛴다). 커서가 선 줄은 금빛 테두리.</summary>
        private void MoveChoiceCursor(int step)
        {
            var view = dialogue;
            if (view == null || view.ChoiceRows.Count == 0)
                return;
            int n = view.ChoiceRows.Count;
            int at = view.ChoiceCursor < 0 ? (step > 0 ? -1 : n) : view.ChoiceCursor;
            for (int tries = 0; tries < n; tries++)
            {
                at = ((at + step) % n + n) % n;
                if (view.ChoiceActions[at].pick != null)
                    break;
            }
            if (view.ChoiceActions[at].pick == null)
                return;
            view.ChoiceCursor = at;
            for (int i = 0; i < n; i++)
            {
                bool on = i == at, locked = view.ChoiceActions[i].pick == null;
                view.ChoiceRows[i].color = locked ? Ui.Panel2 : on ? Color.Lerp(Ui.Ink, Ui.GoldDark, 0.45f) : Ui.Ink;
                view.ChoiceRows[i].rectTransform.localScale = Vector3.one * (on ? 1.02f : 1f);
            }
            Sound.Play("sfx_card_flip", "sfx_button", 0.25f);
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
            if (view.LogOpen)
            {
                ToggleDialogueLog();
                return;
            }
            if (view.Typing)
            {
                if (view.Typewriter != null)
                    StopCoroutine(view.Typewriter);
                var line = view.Node.Lines[Mathf.Clamp(view.Line, 0, view.Node.Lines.Count - 1)];
                FinishDialogueLine(view, line.For(myJob));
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

        private void ToggleDialogueAuto()
        {
            var view = dialogue;
            if (view == null) return;
            view.Auto = !view.Auto;
            if (view.Auto)
            {
                view.Skipping = false;
                SetControlOn(view.SkipButton, false);
            }
            SetControlOn(view.AutoButton, view.Auto);
            Toast(L.T(view.Auto ? "town.dialog.autoOn" : "town.dialog.autoOff"));
        }

        private void ToggleDialogueSkip()
        {
            var view = dialogue;
            if (view == null || view.ChoicesShown) return;
            view.Skipping = !view.Skipping;
            if (view.Skipping)
            {
                view.Auto = false;
                SetControlOn(view.AutoButton, false);
            }
            SetControlOn(view.SkipButton, view.Skipping);
        }

        /// <summary>지난 대사: 가운데 판에 최근 줄을 위에서 아래로. Tab·클릭으로 닫는다.</summary>
        private void ToggleDialogueLog()
        {
            var view = dialogue;
            if (view == null) return;
            if (view.Log != null)
            {
                Destroy(view.Log.gameObject);
                view.Log = null;
                view.LogOpen = false;
                return;
            }
            view.LogOpen = true;
            var plate = Ui.Plate(view.Root, "Log", 0.96f, 12, Ui.Ink, Ui.GoldDark);
            plate.rectTransform.At(0.5f, 0.5f, 0, 70, 980, 600);
            plate.AddShadow(0.7f, 10);
            Ui.MakeButton(plate, ToggleDialogueLog, hoverScale: 1f, sound: false);
            view.Log = plate.rectTransform;
            var title = Ui.Label(plate.transform, L.T("town.dialog.logTitle"), Ui.H3, Ui.Gold, TextAnchor.MiddleLeft, bold: true);
            title.rectTransform.TopLeft(28, 18, 400, 30);
            title.raycastTarget = false;
            var lines = view.History.Skip(Mathf.Max(0, view.History.Count - 9))
                .Select(h => $"<color=#F4D67B><b>{h.who}</b></color>  {h.text}");
            var body = Ui.Label(plate.transform, string.Join("\n", lines), Ui.Body, Ui.Text, TextAnchor.UpperLeft);
            body.rectTransform.Inset(28, 40, 28, 62);
            body.lineSpacing = 1.6f;
            body.raycastTarget = false;
            var hint = Ui.Label(plate.transform, L.T("town.dialog.logHint"), Ui.Caption, Ui.Dim, TextAnchor.LowerRight);
            hint.rectTransform.Inset(0, 12, 24, 0);
            hint.raycastTarget = false;
            StartCoroutine(Pop(plate.rectTransform));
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
            if (view.Choices != null)
                view.Choices.gameObject.SetActive(false);
            if (view.Log != null)
                view.Log.gameObject.SetActive(false);
            Sound.Play("sfx_card_flip", "sfx_card_play", 0.35f);
            var group = view.Root.gameObject.AddComponent<CanvasGroup>();
            var boxAt = view.Box.anchoredPosition;
            yield return Tween(0.16f, t =>
            {
                group.alpha = 1 - t;
                if (view.Box != null)
                    view.Box.anchoredPosition = boxAt + new Vector2(0, -30 * t);
            });
            if (view.Root != null)
                Destroy(view.Root.gameObject);
            if (dialogue == view)
                dialogue = null;
            SetTownHudQuiet(false);
            if (view.StartNode == "clerk.talk" && lobbyClerk != null)
                TalkToClerk();
            view.AfterClose?.Invoke();
        }

        private void UpdateDialogue(Keyboard keyboard, Gamepad pad)
        {
            var view = dialogue;
            if (view == null)
                return;
            float dt = Time.unscaledDeltaTime;
            // 밝기: 말하는 쪽은 제 색, 듣는 쪽은 어둡게
            float k = 1 - Mathf.Exp(-12 * dt);
            if (view.HeroArt != null)
            {
                view.HeroArt.color = Color.Lerp(view.HeroArt.color, view.HeroTarget, k);
                view.HeroStand.localScale = Vector3.Lerp(view.HeroStand.localScale, Vector3.one * (view.HeroTarget == Color.white ? 1f : 0.97f), k);
            }
            if (view.NpcArt != null && view.NpcStand != null)
            {
                view.NpcArt.color = Color.Lerp(view.NpcArt.color, view.NpcBaseColor * view.NpcTarget, k);
                view.NpcStand.localScale = Vector3.Lerp(view.NpcStand.localScale, Vector3.one * (view.NpcTarget == Color.white ? 1f : 0.97f), k);
            }
            if (view.Next != null && view.Next.gameObject.activeSelf)
                view.Next.anchoredPosition = new Vector2(-56, 50 + Mathf.Sin(Time.unscaledTime * 5f) * 4);
            if (view.Closing)
                return;

            // 자동·건너뛰기
            if (!view.Typing && !view.ChoicesShown && !view.LogOpen)
            {
                if (view.Skipping)
                {
                    view.SkipWait -= dt;
                    if (view.SkipWait <= 0) AdvanceDialogue();
                }
                else if (view.Auto)
                {
                    view.AutoWait -= dt;
                    if (view.AutoWait <= 0) AdvanceDialogue();
                }
            }

            if (keyboard == null)
                return;
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (view.LogOpen) ToggleDialogueLog();
                else CloseDialogue();
                return;
            }
            if (keyboard.tabKey.wasPressedThisFrame || (pad != null && pad.buttonNorth.wasPressedThisFrame))
            {
                ToggleDialogueLog();
                return;
            }
            if (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || (pad != null && pad.buttonSouth.wasPressedThisFrame))
                AdvanceDialogue();
            if (keyboard.aKey.wasPressedThisFrame && keyboard.ctrlKey.isPressed)
                ToggleDialogueAuto();
            if (view.ChoicesShown && !view.LogOpen)
            {
                // ↑↓(십자키·스틱)로 커서, Enter·E·A로 고르기. 선택지가 뜬 직후 0.25초는 넘긴 키가 그대로 고르지 않게 쉰다
                bool up = keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame || (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame));
                bool down = keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame || (pad != null && (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame));
                if (up || down)
                    MoveChoiceCursor(down ? 1 : -1);
                bool pick = keyboard.enterKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || (pad != null && pad.buttonSouth.wasPressedThisFrame);
                if (pick && view.ChoiceCursor >= 0 && Time.unscaledTime - view.ChoicesAt > 0.25f)
                {
                    PickDialogueChoice(view.ChoiceCursor);
                    return;
                }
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
