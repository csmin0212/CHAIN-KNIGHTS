using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 게임패드와 키보드 방향키로 전투를 조작한다.
    /// ◀▶ / 십자키: 손패 커서 · A / Space: 고르기 · Enter / Start: 확정 · X: 패스 · Y: 카드 상세 · LB RB: 대상 바꾸기 · B / Esc: 일시정지
    /// 마우스를 쓰면 커서 표시는 사라진다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private int padCursor = -1;
        private RectTransform padMark;

        private void HandleGamepad()
        {
            var pad = Gamepad.current;
            var keyboard = Keyboard.current;
            if (pad == null && keyboard == null)
                return;
            bool left = (pad != null && (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame)) || (keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame);
            bool right = (pad != null && (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame)) || (keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame);
            bool pick = (pad != null && pad.buttonSouth.wasPressedThisFrame) || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame && padCursor >= 0);
            bool confirm = pad != null && pad.startButton.wasPressedThisFrame;
            bool pass = pad != null && pad.buttonWest.wasPressedThisFrame;
            bool detail = pad != null && pad.buttonNorth.wasPressedThisFrame;
            bool prevTarget = pad != null && pad.leftShoulder.wasPressedThisFrame;
            bool nextTarget = pad != null && pad.rightShoulder.wasPressedThisFrame;
            bool pause = pad != null && pad.buttonEast.wasPressedThisFrame;

            if (pause)
            {
                OpenPause();
                return;
            }
            if (prevTarget || nextTarget)
                CycleTarget(nextTarget ? 1 : -1);

            var lifts = handArea.GetComponentsInChildren<HoverLift>().OrderBy(l => l.transform.GetSiblingIndex()).ToList();
            var hand = session.Arthurs[Me].Hand;
            if (hand.Count == 0 || MyTurnLocked)
            {
                ClearPadMark();
                return;
            }
            if (left || right)
            {
                int count = hand.Count;
                padCursor = padCursor < 0 ? (right ? 0 : count - 1) : (padCursor + (right ? 1 : -1) + count) % count;
                ShowPadMark(hand.Count);
            }
            if (padCursor >= 0 && padCursor < hand.Count)
            {
                if (pick)
                    ToggleCard(hand[padCursor].InstanceId);
                if (detail)
                    ShowCardDetail(hand[padCursor]);
            }
            if (confirm)
                Confirm();
            if (pass)
                Pass();
            if (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 4f)
                ClearPadMark();
        }

        /// <summary>살아 있는 적(본체·부위) 사이를 돈다.</summary>
        private void CycleTarget(int direction)
        {
            var keys = pieces.Keys
                .Where(k => session.Enemies[k.enemy].IsAlive && (k.part < 0 || !session.Enemies[k.enemy].Parts[k.part].IsDestroyed))
                .OrderBy(k => k.enemy).ThenBy(k => k.part)
                .ToList();
            if (keys.Count == 0)
                return;
            int index = keys.IndexOf((enemyTarget.Index, enemyTarget.Part));
            index = index < 0 ? 0 : (index + direction + keys.Count) % keys.Count;
            enemyTarget = TargetRef.Enemy(keys[index].enemy, keys[index].part);
            RefreshView();
        }

        /// <summary>커서가 선 카드 아래에 금빛 ▲ 표시. 손패를 다시 깔면 같은 자리에 다시 그린다.</summary>
        private void ShowPadMark(int handCount)
        {
            ClearPadMark();
            if (padCursor < 0 || padCursor >= handCount)
                return;
            float mid = (handCount - 1) / 2f;
            padMark = Ui.Rect(handArea, "PadMark");
            padMark.anchorMin = padMark.anchorMax = new Vector2(0.5f, 0.5f);
            padMark.anchoredPosition = new Vector2((padCursor - mid) * handSpacing, -CardFace.BaseHeight / 2 - 30);
            padMark.sizeDelta = new Vector2(60, 28);
            var label = Ui.Label(padMark, "▲", Ui.H3, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);
            label.AddOutline(0.8f, 1.5f);
            padMark.gameObject.AddComponent<Bob>();
            // 키보드 · 패드로 고르는 카드도 손패 위에 효과 설명
            var hand = session.Arthurs[Me].Hand;
            if (handHint != null && padCursor < hand.Count)
            {
                handHint.text = CardHint(hand[padCursor]);
                handHintGroup.alpha = 1;
            }
        }

        private void ClearPadMark()
        {
            if (padMark != null)
            {
                Destroy(padMark.gameObject);
                if (handHintGroup != null)
                    handHintGroup.alpha = 0;
            }
            padMark = null;
        }
    }
}
