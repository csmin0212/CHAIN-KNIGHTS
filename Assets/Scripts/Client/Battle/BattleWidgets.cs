using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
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
                Selected = selected,
                ShowLevel = false,
                Strip = selected ? L.T("widget.picked") : !usable ? L.T("widget.noCost") : null,
                StripColor = selected ? Ui.Hex("#2E7D5B").WithAlpha(0.9f) : Ui.Wax.WithAlpha(0.88f),
            };
            var root = CardFace.Build(parent, def, Width, Height, options);
            var body = root.Find("Body").GetComponent<Image>();
            // HoverLift는 카드 전체를 들고, MakeButton은 안쪽 면의 호버·누름을 맡는다.
            Ui.MakeButton(body, onClick);
            // 낼 수 없는 카드는 반투명 대신 어둡게 덮는다. 겹친 카드가 비쳐 보이지 않게.
            if (!usable && !selected)
            {
                var shade = Ui.Box(root, "Shade", Ui.Ink.WithAlpha(0.5f), 10);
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

    /// <summary>파티 칸의 아서 한 명. 모험가 등록증: 초상화, 이름, HP, 선택을 마치면 초록 봉랍.</summary>
    public sealed class PartyWidget
    {
        public RectTransform Root;
        private Image border, highlight, readySeal, readyBadge;
        private Text nameLabel, hpLabel, readyLabel, statusLabel;
        private Image hpFill;
        private RectTransform statusRow;
        private CanvasGroup group;

        public static PartyWidget Build(Transform parent, Arthur arthur, bool isPlayer, Action onClick)
        {
            var w = new PartyWidget();
            w.Root = Ui.Rect(parent, arthur.Name);
            w.group = w.Root.gameObject.AddComponent<CanvasGroup>();

            // 아군 대상 표시: 바깥쪽 황동 고리
            w.highlight = Ui.Box(w.Root, "Target", Ui.GoldHi.WithAlpha(0.6f), 8);
            w.highlight.rectTransform.Fill(inset: -4);
            w.highlight.raycastTarget = false;

            // 등록증: 플레이트. 내 것만 황동 선.
            var outer = Ui.Plate(w.Root, "Card", 0.9f, 6, null, isPlayer ? Ui.Gold : null);
            outer.rectTransform.Fill();
            w.border = outer;
            var glow = Ui.Box(outer.transform, "Glow", Ui.GoldHi, 6);
            glow.rectTransform.Fill();
            glow.raycastTarget = false;
            glow.color = Ui.GoldHi.WithAlpha(0);
            glow.transform.SetSiblingIndex(0);
            // 내 등록증은 왼쪽에 황동 띠
            if (isPlayer)
            {
                var band = Ui.Box(outer.transform, "Band", Ui.Gold, 1);
                band.rectTransform.Fill(0, 0, 0, 1, 1);
                band.rectTransform.offsetMax = new Vector2(4, -1);
                band.raycastTarget = false;
            }

            var portrait = Ui.Portrait(outer.transform, arthur.Job, 66, 4);
            portrait.rectTransform.At(0, 0.5f, 46, 0, 66, 66);

            w.nameLabel = Ui.Label(outer.transform, arthur.Name, Ui.Body, isPlayer ? Ui.GoldHi : Ui.Text, TextAnchor.UpperLeft, bold: true);
            w.nameLabel.rectTransform.Inset(92, 0, 90, 10);

            // 「선택 중 / 선택 완료 / 쓰러짐」 배지 (괴밀아의 선택중 메달)
            w.readyBadge = Ui.Box(outer.transform, "Badge", Ui.Hex("#2B2C34"), 4);
            w.readyBadge.rectTransform.At(1, 1, -46, -20, 68, 20);
            w.readyBadge.raycastTarget = false;
            w.readyLabel = Ui.Label(w.readyBadge.transform, "", Ui.Caption, Ui.Dim, TextAnchor.MiddleCenter, bold: true);

            var barRect = Ui.Rect(outer.transform, "HpBar");
            barRect.Fill(0, 0.5f, 1, 0.5f);
            barRect.offsetMin = new Vector2(92, -10);
            barRect.offsetMax = new Vector2(-14, 2);
            w.hpFill = Ui.Bar(barRect, Ui.HpGreen);

            w.hpLabel = Ui.Number(outer.transform, "", Ui.Caption, Ui.Dim, TextAnchor.LowerLeft);
            w.hpLabel.rectTransform.Inset(92, 9, 10, 0);

            w.statusRow = Ui.Rect(outer.transform, "Status");
            w.statusRow.anchorMin = w.statusRow.anchorMax = new Vector2(1, 0);
            w.statusRow.pivot = new Vector2(1, 0);
            w.statusRow.anchoredPosition = new Vector2(-12, 8);
            w.statusRow.sizeDelta = new Vector2(150, 20);
            var row = w.statusRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleRight;
            row.spacing = 2;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            w.statusLabel = Ui.Label(outer.transform, "", Ui.Caption, Ui.GoldHi, TextAnchor.LowerRight);
            w.statusLabel.rectTransform.Inset(92, 9, 12, 0);

            // 선택 완료 표시: 초상화 모서리의 작은 초록 봉랍
            w.readySeal = Ui.Rect(w.Root, "Ready").gameObject.AddComponent<Image>();
            w.readySeal.rectTransform.At(0, 1, 78, -8, 28, 28);
            w.readySeal.raycastTarget = false;
            if (!Art.TryApply(w.readySeal, "UI/ui_ready_check", Color.white))
            {
                w.readySeal.sprite = UiSprites.Circle;
                w.readySeal.color = Ui.Hex("#3E7A50");
            }

            Ui.MakeButton(outer, onClick, glow, 1.02f);
            return w;
        }

        /// <summary>hp는 화면에 보여줄 값. 연출 중에는 실제 HP보다 늦게 따라간다.</summary>
        public void Refresh(Arthur arthur, int hp, bool submitted, bool planning, bool isAllyTarget)
        {
            float ratio = hp / (float)arthur.MaxHp;
            Ui.SetBar(hpFill, ratio);
            hpLabel.text = $"{hp:N0} / {arthur.MaxHp:N0}";
            highlight.enabled = isAllyTarget && hp > 0;
            group.alpha = hp > 0 ? 1f : 0.55f;
            RefreshStatus(arthur);

            readySeal.gameObject.SetActive(planning && submitted && hp > 0);
            if (hp <= 0)
            {
                readyBadge.gameObject.SetActive(true);
                readyBadge.color = Ui.Wax.WithAlpha(0.9f);
                readyLabel.text = L.T("widget.down");
                readyLabel.color = Color.white;
            }
            else if (planning)
            {
                readyBadge.gameObject.SetActive(true);
                readyBadge.color = submitted ? Ui.Hex("#2E7D5B") : Ui.Hex("#2B2C34");
                readyLabel.text = submitted ? L.T("widget.picked") : L.T("widget.picking");
                readyLabel.color = submitted ? Color.white : Ui.Dim;
            }
            else
            {
                readyBadge.gameObject.SetActive(false);
            }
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

    /// <summary>적 이름과 HP를 그림의 어느 쪽에 둘지. 본체에 붙은 부위는 옆으로 빼서 본체와 겹치지 않게 한다.</summary>
    public enum LabelSide
    {
        Above,
        Left,
        Right,
    }

    /// <summary>적의 본체 또는 부위 하나. 누르면 대상으로 고른다. 행동 예고는 압정에 꽂힌 꼬리표.</summary>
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
        private Image hpFill;
        private Text hpLabel, nameLabel, targetMark;
        private RectTransform bar, namePlate;

        /// <summary>HP가 0일 때 보여줄 말. 부위는 "파괴됨", 본체는 "쓰러짐".</summary>
        public string DestroyedText = L.T("widget.destroyed");

        /// <summary>예고 빛 그림(fx_part_warning)을 쓰는지. 그림이면 발밑 고리, 아니면 뒤쪽 빛 상자.</summary>
        public bool GlowIsArt { get; private set; }

        /// <param name="flipArt">그림을 좌우로 뒤집는다 (부위를 본체 방향에 맞출 때).</param>
        /// <param name="side">이름과 HP를 둘 자리.</param>
        /// <param name="tokensAt">예고 꼬리표 높이 (그림 높이 대비 0~1).</param>
        public static PieceWidget Build(Transform parent, string name, Color color, string artPath, Color artTint, float w, float h, Action onClick,
            bool flipArt = false, LabelSide side = LabelSide.Above, float tokensAt = 0.5f)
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
                piece.Glow.sprite = UiSprites.Rounded(60);
                piece.Glow.type = Image.Type.Sliced;
                piece.Glow.color = Color.clear;
                piece.Glow.rectTransform.At(0.5f, 0, 0, h / 2, w + 36, h + 36);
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

            // 위: 그림 위 가운데. 옆: 그림 가운데 높이에서 왼쪽이나 오른쪽 바깥.
            // 이름표: 잉크색 플레이트 위에 이름, 그 아래 HP 바와 수치.
            bool beside = side != LabelSide.Above;
            float x = side == LabelSide.Left ? -(w / 2 + 100) : side == LabelSide.Right ? w / 2 + 100 : 0;
            float top = beside ? h / 2 + 30 : h + 56;
            float plateWidth = beside ? 190 : Mathf.Clamp(w, 220, 260);
            var plate = Ui.Box(piece.Root, "NamePlate", Color.clear, 4);
            plate.rectTransform.At(0.5f, 0, x, top - 18, plateWidth, 62);
            plate.raycastTarget = false;
            piece.namePlate = plate.rectTransform;
            var line = Ui.Box(plate.transform, "Line", Ui.Line, 4);
            line.rectTransform.Fill();
            line.raycastTarget = false;
            var fill = Ui.Box(plate.transform, "Fill", Ui.InkPlate.WithAlpha(0.8f), 3);
            fill.rectTransform.Fill(inset: 1);
            fill.raycastTarget = false;
            piece.nameLabel = Ui.Heading(piece.Root, name, beside ? Ui.H3 - 3 : Ui.H3, Ui.Text, TextAnchor.MiddleCenter);
            piece.nameLabel.rectTransform.At(0.5f, 0, x, top, plateWidth, 26);
            piece.nameLabel.AddOutline(0.6f, 1);
            piece.bar = Ui.Rect(piece.Root, "Bar");
            piece.bar.At(0.5f, 0, x, top - 22, plateWidth - 24, beside ? 9 : 10);
            piece.hpFill = Ui.Bar(piece.bar, Ui.HpGreen);
            piece.hpLabel = Ui.Number(piece.Root, "", Ui.Caption, Ui.Dim, TextAnchor.MiddleCenter);
            piece.hpLabel.rectTransform.At(0.5f, 0, x, top - 38, 260, 18);

            piece.targetMark = Ui.Label(piece.Root, L.T("widget.target"), Ui.Small, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);
            piece.targetMark.rectTransform.At(0.5f, 0, x, top + 28, 200, 22);
            piece.targetMark.AddOutline(0.8f);
            piece.targetMark.gameObject.AddComponent<Bob>();

            var tokens = Ui.Rect(piece.Root, "Tokens");
            tokens.At(0.5f, 0, 0, h * tokensAt, 270, 10);
            var layout = tokens.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 10;
            layout.childControlHeight = false;
            layout.childControlWidth = false;
            piece.Tokens = tokens;
            return piece;
        }

        public void Refresh(int hp, int maxHp, string status, bool destroyed, bool isTarget)
        {
            Ui.SetBar(hpFill, hp / (float)maxHp);
            hpLabel.text = destroyed ? DestroyedText : $"{hp:N0} / {maxHp:N0}" + (status.Length > 0 ? $"  {status}" : "");
            targetMark.enabled = isTarget && !destroyed;
            var group = Root.GetComponent<CanvasGroup>();
            if (group == null)
                group = Root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = destroyed ? 0.35f : 1f;
        }

        /// <summary>예고 꼬리표: 압정에 꽂힌 양피지 쪽지. 전체 공격이나 강화(strong)는 봉랍 테두리.</summary>
        public void AddToken(string text, bool strong)
        {
            var tag = Ui.Rect(Tokens, "Tag");
            tag.sizeDelta = new Vector2(236, 36);
            if (strong)
            {
                var wax = Ui.Box(tag, "Wax", Ui.Wax, 4);
                wax.rectTransform.Fill(inset: -2);
                wax.raycastTarget = false;
            }
            var paper = Ui.GuildPaper(tag, "Paper", "ui_tag_paper", Ui.Paper);
            paper.rectTransform.Fill();
            paper.raycastTarget = false;
            paper.AddShadow(0.45f, 3);
            Ui.Label(paper.transform, text, Ui.Small, strong ? Ui.Wax : Ui.PaperInk, TextAnchor.MiddleCenter, bold: true);
            Ui.Pin(tag, -106, 0, 14);
        }

        public void ClearTokens() => Ui.Clear(Tokens);

        /// <summary>
        /// 이름, HP, 대상 표시, 예고 꼬리표를 위쪽 층으로 옮긴다.
        /// 부위 그림이 본체 뒤에 깔려도(날개) 글씨는 본체에 가리지 않는다.
        /// </summary>
        public void LiftLabels(Transform layer)
        {
            foreach (var rect in new[] { namePlate, nameLabel.rectTransform, bar, hpLabel.rectTransform, targetMark.rectTransform, (RectTransform)Tokens })
                rect.SetParent(layer, true);
        }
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
    public sealed class HoverLift : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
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

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            Hovered?.Invoke(false);
            if (onTop)
                transform.SetAsLastSibling();
            else
                transform.SetSiblingIndex(baseSibling);
        }

        private void Update()
        {
            if (rect == null)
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
