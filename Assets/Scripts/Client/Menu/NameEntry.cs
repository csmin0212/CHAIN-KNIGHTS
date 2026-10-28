using System;
using ChainKnights.Client.UI;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 첫 실행 때 한 번: 모험가 등록 (이름 입력). 접수원이 등록증을 내밀고 이름을 묻는다.
    /// 비우면 "모험가"로 등록된다. 2~8글자.
    /// </summary>
    public static class NameEntry
    {
        public static string DefaultName => L.T("name.default");

        public static void Build(Transform layer, string currentName, Action<string> onDone)
        {
            var root = Ui.Rect(layer, "NameEntry").Fill();
            Ui.Backdrop(root, 0.72f, blockClicks: true);
            var panel = Ui.Frame(root, "Panel");
            ((RectTransform)panel.transform.parent).At(0.5f, 0.5f, 0, 0, 640, 360);

            var who = Ui.Label(panel.transform, L.T("name.clerk"), Ui.Caption, Ui.Gold, TextAnchor.UpperLeft, bold: true);
            who.rectTransform.TopLeft(28, 22, 400, 16);
            var line = Ui.Label(panel.transform, L.T("name.ask"), Ui.Body, Ui.Text, TextAnchor.UpperLeft);
            line.rectTransform.TopLeft(28, 44, 580, 28);

            // 등록증 모양의 입력 칸
            var paper = Ui.PaperBox(panel.transform, "Card", 6);
            paper.rectTransform.TopLeft(28, 96, 584, 150);
            paper.raycastTarget = false;
            var kind = Ui.Label(paper.transform, L.T("name.card"), Ui.Caption, Ui.PaperFaint, TextAnchor.UpperLeft, bold: true);
            kind.rectTransform.TopLeft(24, 16, 300, 16);
            var label = Ui.Label(paper.transform, L.T("name.label"), Ui.Small, Ui.PaperFaint, TextAnchor.UpperLeft);
            label.rectTransform.TopLeft(24, 48, 100, 22);

            var fieldBox = Ui.Box(paper.transform, "Field", Ui.Hex("#FFFFFF").WithAlpha(0.55f), 4);
            fieldBox.rectTransform.TopLeft(24, 72, 400, 48);
            var fieldLine = Ui.Box(fieldBox.transform, "Line", Ui.PaperInk.WithAlpha(0.5f), 1);
            fieldLine.rectTransform.Fill(0, 0, 1, 0);
            fieldLine.rectTransform.offsetMax = new Vector2(0, 2);
            fieldLine.raycastTarget = false;
            var input = fieldBox.gameObject.AddComponent<InputField>();
            var text = Ui.Label(fieldBox.transform, "", Ui.H3, Ui.PaperInk, TextAnchor.MiddleLeft, bold: true);
            text.rectTransform.Inset(14, 0, 14, 0);
            text.supportRichText = false;
            var placeholder = Ui.Label(fieldBox.transform, DefaultName, Ui.H3, Ui.PaperFaint.WithAlpha(0.6f), TextAnchor.MiddleLeft);
            placeholder.rectTransform.Inset(14, 0, 14, 0);
            input.textComponent = text;
            input.placeholder = placeholder;
            input.characterLimit = 8;
            input.text = currentName == DefaultName ? "" : currentName;
            input.caretColor = Ui.PaperInk;
            input.selectionColor = Ui.Gold.WithAlpha(0.5f);
            var rule = Ui.Label(paper.transform, L.T("name.rule"), Ui.Caption, Ui.PaperFaint, TextAnchor.LowerLeft);
            rule.rectTransform.TopLeft(24, 124, 400, 18);

            var error = Ui.Label(panel.transform, "", Ui.Small, Ui.Danger, TextAnchor.MiddleLeft);
            error.rectTransform.TopLeft(28, 258, 400, 24);

            void Submit()
            {
                string name = (input.text ?? "").Trim();
                if (name.Length == 0)
                    name = DefaultName;
                if (name.Length < 2)
                {
                    error.text = L.T("name.tooShort");
                    return;
                }
                Sound.Play("sfx_stamp", "sfx_button");
                UnityEngine.Object.Destroy(root.gameObject);
                onDone(name);
            }
            var ok = Ui.PrimaryButton(panel.transform, L.T("ui.register"), Ui.Body, Submit, out _);
            ((RectTransform)ok.transform).BottomRight(28, 24, 160, 46);
            input.onSubmit.AddListener(_ => Submit());
            input.Select();
            input.ActivateInputField();
        }
    }
}
