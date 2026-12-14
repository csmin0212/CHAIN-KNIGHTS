using System;
using System.Collections;
using ChainKnights.Client.UI;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 타이틀 (리링크풍): 길드 홀 그림 위에 로고가 떠오르고, 아래에 양쪽으로 사라지는 실선 사이 "PRESS ANY KEY"가 숨 쉬듯 깜빡인다.
    /// 누르면 접수대로. 저장이 있으면 "이어서" 한 줄을 보여 준다.
    /// </summary>
    public static class TitleScreen
    {
        /// <param name="onSkip">있으면 오른쪽 아래 「Tab 튜토리얼 건너뛰기」 띠 (체험 모드: 꿈 · 프롤로그 · 첫 전투를 건너뛰고 광장으로).</param>
        public static void Build(Transform layer, MonoBehaviour host, string saveSummary, Action onStart, Action onFestival = null, Action onSkip = null)
        {
            var root = Ui.Rect(layer, "Title").Fill();
            // 가장자리와 아래를 어둡게: 로고와 안내 글자가 그림 위에서 읽히게
            Kit.Fade(root, "Sides", Kit.Night, (0, 0.75f), (0.25f, 0.1f), (0.75f, 0.1f), (1, 0.75f)).rectTransform.Fill();
            Kit.FadeUp(root, "Floor", Kit.Night, (0, 0.95f), (0.45f, 0.35f), (0.75f, 0f), (1, 0.4f)).rectTransform.Fill();

            var logoRect = Ui.Rect(root, "LogoHolder");
            logoRect.At(0.5f, 0.5f, 0, 130, 900, 300);
            var halo = Ui.Rect(logoRect, "Halo").gameObject.AddComponent<Image>();
            halo.sprite = KitArt.Glow;
            halo.color = Kit.Gold.WithAlpha(0.22f);
            halo.raycastTarget = false;
            halo.rectTransform.At(0.5f, 0.5f, 0, 0, 1300, 520);
            var logo = Ui.Icon(logoRect, "UI/logo_chain_knights", 900);
            if (logo != null)
            {
                logo.rectTransform.Fill();
                logo.AddShadow(0.8f, 6);
            }
            else
            {
                var title = Kit.Label(logoRect, "CHAIN KNIGHTS", 110, Color.white, TextAlignmentOptions.Center, Kit.Face.Title, spacing: 8);
                title.enableVertexGradient = true;
                title.colorGradient = new VertexGradient(Ui.Hex("#FFF4CF"), Ui.Hex("#FFF4CF"), Ui.Hex("#B5853E"), Ui.Hex("#B5853E"));
                title.rectTransform.Fill();
            }

            // PRESS ANY KEY: 양쪽 실선 사이, 아래에 한국어 한 줄
            var prompt = Ui.Rect(root, "Prompt");
            prompt.At(0.5f, 0, 0, 236, 1000, 80);
            var press = Kit.Label(prompt, "PRESS ANY KEY", 26, Color.white, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Glow, spacing: 46);
            press.rectTransform.TopLeft(0, 0, 1000, 40);
            float half = Kit.Width(press) / 2 + 28;
            Kit.Hairline(prompt, 500 + half, 20, 260, 0.7f);
            Kit.Hairline(prompt, 500 - half - 260, 20, 260, 0.7f, toRight: false);
            Kit.Label(prompt, L.T("title.press"), 18, Kit.Dim, TextAlignmentOptions.Center, look: Kit.Look.Plain).rectTransform.TopLeft(0, 44, 1000, 28);
            var pressGroup = prompt.gameObject.AddComponent<CanvasGroup>();
            if (!string.IsNullOrEmpty(saveSummary))
                Kit.Label(root, saveSummary, 19, Kit.Dim, TextAlignmentOptions.Center, look: Kit.Look.Plain).rectTransform.At(0.5f, 0, 0, 168, 1200, 28);

            // 판 표시는 오른쪽 아래. 「체험 시작」 띠가 있으면 그 왼쪽에
            Kit.Label(root, L.F("title.version", Application.version), 15, Kit.Dim.WithAlpha(0.7f), TextAlignmentOptions.BottomRight, look: Kit.Look.Plain)
                .rectTransform.BottomRight(onSkip != null ? 336 : onFestival != null ? 256 : 40, 18, 400, 22);

            Kit.Sparkle(root, 520, 330, 0.8f, host);
            Kit.Sparkle(root, 1420, 260, 0.6f, host);
            Kit.Sparkle(root, 1300, 700, 0.5f, host);
            Kit.Sparkle(root, 640, 760, 0.45f, host);

            var hit = Ui.Rect(root, "Hit").gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.rectTransform.Fill();
            // 체험 모드에는 「게임 종료」가 없다 (손님이 누르면 다음 손님 앞에서 꺼진 화면이 된다)
            var quit = GameSettings.Kiosk || Web.WebBridge.IsWeb ? null : Band(root, L.T("ui.quit"), Application.Quit, left: true);
            // 「게임 종료」 오른쪽에 「크레딧」 (음악 CC-BY 표기가 라이선스 조건). 열려 있는 동안 아무 키 시작은 쉰다
            AnyKey keys = null;
            var credits = Band(root, L.T("title.credits"), () =>
            {
                if (keys != null)
                    keys.enabled = false;
                CreditsPanel.Open(root, () => host.StartCoroutine(Resume(keys)));
            }, left: true, x: quit != null ? 256 : 40);
            // 오른쪽 아래 「체험 시작」 (페스티벌 체험 모드). 체험 모드로 켜졌을 때는 없다
            var demo = onFestival != null ? Band(root, L.T("festival.start"), () => { Sound.Play("sfx_stamp", "sfx_button"); onFestival(); }, left: false) : null;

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
            void Skip()
            {
                if (started)
                    return;
                started = true;
                Sound.Play("sfx_stamp", "sfx_button");
                host.StartCoroutine(FadeOut(group, onSkip));
            }
            var skipBand = onSkip != null ? Band(root, L.T("title.skipTutorial"), Skip, left: false, w: 280) : null;
            var click = hit.gameObject.AddComponent<KitPress>();
            click.Run = Start;
            click.Label = press;
            click.Rest = click.Hover = press.color;
            if (quit != null)
                quit.SetAsLastSibling();
            credits.SetAsLastSibling();
            if (demo != null)
                demo.SetAsLastSibling();
            if (skipBand != null)
                skipBand.SetAsLastSibling();
            keys = root.gameObject.AddComponent<AnyKey>();
            keys.OnPress = Start;
            if (onSkip != null)
                keys.OnSkip = Skip;
            host.StartCoroutine(Intro(group, logoRect, pressGroup));
        }

        /// <summary>아래 구석의 작은 남색 띠. 왼쪽은 "게임 종료" · "크레딧", 오른쪽은 "체험 시작". 눌러도 아무 키 시작이 되지 않는다.</summary>
        private static RectTransform Band(Transform root, string text, Action run, bool left, int w = 200, float x = 40)
        {
            const int h = 46;
            var band = Ui.Rect(root, left ? "Quit" : "Demo").gameObject.AddComponent<Image>();
            band.sprite = left ? KitArt.Chevron(w, h, 16, (0, 0.9f), (1, 0.2f)) : KitArt.Chevron(w, h, 16, (0, 0.2f), (1, 0.9f));
            band.color = Kit.Navy;
            if (left)
                band.rectTransform.BottomLeft(x, 22, w, h);
            else
                band.rectTransform.BottomRight(x, 22, w, h);
            var label = Kit.Label(band.transform, text, 19, Kit.Text, left ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain);
            label.rectTransform.TopLeft(left ? 34 : 6, 0, w - 40, h);
            var press = band.gameObject.AddComponent<KitPress>();
            press.Label = label;
            press.Run = run;
            return band.rectTransform;
        }

        /// <summary>크레딧을 닫은 다음 프레임부터 아무 키를 다시 받는다 (닫은 Esc가 곧바로 시작이 되지 않게).</summary>
        private static IEnumerator Resume(AnyKey keys)
        {
            yield return null;
            if (keys != null)
                keys.enabled = true;
        }

        private static IEnumerator Intro(CanvasGroup group, RectTransform logo, CanvasGroup prompt)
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
            while (prompt != null)
            {
                prompt.alpha = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f));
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

    /// <summary>
    /// 아무 키나 누르면 알린다. 마우스 클릭은 화면을 덮은 투명 판이 받는다 (그래야 "게임 종료" 띠를 누를 때 시작되지 않는다).
    /// </summary>
    public sealed class AnyKey : MonoBehaviour
    {
        public Action OnPress;
        /// <summary>Tab (패드 Y): 튜토리얼 건너뛰기. 없으면 Tab도 아무 키.</summary>
        public Action OnSkip;

        private void Update()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (OnSkip != null && ((keyboard != null && keyboard.tabKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame)))
            {
                OnSkip();
                return;
            }
            if ((keyboard != null && keyboard.anyKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame))
                OnPress?.Invoke();
        }
    }
}
