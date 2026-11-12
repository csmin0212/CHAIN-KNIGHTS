using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 전투 규칙 창 (H). 전투 중 언제든 열고 닫는다. 혼자일 땐 여는 동안 시간이 멈추고, 협력에선 시간은 흐르되 손패 조작만 막는다.
    /// 그리고 손패 위 카드 설명 한 줄 (이름 · 코스트 · 분류 · 속성 · 지금 대상에게 ×2/×½ · 효과).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private RectTransform rulesPanel;
        private float rulesOpenedAt;

        private static readonly string[] RuleSections = { "turn", "cost", "element", "chain", "order", "signal", "intent", "part", "crit", "keys" };

        /// <summary>매 프레임 (Update 앞부분). true면 이 프레임의 나머지(시간 · 손패 키)를 건너뛴다.</summary>
        private bool RulesKeys()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (rulesPanel == null)
            {
                if (session == null || cardDetail != null || resolving || session.Phase != BattlePhase.Planning)
                    return false;
                if ((keyboard != null && keyboard.hKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame))
                {
                    OpenRules();
                    return true;
                }
                return false;
            }
            bool close = Time.unscaledTime - rulesOpenedAt > 0.15f && (
                (keyboard != null && (keyboard.hKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame
                    || keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame)));
            if (close)
            {
                CloseRules();
                return true;
            }
            // 혼자일 땐 멈춘다. 협력에선 시간이 흘러야 하니 나머지를 돌리되 손패 키만 막는다 (Update에서 rulesPanel을 본다)
            return coop == null;
        }

        private void ToggleRules()
        {
            if (rulesPanel != null)
                CloseRules();
            else
                OpenRules();
        }

        private void OpenRules()
        {
            CloseRules();
            rulesOpenedAt = Time.unscaledTime;
            rulesPanel = Ui.Rect(overlayLayer, "Rules").Fill();
            var dim = Ui.Rect(rulesPanel, "Dim").gameObject.AddComponent<Image>();
            dim.color = Kit.Night.WithAlpha(0.78f);
            dim.rectTransform.Fill();
            Ui.MakeButton(dim, CloseRules, null, 1f, sound: false);

            const float w = 1240, h = 700;
            var holder = Ui.Rect(rulesPanel, "Holder");
            holder.At(0.5f, 0.5f, 0, 10, w, h);
            var panel = Kit.Glass(holder, "Panel", w, h);
            panel.color = Ui.Hex("#0C1424");
            panel.raycastTarget = true;
            panel.rectTransform.Fill();
            var t = panel.transform;

            Kit.Label(t, "BATTLE RULES", 14, Kit.Gold, face: Kit.Face.Title, look: Kit.Look.Shadow, spacing: 40).rectTransform.TopLeft(44, 26, 400, 20);
            Kit.Label(t, L.T("rules.title"), 32, Kit.Text).rectTransform.TopLeft(44, 46, 600, 44);
            Kit.Label(t, L.T("rules.close"), 16, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Shadow).rectTransform.TopRight(44, 56, 400, 28);
            Kit.Hairline(t, 44, 100, w - 88, 0.5f);

            // 두 단: 왼쪽 다섯, 오른쪽 다섯. 줄 수만큼 높이를 잡는다.
            const float colW = 548, top = 122, lineH = 25;
            for (int column = 0; column < 2; column++)
            {
                float y = top;
                float x = 44 + column * (colW + 56);
                for (int i = column * 5; i < column * 5 + 5 && i < RuleSections.Length; i++)
                {
                    string key = RuleSections[i];
                    var mark = Ui.Rect(t, "Mark").gameObject.AddComponent<Image>();
                    mark.sprite = KitArt.Draw("rulesDiamond", 64, 100, pen => pen.Fill(1f, 50, 4, 96, 50, 50, 96, 4, 50));
                    mark.color = Kit.Gold;
                    mark.raycastTarget = false;
                    mark.rectTransform.TopLeft(x, y + 8, 12, 12);
                    Kit.Label(t, L.T("rules." + key + ".head"), 20, Kit.Gold, look: Kit.Look.Shadow).rectTransform.TopLeft(x + 22, y, colW - 22, 28);
                    string body = L.T("rules." + key + ".body");
                    int lines = body.Split('\n').Length;
                    var text = Kit.Label(t, body, 17, Kit.Text, TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
                    text.textWrappingMode = TextWrappingModes.Normal;
                    text.rectTransform.TopLeft(x + 22, y + 32, colW - 22, lines * lineH + 4);
                    y += 32 + lines * lineH + 20;
                }
            }
            Sound.Play("sfx_memo", "sfx_button", 0.6f);
        }

        private void CloseRules()
        {
            if (rulesPanel != null)
                Destroy(rulesPanel.gameObject);
            rulesPanel = null;
        }

        /// <summary>손패 위 설명 두 줄: 이름 · 코스트 · 분류 · 속성 (지금 대상에게 ×2 / ×½), 그 아래 효과 전문.</summary>
        private string CardHint(CardInstance card)
        {
            var def = card.Card;
            var job = session.Arthurs[Me].Job;
            string meta = L.F("battle.hint.meta", def.Cost, CardText.CategoryName(def.Category), CardText.ElementName(def.Element));
            string vs = "";
            var target = HandTargetElement();
            if (target.HasValue && (def.Category == SkillCategory.Physical || def.Category == SkillCategory.Magic))
            {
                double multiplier = ElementChart.Multiplier(def.Element, target.Value);
                if (multiplier > 1)
                    vs = "   <color=#F2D58C>" + L.T("battle.weak.cardStrong") + "</color>";
                else if (multiplier < 1)
                    vs = "   <color=#8FA0B4>" + L.T("battle.weak.cardResist") + "</color>";
            }
            return $"<color=#E6C98A>{def.Name}</color>   <size=85%><color=#9FB0C4>{meta}</color></size>{vs}\n"
                + string.Join("  ·  ", CardText.DescribeSkill(def.SkillFor(job), card.Level, def.MaxLevel));
        }
    }
}
