using System;
using ChainKnights.Client.UI;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 타이틀의 「크레딧」: 음악 · 이펙트 · 효과음 · 글꼴 · 도구를 두 칸으로 한 화면에. Esc나 아무 곳 클릭으로 닫는다.
    /// 「Enchanted Festival」(CC-BY 3.0)은 크레딧 표기가 라이선스 조건이라 이 화면과 빌드 폴더의 CREDITS.txt 둘 다에 적는다.
    /// 곡을 바꾸면 여기, Docs/CREDITS.txt, Docs/에셋_목록.md 「사용한 무료 에셋」을 같이 고친다.
    /// 곡 이름 · 사람 이름 · 라이선스 이름은 고유명사라 번역하지 않는다.
    /// </summary>
    public static class CreditsPanel
    {
        private static readonly (string title, string by, string license)[] Music =
        {
            ("Fantasy Orchestral Theme", "Joth", "CC0"),
            ("Enchanted Festival", "Music by Matthew Pablo  ·  www.matthewpablo.com", "CC-BY 3.0"),
            ("Medieval: The Old Tower Inn", "RandomMind", "CC0"),
            ("Heartfelt Battle", "request", "CC0"),
            ("Determined Pursuit (epic orchestra loop)", "Emma_MA", "CC0"),
            ("The Final Battle", "skrjablin", "CC0"),
        };

        private const float Left = 180, Right = 1060, Top = 196;

        public static void Open(Transform layer, Action onClose)
        {
            var root = Ui.Rect(layer, "Credits").Fill();
            var dim = root.gameObject.AddComponent<Image>();
            dim.color = Kit.Night;   // 뒤의 로고 · PRESS ANY KEY가 비치면 글이 겹쳐 읽기 어렵다
            dim.raycastTarget = true;
            Kit.TitleBlock(root, L.T("title.credits"), null);

            bool closed = false;
            void Close()
            {
                if (closed)
                    return;
                closed = true;
                UnityEngine.Object.Destroy(root.gameObject);
                onClose?.Invoke();
            }

            // 왼쪽: 음악
            float y = Top;
            Heading(root, L.T("credits.music"), Left, y);
            y += 58;
            foreach (var (title, by, license) in Music)
            {
                Kit.Label(root, title, 25, Kit.Text).rectTransform.TopLeft(Left, y, 820, 34);
                Kit.Label(root, $"{by}   <color=#{ColorUtility.ToHtmlStringRGB(Kit.Gold)}>{license}</color>", 18, Kit.Dim, look: Kit.Look.Plain)
                    .rectTransform.TopLeft(Left, y + 36, 820, 26);
                y += 84;
            }
            Kit.Label(root, "opengameart.org", 17, Kit.Dim.WithAlpha(0.7f), look: Kit.Look.Plain).rectTransform.TopLeft(Left, y + 4, 820, 24);
            // 타격 이펙트 (에셋 스토어 표준 약관이라 표기 의무는 없지만 적는다)
            y += 62;
            Heading(root, L.T("credits.effects"), Left, y);
            y += 58;
            Entry(root, "Cartoon FX Remaster Free", "Jean Moreno (JMO)  ·  Unity Asset Store", y, Left);

            // 오른쪽: 효과음 · 글꼴 · 도구
            y = Top;
            Heading(root, L.T("credits.sound"), Right, y);
            y += 58;
            y = Entry(root, L.T("credits.original"), "GeneralUser GS  ·  S. Christian Collins", y);
            y += 34;
            Heading(root, L.T("credits.fonts"), Right, y);
            y += 58;
            y = Entry(root, "Pretendard", "Kil Hyung-jin  ·  SIL OFL 1.1", y);
            y = Entry(root, "Cinzel", "Natanael Gama  ·  SIL OFL 1.1", y);
            y += 34;
            Heading(root, L.T("credits.tools"), Right, y);
            y += 58;
            y = Entry(root, "Unity", "Unity Technologies", y);
            Entry(root, "Steamworks.NET", "Riley Labrecque  ·  MIT", y);

            // 아무 곳이나 누르면 닫힌다 (키 안내줄 · 제목 위도)
            var hit = Ui.Rect(root, "Hit").gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.rectTransform.Fill();
            var press = hit.gameObject.AddComponent<KitPress>();
            press.Run = Close;
            press.Label = Kit.Label(hit.transform, "", 1, Color.clear);
            Kit.KeyActions(root, null, new Kit.KeyAction { Cap = "Esc", Label = L.T("ui.close"), Key = Key.Escape, Primary = true, Run = Close });
        }

        private static void Heading(Transform root, string text, float x, float y)
        {
            Kit.Label(root, text, 22, Kit.Gold, spacing: 6).rectTransform.TopLeft(x, y, 600, 30);
            Kit.Hairline(root, x, y + 40, 640, 0.5f);
        }

        private static float Entry(Transform root, string name, string by, float y, float x = Right)
        {
            Kit.Label(root, name, 25, Kit.Text).rectTransform.TopLeft(x, y, 680, 34);
            Kit.Label(root, by, 18, Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(x, y + 36, 680, 26);
            return y + 84;
        }
    }
}
