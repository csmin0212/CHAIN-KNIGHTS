using System;
using ChainKnights.Client.UI;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 첫 실행 때 한 번: 모험가 등록 (이름 입력). 접수원이 등록증을 내밀고 이름을 묻는다.
    /// 리링크풍: 어두운 유리 대화창에 마름모 얼굴과 말, 그 안에 나무 틀 양피지 등록증 (서류라서 규칙 IX), 붉은 "등록" 띠.
    /// 비우면 "모험가"로 등록된다. 2~8글자.
    /// </summary>
    public static class NameEntry
    {
        public static string DefaultName => L.T("name.default");

        private const float W = 760, H = 440;
        private static readonly Color Ink = Ui.Hex("#3A2F22"), Faint = Ui.Hex("#8A6A3A");

        public static void Build(Transform layer, string currentName, Action<string> onDone, string ask = null, string fieldLabel = null)
        {
            var root = Ui.Rect(layer, "NameEntry").Fill();
            var dim = Ui.Rect(root, "Dim").gameObject.AddComponent<Image>();
            dim.color = Kit.Night.WithAlpha(0.72f);
            dim.rectTransform.Fill();

            var panel = Kit.Glass(root, "Panel", W, H);
            panel.color = Ui.Hex("#0C1424").WithAlpha(0.92f);
            panel.rectTransform.At(0.5f, 0.5f, 0, 0, W, H);
            var t = panel.transform;

            // 말하는 사람: 마름모 얼굴 + 이름 + 한 줄
            var face = Kit.DiamondPortrait(t, Art.Get("Characters/npc_clerk_bust_smile") ?? Art.Get("Characters/npc_clerk_bust"), 64, true);
            face.TopLeft(34, 26, 64, 64);
            Kit.Label(t, L.T("name.clerk"), 19, Kit.Gold).rectTransform.TopLeft(122, 20, W - 150, 30);
            var line = Kit.Label(t, ask ?? L.T("name.ask"), 24, Kit.Text, TextAlignmentOptions.TopLeft);
            line.textWrappingMode = TextWrappingModes.Normal;
            line.rectTransform.TopLeft(122, 52, W - 150, 64);

            // 등록증: 나무 틀 안 양피지
            const float cardX = 34, cardY = 128, cardW = W - 68, cardH = 190;
            var frame = Ui.Rect(t, "CardFrame").gameObject.AddComponent<Image>();
            frame.color = Ui.Hex("#3A2A1B");
            frame.rectTransform.TopLeft(cardX, cardY, cardW, cardH);
            var rim = Ui.Rect(frame.transform, "Rim").gameObject.AddComponent<Image>();
            rim.sprite = KitArt.Outline((int)cardW, (int)cardH, 1, 2);
            rim.color = Ui.Hex("#C9A35E");
            rim.raycastTarget = false;
            rim.rectTransform.Fill();
            var paper = Ui.Rect(frame.transform, "Paper").gameObject.AddComponent<Image>();
            paper.color = Ui.Hex("#E0CFAA");
            paper.rectTransform.Fill(inset: 8);
            Kit.FadeUp(paper.transform, "Grain", Ui.Hex("#EEE2C6"), (0, 0), (1, 1)).rectTransform.Fill();
            var p = paper.transform;
            float pw = cardW - 16;
            Kit.Label(p, L.T("name.card"), 18, Faint, face: Kit.Face.Bold, look: Kit.Look.Plain).rectTransform.TopLeft(22, 12, 300, 26);
            Kit.Label(p, "ADVENTURER REGISTRATION", 13, Faint.WithAlpha(0.8f), TextAlignmentOptions.MidlineRight, Kit.Face.Title, Kit.Look.Plain, spacing: 20)
                .rectTransform.TopRight(22, 12, 360, 26);
            Kit.Label(p, fieldLabel ?? L.T("name.label"), 18, Faint, look: Kit.Look.Plain).rectTransform.TopLeft(22, 58, 80, 52);

            // 입력 칸: 밝은 종이 위 밑줄
            var field = Ui.Rect(p, "Field").gameObject.AddComponent<Image>();
            field.color = Color.white.WithAlpha(0.5f);
            field.rectTransform.TopLeft(96, 52, pw - 120, 58);
            var underline = Ui.Rect(field.transform, "Line").gameObject.AddComponent<Image>();
            underline.color = Ink.WithAlpha(0.6f);
            underline.raycastTarget = false;
            underline.rectTransform.Fill(0, 0, 1, 0);
            underline.rectTransform.offsetMax = new Vector2(0, 2);
            var area = Ui.Rect(field.transform, "Area");
            area.Inset(16, 4, 16, 4);
            area.gameObject.AddComponent<RectMask2D>();
            var text = Kit.Label(area, "", 32, Ink, face: Kit.Face.Bold, look: Kit.Look.Plain);
            text.rectTransform.Fill();
            text.richText = false;
            var placeholder = Kit.Label(area, DefaultName, 32, Ink.WithAlpha(0.35f), look: Kit.Look.Plain);
            placeholder.rectTransform.Fill();
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.fontAsset = text.font;
            input.pointSize = 32;
            input.characterLimit = 8;
            input.caretColor = Ink;
            input.customCaretColor = true;
            input.caretWidth = 2;
            input.selectionColor = Kit.Sky.WithAlpha(0.5f);
            input.text = currentName == DefaultName ? "" : currentName;
            Kit.Label(p, L.T("name.rule"), 16, Faint, look: Kit.Look.Plain).rectTransform.TopLeft(96, 120, pw - 120, 26);

            var error = Kit.Label(t, "", 19, Ui.Hex("#F3A79C"), look: Kit.Look.Plain);
            error.rectTransform.TopLeft(36, H - 88, W - 300, 60);

            void Submit()
            {
                string name = Ui.WithIme(input.text).Trim();
                if (name.Length > input.characterLimit)
                    name = name.Substring(0, input.characterLimit);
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

            // 등록: 붉은 결정 띠 (규칙 VIII) + 키 표시
            const int bw = 240, bh = 58;
            var band = Ui.Rect(t, "Register").gameObject.AddComponent<Image>();
            band.sprite = KitArt.Chevron(bw, bh, 20, (0, 0.85f), (1, 1));
            band.color = Kit.Wax;
            band.rectTransform.TopRight(0, H - bh - 26, bw, bh);
            Kit.Fade(band.transform, "Top", Color.white, (0, 0.6f), (1, 0.2f)).rectTransform.TopLeft(20, 0, bw - 20, 1);
            var label = Kit.Label(band.transform, L.T("ui.register"), 26, Color.white, face: Kit.Face.Bold);
            label.rectTransform.TopLeft(52, 0, 120, bh);
            Kit.Label(band.transform, "Enter", 13, Color.white.WithAlpha(0.8f), TextAlignmentOptions.MidlineRight, Kit.Face.Bold, Kit.Look.Plain).rectTransform.TopRight(26, 0, 80, bh);
            var press = band.gameObject.AddComponent<KitPress>();
            press.Label = label;
            press.Rest = Color.white;
            press.Hover = Ui.Hex("#FFE6B0");
            press.Run = Submit;

            input.onSubmit.AddListener(_ => Submit());
            input.Select();
            input.ActivateInputField();
        }
    }
}
