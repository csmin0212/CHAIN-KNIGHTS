using System;
using System.Collections;
using ChainKnights.Client.UI;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 타이틀: 로고가 떠오르고 L.T("title.press")가 깜빡인다. 누르면 접수대로.
    /// 저장이 있으면 "이어서" 한 줄을 보여 준다.
    /// </summary>
    public static class TitleScreen
    {
        public static void Build(Transform layer, MonoBehaviour host, string saveSummary, Action onStart)
        {
            var root = Ui.Rect(layer, "Title").Fill();
            var scrim = Ui.Scrim(root, "Scrim", Ui.Ink.WithAlpha(0.92f), Ui.Side.Bottom);
            scrim.rectTransform.Fill(0, 0, 1, 0.55f);
            var top = Ui.Scrim(root, "Top", Ui.Ink.WithAlpha(0.5f), Ui.Side.Top);
            top.rectTransform.Fill(0, 0.6f, 1, 1);

            var logoRect = Ui.Rect(root, "LogoHolder");
            logoRect.At(0.5f, 0.5f, 0, 120, 900, 300);
            var logo = Ui.Icon(logoRect, "UI/logo_chain_knights", 900);
            if (logo != null)
            {
                logo.rectTransform.Fill();
                logo.AddShadow(0.8f, 6);
            }
            else
            {
                Ui.Heading(logoRect, "CHAIN KNIGHTS", 96, Ui.GoldHi, TextAnchor.MiddleCenter);
            }
            var tagline = Ui.Label(root, L.T("title.tagline"), Ui.H3, Ui.Text, TextAnchor.MiddleCenter);
            tagline.rectTransform.At(0.5f, 0.5f, 0, -60, 900, 36);
            tagline.AddShadow(0.7f, 2);

            var prompt = Ui.Label(root, "아무 키나 누르세요", Ui.Body, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);
            prompt.rectTransform.At(0.5f, 0, 0, 230, 600, 32);
            prompt.AddShadow(0.7f, 2);
            if (!string.IsNullOrEmpty(saveSummary))
            {
                var save = Ui.Label(root, saveSummary, Ui.Small, Ui.Dim, TextAnchor.MiddleCenter);
                save.rectTransform.At(0.5f, 0, 0, 196, 800, 24);
            }
            var version = Ui.Label(root, L.F("title.version", Application.version), Ui.Caption, Ui.Dim.WithAlpha(0.6f), TextAnchor.LowerRight);
            version.rectTransform.BottomRight(Ui.Margin, 12, 400, 18);

            var quit = Ui.FrameButton(root, L.T("ui.quit"), Ui.Small, () => Application.Quit(), out _);
            ((RectTransform)quit.transform).BottomLeft(Ui.Margin, 16, 120, 36);

            var hit = Ui.Box(root, "Hit", Color.clear, 1);
            hit.rectTransform.Fill();
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            bool started = false;
            void Start()
            {
                if (started)
                    return;
                started = true;
                Sound.Play("sfx_stamp", "sfx_button");
                host.StartCoroutine(FadeOut(group, onStart));
            }
            Ui.MakeButton(hit, Start, null, 1f, sound: false);
            hit.transform.SetSiblingIndex(quit.transform.GetSiblingIndex());
            var keys = root.gameObject.AddComponent<AnyKey>();
            keys.OnPress = Start;
            host.StartCoroutine(Intro(group, logoRect, prompt));
        }

        private static IEnumerator Intro(CanvasGroup group, RectTransform logo, Text prompt)
        {
            var home = logo.anchoredPosition;
            for (float t = 0; t < 0.9f; t += Time.deltaTime)
            {
                float k = 1 - Mathf.Pow(1 - t / 0.9f, 3);
                group.alpha = k;
                logo.anchoredPosition = home + new Vector2(0, 30 * (1 - k));
                yield return null;
            }
            group.alpha = 1;
            logo.anchoredPosition = home;
            var color = prompt.color;
            while (prompt != null)
            {
                prompt.color = color.WithAlpha(0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3f)));
                yield return null;
            }
        }

        private static IEnumerator FadeOut(CanvasGroup group, Action done)
        {
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                group.alpha = 1 - t / 0.35f;
                yield return null;
            }
            done();
        }
    }

    /// <summary>아무 키나 마우스 버튼을 누르면 알린다.</summary>
    public sealed class AnyKey : MonoBehaviour
    {
        public Action OnPress;

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if ((keyboard != null && keyboard.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame))
                OnPress?.Invoke();
        }
    }
}
