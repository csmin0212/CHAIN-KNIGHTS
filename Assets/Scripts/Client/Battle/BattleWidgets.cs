using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>카드 한 장 (앞면은 CardFace v2: 종류 메달 · COST · 얼굴 그림 · 속성 글자 · 큰 숫자 판).</summary>
    public static class CardWidget
    {
        public const float Width = CardFace.BaseWidth;
        public const float Height = CardFace.BaseHeight;

        /// <summary>손패 카드. 낼 수 없으면 「코스트 부족」 띠, 고르면 「선택 완료」 띠.</summary>
        public static RectTransform Build(Transform parent, CardInstance card, Job arthurJob, bool selected, bool usable, Action onClick)
        {
            var def = card.Card;
            var options = new CardFace.Options
            {
                Level = card.Level,
                ViewerJob = arthurJob,
                ShowLevel = false,
                // 리링크풍: 고른 카드는 띠 대신 하늘빛 후광과 순서 마름모(RebuildHand), 못 내는 카드는 어둡게 + 얇은 띠
                Selected = false,
                Strip = !selected && !usable ? L.T("widget.noCost") : null,
                StripColor = Kit.Night.WithAlpha(0.88f),
            };
            var root = CardFace.Build(parent, def, Width, Height, options);
            var body = root.Find("Body").GetComponent<Image>();
            // HoverLift는 카드 전체를 들고, MakeButton은 안쪽 면의 호버·누름을 맡는다.
            Ui.MakeButton(body, onClick);
            // 낼 수 없는 카드는 반투명 대신 어둡게 덮는다. 겹친 카드가 비쳐 보이지 않게.
            if (!usable && !selected)
            {
                var shade = Ui.Box(root, "Shade", Kit.Night.WithAlpha(0.55f), 10);
                shade.rectTransform.Fill();
                shade.raycastTarget = false;
                shade.transform.SetSiblingIndex(root.Find("Strip") != null ? root.Find("Strip").GetSiblingIndex() : root.childCount - 1);
            }
            return root;
        }

        /// <summary>공개 연출의 카드 앞면. 숫자 판 자리에 누가 냈는지 적는다. scale로 줄여 쓴다.</summary>
        public static RectTransform BuildReveal(Transform parent, CardDefinition def, string owner, bool awakened, float scale)
        {
            var options = new CardFace.Options { Owner = owner, ViewerJob = awakened ? def.Job : Job.None, ShowLevel = false };
            var root = CardFace.Build(parent, def, Width, Height, options);
            root.localScale = Vector3.one * scale;
            return root;
        }

        /// <summary>카드 일러스트 (창을 꽉 채우고 위를 맞춰 자른다). 창 크기를 알려 줘야 한다.</summary>
        public static void BuildArt(RectTransform window, CardDefinition def, float windowWidth, float windowHeight)
            => CardFace.Illustration(window, def, windowWidth, windowHeight);

        /// <summary>뒷면 (길드 문장이 찍힌 봉투). 공개 연출에서 뒤집기 전.</summary>
        public static RectTransform BuildBack(Transform parent, float width, float height)
        {
            var outer = Ui.Box(parent, "CardBack", Ui.Gold, 12);
            outer.rectTransform.sizeDelta = new Vector2(width, height);
            if (Art.TryApply(outer, "Cards/card_back", Color.white))
            {
                outer.preserveAspect = false;
                return outer.rectTransform;
            }
            var inner = Ui.Box(outer.transform, "Inner", Ui.Ink, 10);
            inner.rectTransform.Fill(inset: 3);
            var mark = Ui.Label(inner.transform, "◆", (int)(width * 0.3f), Ui.Gold, TextAnchor.MiddleCenter);
            mark.color = Ui.Gold.WithAlpha(0.6f);
            return outer.rectTransform;
        }
    }

    /// <summary>
    /// 파티 한 줄 (리링크풍, 목업 ①의 왼쪽): 상자 없이 마름모 반신 · 이름과 직업 · 얇은 초록 HP · 오른쪽 위 상태.
    /// 고르는 중이면 흐리게, 준비를 마치면 하늘색 「준비 ✓」, 내 줄은 하늘색 알약 「고르는 중」. 아군 대상이면 뒤에 하늘빛 띠.
    /// </summary>
    public sealed class PartyWidget
    {
        public const float Width = 396, Height = 84;

        public RectTransform Root;
        private Image highlight, badge, hpFill;
        private TextMeshProUGUI hpLabel, readyLabel, statusLabel;
        private GhostBar ghost;
        private RectTransform statusRow;
        private CanvasGroup group;
        private bool isPlayer;

        public static PartyWidget Build(Transform parent, Arthur arthur, bool isPlayer, Action onClick)
        {
            var w = new PartyWidget { isPlayer = isPlayer };
            w.Root = Ui.Rect(parent, arthur.Name);
            w.Root.sizeDelta = new Vector2(Width, Height);
            w.group = w.Root.gameObject.AddComponent<CanvasGroup>();

            // 아군 대상 표시: 줄 뒤에 왼쪽부터 사라지는 하늘빛
            w.highlight = Kit.Fade(w.Root, "Target", Kit.Sky, (0, 0.5f), (0.6f, 0.18f), (1, 0));
            w.highlight.rectTransform.Fill();
            var hit = Ui.Rect(w.Root, "Hit").gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.rectTransform.Fill();
            Ui.MakeButton(hit, onClick, null, 1f);

            var portrait = Kit.DiamondPortrait(w.Root, Art.Get($"Characters/arthur_bust_{Ui.JobKey(arthur.Job)}"), 50, isPlayer);
            portrait.At(0, 0.5f, 42, 0, 50, 50);

            string me = isPlayer ? $" · {L.T("battle.intent.me")}" : "";
            string hero = L.T("hero." + Ui.JobKey(arthur.Job)), jobName = CardText.JobName(arthur.Job);
            // 협력에서 사람이 맡은 자리는 이름이 플레이어 이름이다: 그 이름을 앞에, 영웅은 작게 (혼자 출격과 AI는 영웅 이름)
            bool person = !string.IsNullOrEmpty(arthur.Name) && arthur.Name != hero && arthur.Name != jobName && arthur.Name != L.F("battle.me", jobName);
            string text = person
                ? $"{arthur.Name} <size=70%><color=#B8C0CD>{hero}{me}</color></size>"
                : $"{hero} <size=70%><color=#B8C0CD>{jobName}{me}</color></size>";
            Kit.Fit(Kit.Label(w.Root, text, 21, Kit.Text), 15).rectTransform.TopLeft(86, 2, 230, 32);

            // 상태: 오른쪽 위 (내 줄은 하늘색 알약)
            w.badge = Ui.Rect(w.Root, "Badge").gameObject.AddComponent<Image>();
            w.badge.sprite = KitArt.Draw("hexpill", 128, 100, pen => pen.Fill(1f, 8, 0, 92, 0, 100, 50, 92, 100, 8, 100, 0, 50));
            w.badge.color = Ui.Hex("#7CC4E2");
            w.badge.raycastTarget = false;
            w.badge.rectTransform.TopRight(0, 8, 108, 22);
            w.readyLabel = Kit.Label(w.Root, "", 15, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain);
            w.readyLabel.rectTransform.TopRight(8, 8, 160, 22);

            // HP: 얇은 길 위 초록, 깎이면 흰 잔상이 따라 줄어든다
            var track = Ui.Rect(w.Root, "HpTrack").gameObject.AddComponent<Image>();
            track.color = Kit.Edge.WithAlpha(0.18f);
            track.raycastTarget = false;
            track.rectTransform.TopLeft(86, 38, Width - 86, 6);
            var ghostImage = Ui.Rect(track.transform, "Ghost").gameObject.AddComponent<Image>();
            ghostImage.color = Color.white.WithAlpha(0.75f);
            ghostImage.raycastTarget = false;
            w.hpFill = Ui.Rect(track.transform, "Fill").gameObject.AddComponent<Image>();
            w.hpFill.color = Kit.Hp;
            w.hpFill.raycastTarget = false;
            foreach (var bar in new[] { ghostImage.rectTransform, w.hpFill.rectTransform })
            {
                bar.anchorMin = Vector2.zero;
                bar.anchorMax = Vector2.one;
                bar.offsetMin = bar.offsetMax = Vector2.zero;
            }
            w.ghost = track.gameObject.AddComponent<GhostBar>();
            w.ghost.Fill = w.hpFill.rectTransform;
            w.ghost.Ghost = ghostImage.rectTransform;

            w.hpLabel = Kit.Label(w.Root, "", 17, Kit.Hp, look: Kit.Look.Shadow);
            w.hpLabel.rectTransform.TopLeft(86, 48, 200, 28);

            // 버프·디버프 아이콘 (그림이 없는 것은 글자로)
            w.statusRow = Ui.Rect(w.Root, "Status");
            w.statusRow.TopRight(176, 50, 140, 24);
            var row = w.statusRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleRight;
            row.spacing = 2;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            w.statusLabel = Kit.Label(w.Root, "", 14, Kit.Gold, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain);
            w.statusLabel.rectTransform.TopRight(176, 50, 140, 24);
            return w;
        }

        /// <summary>hp는 화면에 보여줄 값. 연출 중에는 실제 HP보다 늦게 따라간다.</summary>
        public void Refresh(Arthur arthur, int hp, bool submitted, bool planning, bool isAllyTarget)
        {
            float ratio = Mathf.Clamp01(hp / (float)arthur.MaxHp);
            ghost.Set(ratio);
            var color = ratio > 0.5f ? Kit.Hp : ratio > 0.25f ? Ui.Hex("#E9D27A") : Ui.Hex("#F3A79C");
            hpFill.color = color;
            hpLabel.color = color;
            hpLabel.text = $"{hp:N0} <size=72%><color=#C9EEC2>/ {arthur.MaxHp:N0}</color></size>";
            highlight.enabled = isAllyTarget && hp > 0;
            group.alpha = hp > 0 ? 1f : 0.55f;
            RefreshStatus(arthur);

            badge.enabled = false;
            if (hp <= 0)
            {
                readyLabel.text = L.T("widget.down");
                readyLabel.color = Ui.Hex("#F3A79C");
            }
            else if (planning && isPlayer && !submitted)
            {
                badge.enabled = true;
                readyLabel.text = L.T("widget.picking");
                readyLabel.color = Ui.Hex("#0F2638");
                readyLabel.alignment = TextAlignmentOptions.Center;
                readyLabel.rectTransform.TopRight(0, 8, 108, 22);
                return;
            }
            else if (planning)
            {
                readyLabel.text = submitted ? L.T("widget.ready") : L.T("widget.picking") + " …";
                readyLabel.color = submitted ? Kit.Cyan : Kit.Dim;
            }
            else
            {
                readyLabel.text = "";
            }
            readyLabel.alignment = TextAlignmentOptions.MidlineRight;
            readyLabel.rectTransform.TopRight(8, 8, 160, 22);
        }

        private void RefreshStatus(BattleUnit unit)
        {
            Ui.Clear(statusRow);
            var missing = new List<string>();
            foreach (var kind in unit.Statuses.Select(s => s.Kind).Distinct())
            {
                var icon = Ui.Icon(statusRow, StatusIconPath(kind), 22);
                if (icon == null)
                    missing.Add(StatusName(kind));
            }
            statusLabel.text = string.Join(" ", missing);
        }

        public static string StatusIconPath(EffectKind kind)
        {
            switch (kind)
            {
                case EffectKind.DamageUp: return "Icons/icon_status_atk_up";
                case EffectKind.DefenseUp: return "Icons/icon_status_def_up";
                case EffectKind.DamageDown: return "Icons/icon_status_atk_down";
                case EffectKind.DefenseDown: return "Icons/icon_status_def_down";
                case EffectKind.Poison: return "Icons/icon_status_poison";
                case EffectKind.HealOverTime: return "Icons/icon_status_regen";
                case EffectKind.HealBoost: return "Icons/icon_skill_heal";
                default: return "";
            }
        }

        public static string StatusName(EffectKind kind)
        {
            switch (kind)
            {
                case EffectKind.DamageUp: return L.T("status.atkUp");
                case EffectKind.DefenseUp: return L.T("status.defUp");
                case EffectKind.DamageDown: return L.T("status.atkDown");
                case EffectKind.DefenseDown: return L.T("status.defDown");
                case EffectKind.Poison: return L.T("status.poison");
                case EffectKind.HealOverTime: return L.T("status.regen");
                case EffectKind.HealBoost: return L.T("status.healUp");
                default: return kind.ToString();
            }
        }

        public static string StatusText(BattleUnit unit)
        {
            return string.Join(" ", unit.Statuses.Select(s => s.Kind).Distinct().Select(StatusName));
        }
    }

    /// <summary>
    /// HP 막대의 흰 잔상: 채움은 바로 줄고, 잔상은 잠깐 머물렀다가 따라 줄어든다 (리링크의 체력 막대).
    /// 늘어날 때(회복)는 둘 다 바로 늘어난다.
    /// </summary>
    public sealed class GhostBar : MonoBehaviour
    {
        public RectTransform Fill, Ghost;
        private float target = 1, ghost = 1, hold;

        public void Set(float ratio)
        {
            if (ratio < target)
                hold = 0.35f;
            target = ratio;
            if (ghost < target)
                ghost = target;
            Apply();
        }

        private void Update()
        {
            if (ghost <= target)
                return;
            if (hold > 0)
            {
                hold -= Time.unscaledDeltaTime;
                return;
            }
            ghost = Mathf.MoveTowards(ghost, target, Time.unscaledDeltaTime * 0.9f);
            Apply();
        }

        private void Apply()
        {
            if (Fill != null)
                Fill.anchorMax = new Vector2(target, 1);
            if (Ghost != null)
                Ghost.anchorMax = new Vector2(ghost, 1);
        }
    }

    /// <summary>적 이름과 HP를 그림의 어느 쪽에 둘지. 본체에 붙은 부위는 옆으로 빼서 본체와 겹치지 않게 한다.</summary>
    public enum LabelSide
    {
        Above,
        Left,
        Right,
    }

    /// <summary>
    /// 적의 본체 또는 부위 하나 (리링크풍). 이름 · 속성 아이콘 · 얇은 붉은 HP(흰 잔상) · 수치, 고르면 하늘색 조준 귀퉁이.
    /// 행동 예고는 비스듬한 어두운 띠에 주황 숫자 (전체 공격 · 강화는 붉은 띠). 누르면 대상으로 고른다.
    /// </summary>
    public sealed class PieceWidget
    {
        public RectTransform Root;
        /// <summary>누르는 영역이자 흔들기·튕기기 연출의 대상.</summary>
        public RectTransform Shape;
        /// <summary>그림 (맞으면 붉게 물든다). 그림이 없으면 Shape의 도형.</summary>
        public Image ArtImage;
        public Color ArtTint;
        public Image Glow;
        public Transform Tokens;
        private GhostBar ghost;
        private TextMeshProUGUI hpLabel, nameLabel;
        private RectTransform bar, reticle;

        /// <summary>HP가 0일 때 보여줄 말. 부위는 "파괴됨", 본체는 "쓰러짐".</summary>
        public string DestroyedText = L.T("widget.destroyed");

        /// <summary>예고 빛 그림(fx_part_warning)을 쓰는지. 그림이면 발밑 고리, 아니면 뒤쪽 빛 상자.</summary>
        public bool GlowIsArt { get; private set; }

        /// <param name="flipArt">그림을 좌우로 뒤집는다 (부위를 본체 방향에 맞출 때).</param>
        /// <param name="side">이름과 HP를 둘 자리.</param>
        /// <param name="tokensAt">예고 띠 높이 (그림 높이 대비 0~1).</param>
        /// <param name="element">이름 앞 속성 아이콘 (없으면 생략).</param>
        public static PieceWidget Build(Transform parent, string name, Color color, string artPath, Color artTint, float w, float h, Action onClick,
            bool flipArt = false, LabelSide side = LabelSide.Above, float tokensAt = 0.5f, Element? element = null)
        {
            var piece = new PieceWidget();
            piece.Root = Ui.Rect(parent, name);
            piece.Root.sizeDelta = new Vector2(w, h + 70);

            piece.Glow = Ui.Rect(piece.Root, "Glow").gameObject.AddComponent<Image>();
            piece.Glow.raycastTarget = false;
            if (Art.TryApply(piece.Glow, "Effects/fx_part_warning", Color.clear))
            {
                piece.GlowIsArt = true;
                piece.Glow.preserveAspect = false;
                // 땅에 선 본체는 발밑 고리, 몸에 붙은 부위는 부위 한가운데를 두르는 고리
                if (side == LabelSide.Above)
                    piece.Glow.rectTransform.At(0.5f, 0, 0, h * 0.12f, w + 90, (w + 90) * 0.34f);
                else
                    piece.Glow.rectTransform.At(0.5f, 0, 0, h / 2, w + 40, (w + 40) * 0.5f);
            }
            else
            {
                piece.Glow.sprite = KitArt.Glow;
                piece.Glow.color = Color.clear;
                piece.Glow.rectTransform.At(0.5f, 0, 0, h / 2, w + 120, h + 120);
            }

            var shape = Ui.Box(piece.Root, "Shape", color, Mathf.RoundToInt(Mathf.Min(w, h) * 0.35f));
            piece.Shape = shape.rectTransform;
            piece.Shape.At(0.5f, 0, 0, h / 2, w, h);
            var sprite = Art.Get(artPath);
            if (sprite != null)
            {
                // 그림은 자식에 따로 둔다: 뒤집기와 붉게 물들기가 누르는 영역(Shape)과 섞이지 않게.
                shape.color = Color.clear;
                piece.ArtImage = Ui.Rect(shape.transform, "Art").gameObject.AddComponent<Image>();
                piece.ArtImage.sprite = sprite;
                piece.ArtImage.preserveAspect = true;
                piece.ArtImage.raycastTarget = false;
                piece.ArtImage.rectTransform.Fill();
                if (flipArt)
                    piece.ArtImage.rectTransform.localScale = new Vector3(-1, 1, 1);
                piece.ArtTint = artTint;
            }
            else
            {
                piece.ArtImage = shape;
                piece.ArtTint = color;
            }
            piece.ArtImage.color = piece.ArtTint;
            // 적 그림은 맞을 때 흔들리고 밀리므로 버튼 크기 반응은 끈다.
            Ui.MakeButton(shape, onClick, null, 1f);

            // 조준: 그림 네 귀퉁이에 하늘색 꺾쇠 (규칙 VIII)
            piece.reticle = Ui.Rect(piece.Root, "Reticle");
            piece.reticle.At(0.5f, 0, 0, h / 2, w + 24, h + 16);
            for (int i = 0; i < 4; i++)
            {
                var corner = Ui.Rect(piece.reticle, "Corner");
                corner.anchorMin = corner.anchorMax = new Vector2(i % 2, i / 2);
                corner.pivot = new Vector2(i % 2, i / 2);
                corner.sizeDelta = new Vector2(34, 34);
                corner.anchoredPosition = Vector2.zero;
                foreach (bool horizontal in new[] { true, false })
                {
                    var stroke = Ui.Rect(corner, "Stroke").gameObject.AddComponent<Image>();
                    stroke.color = Kit.Cyan;
                    stroke.raycastTarget = false;
                    var r = stroke.rectTransform;
                    r.anchorMin = r.anchorMax = new Vector2(i % 2, i / 2);
                    r.pivot = new Vector2(i % 2, i / 2);
                    r.sizeDelta = horizontal ? new Vector2(34, 4) : new Vector2(4, 34);
                    r.anchoredPosition = Vector2.zero;
                }
            }
            piece.reticle.gameObject.AddComponent<Breath>();

            // 이름표: 상자 없이 속성 아이콘 + 이름, 그 아래 얇은 붉은 막대와 수치
            bool beside = side != LabelSide.Above;
            float x = side == LabelSide.Left ? -(w / 2 + 100) : side == LabelSide.Right ? w / 2 + 100 : 0;
            float top = beside ? h / 2 + 30 : h + 56;
            float plateWidth = beside ? 190 : Mathf.Clamp(w, 220, 260);
            piece.nameLabel = Kit.Label(piece.Root, name, beside ? 19 : 21, Kit.Text, TextAlignmentOptions.Center);
            piece.nameLabel.rectTransform.At(0.5f, 0, x, top, plateWidth + 60, 30);
            if (element.HasValue)
            {
                var mark = Ui.Icon(piece.nameLabel.transform, $"Icons/icon_element_{Ui.ElementKey(element.Value)}", 36);
                if (mark != null)
                {
                    float width = Kit.Width(piece.nameLabel);
                    mark.rectTransform.At(0.5f, 0.5f, -width / 2 - 24, 0, 36, 36);
                }
            }
            piece.bar = Ui.Rect(piece.Root, "Bar");
            piece.bar.At(0.5f, 0, x, top - 20, plateWidth - 24, 7);
            var track = piece.bar.gameObject.AddComponent<Image>();
            track.color = Color.black.WithAlpha(0.55f);
            track.raycastTarget = false;
            var edge = Ui.Rect(piece.bar, "Edge").gameObject.AddComponent<Image>();
            edge.sprite = KitArt.Outline(Mathf.RoundToInt(plateWidth - 24) + 2, 9, 0.5f, 1);
            edge.color = Color.white.WithAlpha(0.2f);
            edge.raycastTarget = false;
            edge.rectTransform.Fill(inset: -1);
            var ghostImage = Ui.Rect(piece.bar, "Ghost").gameObject.AddComponent<Image>();
            ghostImage.color = Color.white.WithAlpha(0.85f);
            ghostImage.raycastTarget = false;
            var fill = Ui.Rect(piece.bar, "Fill").gameObject.AddComponent<Image>();
            fill.sprite = KitArt.Fade((0, 1), (1, 1));
            fill.color = Ui.Hex("#E2735A");
            fill.raycastTarget = false;
            foreach (var r in new[] { ghostImage.rectTransform, fill.rectTransform })
            {
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = r.offsetMax = Vector2.zero;
            }
            piece.ghost = piece.bar.gameObject.AddComponent<GhostBar>();
            piece.ghost.Fill = fill.rectTransform;
            piece.ghost.Ghost = ghostImage.rectTransform;
            piece.hpLabel = Kit.Label(piece.Root, "", 15, Kit.Dim, TextAlignmentOptions.Center, look: Kit.Look.Shadow);
            piece.hpLabel.rectTransform.At(0.5f, 0, x, top - 38, 300, 22);

            var tokens = Ui.Rect(piece.Root, "Tokens");
            tokens.At(0.5f, 0, 0, h * tokensAt, 330, 10);
            var layout = tokens.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 8;
            layout.childControlHeight = false;
            layout.childControlWidth = false;
            piece.Tokens = tokens;
            return piece;
        }

        public void Refresh(int hp, int maxHp, string status, bool destroyed, bool isTarget)
        {
            ghost.Set(Mathf.Clamp01(hp / (float)maxHp));
            hpLabel.text = destroyed ? DestroyedText : $"{hp:N0} / {maxHp:N0}" + (status.Length > 0 ? $"  <color=#E9C97F>{status}</color>" : "");
            reticle.gameObject.SetActive(isTarget && !destroyed);
            var group = Root.GetComponent<CanvasGroup>();
            if (group == null)
                group = Root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = destroyed ? 0.35f : 1f;
        }

        /// <summary>
        /// 예고 띠: 비스듬한 어두운 띠에 위 주황 실선, 숫자는 주황. 전체 공격 · 강화(strong)는 붉은 띠에 흰 글씨.
        /// </summary>
        public void AddToken(string text, bool strong)
        {
            var tag = Ui.Rect(Tokens, "Tag").gameObject.AddComponent<Image>();
            tag.sprite = KitArt.Draw("intent", 128, 100, pen => pen.Fill(1f, 7, 0, 100, 0, 93, 100, 0, 100));
            tag.color = strong ? Ui.Hex("#A01E1A").WithAlpha(0.94f) : Kit.Night.WithAlpha(0.92f);
            tag.raycastTarget = false;
            string rich = System.Text.RegularExpressions.Regex.Replace(text, @"\d[\d,]*", m => strong ? $"<color=#FFD2A8><b>{m.Value}</b></color>" : $"<color=#F5B863><b>{m.Value}</b></color>");
            var label = Kit.Label(tag.transform, rich, 17, Kit.Text, TextAlignmentOptions.Center);
            float width = Kit.Width(label) + 46;
            tag.rectTransform.sizeDelta = new Vector2(width, 34);
            label.rectTransform.Fill();
            var line = Kit.Fade(tag.transform, "Top", strong ? Ui.Hex("#FFBEAA") : Kit.Atk, (0, 0.8f), (1, 0.15f));
            line.rectTransform.TopLeft(4, 0, width - 8, 1);
        }

        public void ClearTokens() => Ui.Clear(Tokens);

        /// <summary>이름 · HP를 숨긴다 (보스 막대가 위에 따로 있을 때).</summary>
        public void HideLabels()
        {
            nameLabel.gameObject.SetActive(false);
            bar.gameObject.SetActive(false);
            hpLabel.gameObject.SetActive(false);
        }

        /// <summary>
        /// 이름, HP, 조준, 예고 띠를 위쪽 층으로 옮긴다.
        /// 부위 그림이 본체 뒤에 깔려도(날개) 글씨는 본체에 가리지 않는다.
        /// </summary>
        public void LiftLabels(Transform layer)
        {
            foreach (var rect in new[] { nameLabel.rectTransform, bar, hpLabel.rectTransform, reticle, (RectTransform)Tokens })
                rect.SetParent(layer, true);
        }
    }

    /// <summary>조준 꺾쇠가 천천히 숨 쉬듯 커졌다 작아진다.</summary>
    public sealed class Breath : MonoBehaviour
    {
        private void Update() => transform.localScale = Vector3.one * (1 + 0.035f * Mathf.Sin(Time.unscaledTime * 4f));
    }

    /// <summary>위아래로 천천히 까딱인다 (대상 표시 화살표).</summary>
    public sealed class Bob : MonoBehaviour
    {
        private RectTransform rect;
        private Vector2 home;

        private void Start()
        {
            rect = (RectTransform)transform;
            home = rect.anchoredPosition;
        }

        private void Update()
        {
            if (rect != null)
                rect.anchoredPosition = home + new Vector2(0, 4 * Mathf.Sin(Time.time * 5f));
        }
    }

    /// <summary>손패 카드에 마우스를 올리면 살짝 들려서 똑바로 선다 (슬레이 더 스파이어 손패처럼).</summary>
    public sealed class HoverLift : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>끌어다 놓았을 때 (놓은 화면 좌표). null이면 끌 수 없다.</summary>
        public Action<Vector2> Dropped;
        private bool dragging;
        /// <summary>지금 손패 카드를 끄는 중인지 (끄는 사이에 손패를 다시 그리면 잡은 카드가 사라진다).</summary>
        public static bool AnyDragging;
        private Vector2 dragOffset;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (Dropped == null || eventData.button != PointerEventData.InputButton.Left)
                return;
            dragging = true;
            AnyDragging = true;
            // 끌다 놓은 것이 클릭으로도 잡혀 카드가 두 번 토글되지 않게
            eventData.eligibleForClick = false;
            transform.SetAsLastSibling();
            var parent = (RectTransform)transform.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out var local);
            dragOffset = ((RectTransform)transform).anchoredPosition - local;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging)
                return;
            var parent = (RectTransform)transform.parent;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out var local))
                ((RectTransform)transform).anchoredPosition = local + dragOffset;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging)
                return;
            dragging = false;
            AnyDragging = false;
            Reorder(transform.parent);
            Dropped?.Invoke(eventData.position);
        }

        /// <summary>손패 순서를 다시 맞춘다: 고르지 않은 카드는 원래 순서대로, 고른 카드는 그 위에.</summary>
        public static void Reorder(Transform hand)
        {
            if (hand == null)
                return;
            var lifts = hand.GetComponentsInChildren<HoverLift>().Where(l => l.transform.parent == hand)
                .OrderBy(l => l.onTop ? 1 : 0).ThenBy(l => l.baseSibling).ToList();
            foreach (var lift in lifts)
                lift.transform.SetAsLastSibling();
        }
        /// <summary>오른쪽 버튼으로 눌렀을 때 (카드 상세 보기).</summary>
        public Action RightClicked;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right)
                RightClicked?.Invoke();
        }

        private Vector2 basePosition;
        private float baseRotation;
        private int baseSibling;
        private bool onTop;

        public bool KeepOnTop => onTop;
        /// <summary>마우스가 올라오거나(true) 떠날 때(false) 알린다 (효과 설명 띄우기).</summary>
        public Action<bool> Hovered;
        private bool hover;
        private RectTransform rect;

        /// <summary>onTop이면 (고른 카드) 이웃 카드에 가려지지 않게 늘 맨 위에 둔다.</summary>
        public void Place(Vector2 position, float rotation, int sibling, bool keepOnTop = false)
        {
            rect = (RectTransform)transform;
            basePosition = position;
            baseRotation = rotation;
            baseSibling = sibling;
            onTop = keepOnTop;
            rect.anchoredPosition = position;
            rect.localEulerAngles = new Vector3(0, 0, rotation);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            transform.SetAsLastSibling();
            Hovered?.Invoke(true);
        }

        private void OnDestroy()
        {
            if (dragging)
                AnyDragging = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            Hovered?.Invoke(false);
            // 다른 것(고른 카드 등)이 맨 위로 옮겨진 뒤라 원래 번호로 돌리면 엉뚱한 자리에 끼어 가려질 수 있었다: 손패 전체를 다시 맞춘다
            if (!dragging)
                Reorder(transform.parent);
        }

        private void Update()
        {
            if (rect == null || dragging)
                return;
            float k = 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime);
            var position = hover ? basePosition + new Vector2(0, 34) : basePosition;
            rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, position, k);
            float rotation = Mathf.LerpAngle(rect.localEulerAngles.z, hover ? 0 : baseRotation, k);
            rect.localEulerAngles = new Vector3(0, 0, rotation);
            rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * (hover ? 1.08f : 1f), k);
        }
    }
}
