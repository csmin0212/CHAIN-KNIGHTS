using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 출격 준비 리링크풍. Docs/UI_목업_리링크.html ②(네 사람의 덱)를 1.2배로 옮기고, 수주한 의뢰 한 줄과 출격 띠를 얹었다.
    /// 네 사람 카드 중 하나를 고르면 내가 맡는 사람(PLAYER)이 되고 나머지는 AI 동료가 된다.
    /// </summary>
    public static class SetupScreen
    {
        public sealed class Actions
        {
            /// <summary>내가 맡을 사람을 바꿨다 (저장은 부른 쪽).</summary>
            public Action<Job> Pick;
            public Action Go;
            public Action EditDeck;
            public Action ChangeQuest;
            public Action Back;
            public Func<bool> Blocked;
        }

        private const float CardsTop = 222, CardsBottom = 120, Gap = 26, Left = 72;

        public static void Build(Transform layer, PlayerProfile profile, QuestDef quest, Job mine, MonoBehaviour host, Actions actions)
        {
            // 흐린 배경: 수주한 의뢰의 일러스트, 없으면 길드 접수대
            Kit.Blurred(layer, QuestArt.Get(quest) ?? Art.Get("Backgrounds/bg_guild_desk") ?? Art.Get("Backgrounds/bg_title"), 0.55f);
            Kit.TitleBlock(layer, L.T("battle.quest.title"), L.T("battle.quest.subtitle"));
            string problem = DeckRules.ValidateAll(profile);
            GoBand(layer, L.T("battle.go"), problem, actions.Go);
            QuestLine(layer, quest, L.T("setup.accepted"));

            var row = Ui.Rect(layer, "Party");
            row.Fill();
            var picker = row.gameObject.AddComponent<SetupPicker>();
            picker.Blocked = actions.Blocked;
            picker.OnPick = job => actions.Pick?.Invoke(job);
            picker.OnOpen = actions.EditDeck;
            float w = (1920 - Left * 2 - Gap * 3) / 4, h = 1080 - CardsTop - CardsBottom;
            var jobs = PlayerProfile.Jobs;
            for (int i = 0; i < jobs.Length; i++)
            {
                var card = SetupCard.Create(row, profile, jobs[i], w, h);
                ((RectTransform)card.transform).TopLeft(Left + i * (w + Gap), CardsTop, w, h);
                picker.Add(card);
                host.StartCoroutine(Appear((RectTransform)card.transform, 0.05f + 0.06f * i));
            }
            picker.Select(Array.IndexOf(jobs, mine), notify: false);

            Kit.KeyActions(layer, actions.Blocked,
                new Kit.KeyAction { Cap = "←→", Label = L.T("setup.keyPick") },
                new Kit.KeyAction { Cap = "E", Label = L.T("setup.keyDeck"), Key = Key.E, Run = actions.EditDeck },
                new Kit.KeyAction { Cap = "Q", Label = L.T("setup.change"), Key = Key.Q, Run = actions.ChangeQuest },
                new Kit.KeyAction { Cap = "Esc", Label = L.T("setup.keyBack"), Key = Key.Escape, Run = actions.Back },
                new Kit.KeyAction { Cap = "Enter", Label = L.T("battle.go"), Key = Key.Enter, Primary = problem == null, Run = actions.Go });
        }

        /// <summary>
        /// 오른쪽 위 출격 띠 (규칙 VIII: 붉은 밀랍색은 결정 버튼에만). 못 누르는 이유가 있으면 흐리게 하고 이유를 아래에 적는다.
        /// 파티 모집의 「출발」도 같은 띠를 쓴다.
        /// </summary>
        internal static void GoBand(Transform layer, string text, string problem, Action go)
        {
            const int w = 420, h = 74;
            var band = Ui.Rect(layer, "GoBand").gameObject.AddComponent<Image>();
            band.sprite = KitArt.Chevron(w, h, 30, (0, 0.85f), (1, 1));
            band.color = problem == null ? Kit.Wax : Ui.Hex("#4A3433");
            band.rectTransform.TopRight(0, 31, w, h);
            var top = Kit.Fade(band.transform, "Top", Color.white, (0, 0.6f), (1, 0.2f));
            top.rectTransform.TopLeft(30, 0, w - 30, 1);
            var label = Kit.Label(band.transform, text, 36, Color.white, TextAlignmentOptions.MidlineLeft, Kit.Face.Bold);
            label.rectTransform.TopLeft(80, 0, 200, h);
            // 오른쪽 장식 글자 GO는 본문이 이미 GO(영어)면 겹치므로 뺀다
            if (!string.Equals(label.text.Trim(), "GO", StringComparison.OrdinalIgnoreCase))
            {
                var mark = Kit.Label(band.transform, "GO", 22, Color.white.WithAlpha(0.75f), TextAlignmentOptions.MidlineRight, Kit.Face.Title, Kit.Look.Plain, spacing: 30);
                mark.rectTransform.TopRight(72, 0, 140, h);
            }
            var press = band.gameObject.AddComponent<KitPress>();
            press.Run = go;
            press.Label = label;
            if (problem != null)
            {
                var note = Kit.Label(layer, problem, 20, Ui.Hex("#F3A79C"), TextAlignmentOptions.MidlineRight);
                note.rectTransform.TopRight(72, 112, 800, 28);
            }
        }

        /// <summary>제목 실선 아래 의뢰 한 줄: ◆ 머리말 이름 · 무리 수 · 보수. 파티 모집도 같은 줄을 쓴다.</summary>
        internal static void QuestLine(Transform layer, QuestDef quest, string kicker, float width = 1600)
        {
            var r = quest.Reward;
            var parts = new List<string>();
            if (r.Gold > 0) parts.Add(L.F("battle.reward.gold", r.Gold));
            if (r.Materials > 0) parts.Add(L.F("battle.reward.materials", r.Materials));
            if (r.Tokens > 0) parts.Add(L.F("battle.reward.tokens", r.Tokens));
            if (r.Renown > 0) parts.Add(L.F("battle.reward.renown", r.Renown));
            string text = $"<color=#E9C97F>◆</color>  <color=#B8C0CD><size=80%>{kicker}</size></color>   {quest.Name}"
                + $"     <color=#B8C0CD><size=80%>{L.F("setup.waves", quest.Waves().Count)}  ·  </size></color><color=#E9C97F><size=80%>{string.Join(" · ", parts)}</size></color>";
            Kit.Fit(Kit.Label(layer, text, 26, Kit.Text), 18).rectTransform.TopLeft(180, 158, width, 44);
        }

        private static IEnumerator Appear(RectTransform rect, float delay)
        {
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            var end = rect.anchoredPosition;
            rect.anchoredPosition = end + new Vector2(0, -40);
            yield return new WaitForSecondsRealtime(delay);
            yield return Anim.Tween(0.32f, t =>
            {
                if (rect == null)
                    return;
                float k = Anim.Ease(t);
                group.alpha = k;
                rect.anchoredPosition = end + new Vector2(0, -40 * (1 - k));
            });
        }
    }

    /// <summary>네 사람 카드 묶음: 하나가 늘 골라져 있고 ←→·클릭으로 바꾼다. 고른 카드를 두 번 누르면 덱 편성.</summary>
    public sealed class SetupPicker : MonoBehaviour
    {
        internal Func<bool> Blocked;
        internal Action<Job> OnPick;
        internal Action OnOpen;
        private readonly List<SetupCard> cards = new List<SetupCard>();
        private int index = -1;

        internal void Add(SetupCard card)
        {
            card.Picker = this;
            card.Index = cards.Count;
            cards.Add(card);
        }

        internal void Select(int next, bool notify)
        {
            if (next < 0 || next >= cards.Count)
                return;
            if (next == index)
            {
                if (notify)
                    OnOpen?.Invoke();
                return;
            }
            if (index >= 0)
                cards[index].SetSelected(false);
            index = next;
            cards[index].SetSelected(true);
            if (notify)
            {
                Sound.Play("sfx_card_flip", "sfx_button", 0.4f);
                OnPick?.Invoke(cards[index].Job);
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || Blocked != null && Blocked())
                return;
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                SelectWithoutOpening((index - 1 + cards.Count) % cards.Count);
            else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                SelectWithoutOpening((index + 1) % cards.Count);
        }

        private void SelectWithoutOpening(int next)
        {
            if (next != index)
                Select(next, notify: true);
        }
    }

    /// <summary>
    /// 출격 준비의 한 사람 카드 (목업 .pcard). 위 이름 줄, 전신, 아래 Lv · HP · 방어 · 덱 · 코스트 · 주속성.
    /// 고르면 하늘색으로 차고 PLAYER 표가 붙고 웃는 얼굴이 된다.
    /// </summary>
    public sealed class SetupCard : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        internal SetupPicker Picker;
        internal int Index;
        internal Job Job;
        private Image skyFill, edge, glow, figure;
        private CanvasGroup tag;
        private TextMeshProUGUI role;
        private Sprite plain, smile;
        // 고름(0~1)과 마우스 올림(0~1)을 따로 움직인다: PLAYER 표는 고름에만 따른다
        private float selected, target, lit, hover;

        public static SetupCard Create(Transform parent, PlayerProfile profile, Job job, float w, float h)
        {
            var root = Ui.Rect(parent, "Card:" + job);
            root.sizeDelta = new Vector2(w, h);
            var card = root.gameObject.AddComponent<SetupCard>();
            card.Job = job;
            string key = Ui.JobKey(job);
            var deck = profile.BattleDeck(job);

            card.glow = Ui.Rect(root, "Glow").gameObject.AddComponent<Image>();
            card.glow.sprite = KitArt.Glow;
            card.glow.raycastTarget = false;
            card.glow.rectTransform.Fill();
            card.glow.rectTransform.offsetMin = new Vector2(-70, -70);
            card.glow.rectTransform.offsetMax = new Vector2(70, 70);

            var window = Ui.Rect(root, "Window").gameObject.AddComponent<Image>();
            window.color = Ui.Hex("#0C1424").WithAlpha(0.85f);
            window.rectTransform.Fill();
            window.gameObject.AddComponent<RectMask2D>();
            var navy = Kit.FadeUp(window.transform, "Navy", Ui.Hex("#1E2C46"), (0, 0), (1, 0.6f));
            navy.rectTransform.Fill();
            card.skyFill = Kit.FadeUp(window.transform, "Sky", Kit.Sky, (0, 0), (0.55f, 0.55f), (1, 0.85f));
            card.skyFill.rectTransform.Fill();

            card.plain = Art.Get($"Characters/arthur_full_{key}");
            card.smile = Art.Get($"Characters/arthur_full_{key}_smile") ?? card.plain;
            if (card.plain != null)
            {
                card.figure = Ui.Rect(window.transform, "Figure").gameObject.AddComponent<Image>();
                card.figure.sprite = card.plain;
                card.figure.raycastTarget = false;
                float fh = 768, fw = fh * card.plain.rect.width / card.plain.rect.height;
                var fr = card.figure.rectTransform;
                fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 1);
                fr.pivot = new Vector2(0.5f, 1);
                fr.anchoredPosition = new Vector2(0, -48);
                fr.sizeDelta = new Vector2(fw, fh);
            }

            // 위 이름 줄
            var bar = Kit.Fade(window.transform, "Bar", Kit.Night, (0, 0.55f), (1, 0.55f));
            bar.rectTransform.TopLeft(0, 0, w, 55);
            Kit.Fade(window.transform, "BarRule", Color.white.WithAlpha(0.3f), (0, 1), (1, 1)).rectTransform.TopLeft(0, 55, w, 1);
            Kit.Label(window.transform, L.T("hero." + key), 26, Kit.Text).rectTransform.TopLeft(19, 0, w - 40, 55);
            card.role = Kit.Label(window.transform, "", 18, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain);
            card.role.rectTransform.TopRight(19, 0, 220, 55);

            Foot(window.transform, job, deck, w, 0);

            card.edge = Ui.Rect(root, "Edge").gameObject.AddComponent<Image>();
            card.edge.sprite = KitArt.Outline(Mathf.RoundToInt(w), Mathf.RoundToInt(h), 1, 2);
            card.edge.raycastTarget = false;
            card.edge.rectTransform.Fill();

            // PLAYER 표 (목업 .player): 위 가운데 금색 알약
            var tagRect = Ui.Rect(root, "PlayerTag");
            tagRect.anchorMin = tagRect.anchorMax = new Vector2(0.5f, 1);
            tagRect.pivot = new Vector2(0.5f, 0.5f);
            tagRect.anchoredPosition = new Vector2(0, 0);
            tagRect.sizeDelta = new Vector2(150, 24);
            var pill = tagRect.gameObject.AddComponent<Image>();
            pill.sprite = KitArt.Draw("hexpill", 128, 100, pen => pen.Fill(1f, 8, 0, 92, 0, 100, 50, 92, 100, 8, 100, 0, 50));
            pill.color = Ui.Hex("#E9C47A");
            pill.raycastTarget = false;
            Kit.Label(tagRect, "PLAYER", 16, Kit.Ink, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain, spacing: 25).rectTransform.Fill();
            card.tag = tagRect.gameObject.AddComponent<CanvasGroup>();

            card.SetSelected(false);
            card.Apply();
            return card;
        }

        /// <summary>
        /// 카드 아래 정보: Lv · HP · 방어 · 덱 · 코스트 · 주속성. 덱은 남의 것일 수도 있다 (파티 모집의 다른 자리).
        /// lift만큼 위로 올린다 (아래에 준비 띠를 깔 때).
        /// </summary>
        internal static void Foot(Transform window, Job job, IReadOnlyList<DeckCard> deck, float w, float lift)
        {
            var defs = deck.Select(c => CardCatalog.Get(c.CardId)).ToList();
            var foot = Kit.FadeUp(window, "Foot", Kit.Night, (0, 0.94f), (0.72f, 0.94f), (1, 0));
            foot.rectTransform.Fill(0, 0, 1, 0);
            foot.rectTransform.offsetMax = new Vector2(0, 280 + lift);
            int level = deck.Count > 0 ? Mathf.RoundToInt((float)deck.Average(c => c.Level)) : 1;

            var lv = Kit.Label(window, $"<size=19><color=#B8C0CD>Lv</color></size> {level}", 62, Color.white, face: Kit.Face.Title);
            lv.rectTransform.BottomLeft(22, 166 + lift, w - 44, 70);
            Kit.Fade(window, "StatRule", Color.white.WithAlpha(0.25f), (0, 1), (1, 1)).rectTransform.BottomLeft(22, 160 + lift, w - 44, 1);

            int hp = ArthurStats.MaxHp(job, deck), defense = ArthurStats.Defense(job, deck);
            float cost = defs.Count > 0 ? (float)defs.Average(d => d.Cost) : 0;
            bool full = deck.Count == BattleRules.DeckSize;
            string K(string k) => $"<size=17><color=#B8C0CD>{k}</color></size>  ";
            var stats = new[]
            {
                K("HP") + $"<color=#9BE38F>{hp:N0}</color>",
                K(L.T("desk.def")) + $"<color=#F5B863>{defense:N0}</color>",
                K(L.T("setup.deck")) + (full ? $"{deck.Count} / {BattleRules.DeckSize}" : $"<color=#E2735A>{deck.Count} / {BattleRules.DeckSize}</color>"),
                K(L.T("setup.cost")) + $"{cost:0.0}",
            };
            float half = (w - 44) / 2;
            for (int i = 0; i < stats.Length; i++)
                Kit.Label(window, stats[i], 23, Kit.Text).rectTransform.BottomLeft(22 + (i % 2) * half, 118 - (i / 2) * 36 + lift, half, 34);

            // 주속성: 덱에 많은 속성 두 개
            var top = defs.GroupBy(d => d.Element).OrderByDescending(g => g.Count()).Take(2).ToList();
            var els = Kit.Label(window, L.T("setup.element"), 17, Kit.Dim, look: Kit.Look.Plain);
            els.rectTransform.BottomLeft(22, 22 + lift, 90, 32);
            float x = 22 + Kit.Width(els) + 10;
            foreach (var g in top)
            {
                var icon = Ui.Icon(window, $"Icons/icon_element_{Ui.ElementKey(g.Key)}", 29);
                if (icon == null)
                    continue;
                icon.rectTransform.BottomLeft(x, 24 + lift, 29, 29);
                x += 33;
            }
            Kit.Label(window, string.Join(" · ", top.Select(g => $"{CardText.ElementName(g.Key)} {g.Count()}")), 17, Kit.Dim, look: Kit.Look.Plain)
                .rectTransform.BottomLeft(x + 6, 22 + lift, w - x - 28, 32);
        }

        internal void SetSelected(bool on)
        {
            target = on ? 1 : 0;
            if (figure != null)
                figure.sprite = on ? smile : plain;
            role.text = L.T(on ? "battle.party.mine" : "battle.party.ai");
            role.color = on ? Color.white : Kit.Dim;
        }

        public void OnPointerClick(PointerEventData eventData) => Picker.Select(Index, notify: true);

        public void OnPointerEnter(PointerEventData eventData) => hover = 1;

        public void OnPointerExit(PointerEventData eventData) => hover = 0;

        private void Update()
        {
            float step = Time.unscaledDeltaTime / 0.15f;
            float goal = Mathf.Max(target, hover * 0.25f);
            if (Mathf.Approximately(selected, target) && Mathf.Approximately(lit, goal))
                return;
            selected = Mathf.MoveTowards(selected, target, step);
            lit = Mathf.MoveTowards(lit, goal, step);
            Apply();
        }

        private void Apply()
        {
            float k = Anim.Ease(lit);
            skyFill.color = Kit.Sky.WithAlpha(k);
            edge.color = Color.Lerp(Color.white.WithAlpha(0.35f), Ui.Hex("#DFF6FF"), k);
            glow.color = Kit.Cyan.WithAlpha(0.45f * Anim.Ease(selected));
            tag.alpha = Mathf.Clamp01(Anim.Ease(selected) * 2 - 1);
        }
    }
}
