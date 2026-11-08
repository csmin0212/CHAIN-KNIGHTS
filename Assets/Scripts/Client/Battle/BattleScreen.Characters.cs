using ChainKnights.Core.Text;
using ChainKnights.Client.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    public sealed partial class BattleScreen
    {
        private Image myBust;

        private void BuildCharacterHud(Transform parent)
        {
            var me = session.Arthurs[Me];
            // 리링크풍 전투: 왼쪽 아래 반신은 조금 작게 (체인 표시와 파티 줄 아래에 들어가게)
            var figure = Ui.Figure(parent, me.Job, 250, 250, out myBust, bust: true);
            figure.BottomLeft(24, 150, 250, 250);
            myBust.AddShadow(0.35f, 3);
        }

        private void RefreshCharacterHud()
        {
            if (myBust == null) return;
            var me = session.Arthurs[Me];
            string suffix = shownArthurHp[Me] <= me.MaxHp * 0.25f ? "_trouble" : "";
            myBust.sprite = Art.Get($"Characters/arthur_bust_{Ui.JobKey(me.Job)}{suffix}")
                ?? Art.Get($"Characters/arthur_bust_{Ui.JobKey(me.Job)}");
        }

        private void BuildResultCharacters(bool victory)
        {
            if (lastReward.Count > 0)
                Sound.Play("sfx_reward", "sfx_button", 0.5f);
            var backdrop = Ui.Box(overlayLayer, "ResultBackdrop", Ui.Ink, 1);
            backdrop.rectTransform.Fill();
            backdrop.raycastTarget = false;
            var art = Ui.Icon(overlayLayer, Art.Get("Backgrounds/bg_result") != null ? "Backgrounds/bg_result" : "Backgrounds/bg_title", 1920);
            if (art != null)
            {
                art.rectTransform.Fill();
                art.preserveAspect = false;
            }
            Ui.Backdrop(overlayLayer, 0.65f);
            var figure = Ui.Figure(overlayLayer, myJob, 580, 640, out var image, bust: true, expression: victory ? "smile" : "trouble");
            figure.BottomLeft(24, 100, 580, 640);
            image.AddShadow(0.4f, 4);
            var speech = Ui.Bubble(overlayLayer, "ResultSpeech");
            speech.rectTransform.TopLeft(40, 124, 520, 136);
            Ui.Label(speech.transform, Ui.CharacterName(myJob), Ui.Small, Ui.PaperInk, TextAnchor.UpperLeft, bold: true)
                .rectTransform.TopLeft(24, 16, 460, 24);
            Ui.Label(speech.transform, victory ? L.T("result.sayWin") : L.T("result.sayLose"), Ui.H3, Ui.PaperInk)
                .rectTransform.Inset(24, 24, 24, 48);
            Ui.Section(overlayLayer, L.T("result.rewardTitle"), 1320, 220, 552);
            if (lastReward.Count == 0)
                Ui.Label(overlayLayer, L.T("result.noRewardLine"), Ui.Body, Ui.Dim).rectTransform.TopLeft(1320, 264, 552, 48);
            for (int i = 0; i < lastReward.Count; i++)
            {
                var tile = Ui.Plate(overlayLayer, "Reward", 0.96f, 12);
                tile.rectTransform.TopLeft(1320, 264 + i * 80, 552, 72);
                tile.raycastTarget = false;
                Ui.Label(tile.transform, lastReward[i].name, Ui.Body, Ui.Text, bold: true).rectTransform.Inset(16, 16, 160, 16);
                Ui.Number(tile.transform, lastReward[i].amount, Ui.H3, Ui.GoldHi, TextAnchor.MiddleRight).rectTransform.Inset(320, 16, 16, 16);
            }
        }
    }
}
