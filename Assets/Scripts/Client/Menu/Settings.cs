using System;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>게임 설정 (PlayerPrefs). 소리 음량, 전체 화면, 해상도, 전투 제한 시간.</summary>
    public static class GameSettings
    {
        public static float MasterVolume { get => PlayerPrefs.GetFloat("volume.master", 1f); set => PlayerPrefs.SetFloat("volume.master", value); }
        // 웹은 브라우저 소리가 그대로 커서 처음 음악을 절반으로 (설정에서 올릴 수 있다)
        public static float MusicVolume { get => PlayerPrefs.GetFloat("volume.music", Web.WebBridge.IsWeb ? 0.4f : 0.8f); set => PlayerPrefs.SetFloat("volume.music", value); }
        public static float SfxVolume { get => PlayerPrefs.GetFloat("volume.sfx", 1f); set => PlayerPrefs.SetFloat("volume.sfx", value); }
        public static bool Fullscreen { get => PlayerPrefs.GetInt("screen.fullscreen", Screen.fullScreen ? 1 : 0) == 1; set => PlayerPrefs.SetInt("screen.fullscreen", value ? 1 : 0); }
        public static int ResolutionIndex { get => PlayerPrefs.GetInt("screen.resolution", -1); set => PlayerPrefs.SetInt("screen.resolution", value); }
        /// <summary>카드를 고르는 제한 시간 (초). 원작은 20초. 느긋하게 하고 싶으면 늘린다.</summary>
        public static int PlanSeconds { get => PlayerPrefs.GetInt("battle.planSeconds", 20); set => PlayerPrefs.SetInt("battle.planSeconds", value); }
        /// <summary>연출 속도 배율 (1 = 보통, 1.5 = 빠름).</summary>
        public static float BattleSpeed { get => PlayerPrefs.GetFloat("battle.speed", 1f); set => PlayerPrefs.SetFloat("battle.speed", value); }
        /// <summary>처음 전투에서 안내를 보여줬는지.</summary>
        /// <summary>언어 코드 (ko, en). 바꾸면 화면을 다시 그려야 한다.</summary>
        public static string Language { get => PlayerPrefs.GetString("language", "ko"); set => PlayerPrefs.SetString("language", value); }

        /// <summary>광장 서버 주소 ("주소:포트"). 비우면 혼자 광장.</summary>
        public static string ServerAddress { get => PlayerPrefs.GetString("server.address", "127.0.0.1:8080"); set => PlayerPrefs.SetString("server.address", value); }
        /// <summary>설정에서 서버 주소를 바꿨을 때. 광장이 바로 다시 붙는다.</summary>
        public static Action ServerAddressChanged;
        /// <summary>체험 모드(-festival): 손님이 게임을 끌 수 없게 「게임 종료」를 숨긴다 (진행 요원은 Alt+F4).</summary>
        public static bool Kiosk;

        public static bool TutorialDone { get => PlayerPrefs.GetInt("tutorial.done", 0) == 1; set => PlayerPrefs.SetInt("tutorial.done", value ? 1 : 0); }

        public static readonly (int w, int h)[] Resolutions = { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440), (3840, 2160) };

        /// <summary>시작할 때 저장된 설정을 적용한다.</summary>
        public static void ApplyAll()
        {
            Sound.ApplyVolumes(MasterVolume, MusicVolume, SfxVolume);
            ApplyScreen();
            ApplyLanguage();
        }

        /// <summary>Assets/Resources/Text/strings.{lang}.json 을 읽어 문자열 테이블에 얹는다. ko는 코드의 기본표.</summary>
        public static void ApplyLanguage()
        {
            string lang = Language;
            // 확인용 실행: -lang en 으로 언어를 강제한다
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-lang");
            if (at >= 0 && at + 1 < args.Length)
                lang = args[at + 1];
            if (lang == "ko")
            {
                L.Use("ko", null);
                return;
            }
            var asset = Resources.Load<TextAsset>($"Text/strings.{lang}");
            if (asset == null)
            {
                L.Use("ko", null);
                return;
            }
            var table = new System.Collections.Generic.Dictionary<string, string>();
            // JSON은 평평한 {"key": "value"} 만 쓴다. 의존성 없이 직접 읽는다.
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(asset.text, "\"((?:[^\"\\\\]|\\\\.)*)\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
                table[m.Groups[1].Value] = System.Text.RegularExpressions.Regex.Unescape(m.Groups[2].Value);
            L.Use(lang, table);
        }

        public static void ApplyScreen()
        {
            if (Web.WebBridge.IsWeb)
                return; // 웹은 브라우저 창 크기를 따른다 (전체 화면은 페이지 단추)
            int index = ResolutionIndex;
            if (index >= 0 && index < Resolutions.Length)
            {
                var (w, h) = Resolutions[index];
                Screen.SetResolution(w, h, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            }
            else
            {
                Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            }
        }

        public static void Save() => PlayerPrefs.Save();
    }

    /// <summary>
    /// 설정 화면 (모달) 리링크풍. 접수대의 설정 띠와 전투 일시정지에서 연다.
    /// 어두운 유리 판에 소리 · 화면 · 전투 · 저장 네 묶음 (하늘색 소제목 + 사라지는 실선). 고르는 칸은 육각 알약,
    /// 음량은 하늘색 막대와 마름모 손잡이. 바꾸면 바로 적용되고 닫을 때 저장한다.
    /// </summary>
    public sealed class SettingsScreen
    {
        private const float W = 880, H = 900, LabelX = 52, ControlX = 300;

        private readonly Action onClose;
        private readonly Action onResetSave;
        private readonly Action<string> toast;
        private RectTransform root;
        private bool confirmingReset;
        private RectTransform resetRow;

        public SettingsScreen(Action<string> toast, Action onClose, Action onResetSave = null)
        {
            this.toast = toast;
            this.onClose = onClose;
            this.onResetSave = onResetSave;
        }

        public RectTransform Build(Transform layer)
        {
            root = Ui.Rect(layer, "Settings").Fill();
            var dim = Ui.Rect(root, "Dim").gameObject.AddComponent<Image>();
            dim.color = Kit.Night.WithAlpha(0.75f);
            dim.rectTransform.Fill();
            var panel = Kit.Glass(root, "Panel", W, H);
            panel.color = Ui.Hex("#0C1424").WithAlpha(0.94f);
            panel.rectTransform.At(0.5f, 0.5f, 0, 0, W, H);
            var t = panel.transform;

            // 머리: 작은 문장 + 제목 + 영문 + 오른쪽 닫기 키
            Kit.Emblem(t, 52).rectTransform.TopLeft(30, 18, 52, 52);
            Kit.Label(t, L.T("settings.title"), 34, Kit.Text).rectTransform.TopLeft(96, 18, 300, 52);
            Kit.Label(t, "OPTIONS", 16, Kit.Gold, face: Kit.Face.Title, spacing: 30).rectTransform.TopLeft(96 + 110, 30, 200, 30);
            CloseKey(t);
            Kit.Hairline(t, 30, 82, W - 60, 0.6f);

            float y = 100;
            Heading(t, L.T("settings.sound"), y); y += 46;
            Slider(t, L.T("settings.master"), y, GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; ApplyVolumes(); }); y += 48;
            Slider(t, L.T("settings.music"), y, GameSettings.MusicVolume, v => { GameSettings.MusicVolume = v; ApplyVolumes(); }); y += 48;
            Slider(t, L.T("settings.sfx"), y, GameSettings.SfxVolume, v => { GameSettings.SfxVolume = v; ApplyVolumes(); Sound.Play("sfx_button"); }); y += 58;

            Heading(t, L.T("settings.screen"), y); y += 46;
            Pills(t, L.T("settings.fullscreen"), y, new[] { (L.T("settings.on"), GameSettings.Fullscreen, (Action)(() => SetFullscreen(true))), (L.T("settings.off"), !GameSettings.Fullscreen, (Action)(() => SetFullscreen(false))) });
            y += 48;
            var resolutions = GameSettings.Resolutions.Select((r, i) =>
            {
                bool on = GameSettings.ResolutionIndex == i || (GameSettings.ResolutionIndex < 0 && Screen.width == r.w && Screen.height == r.h);
                int index = i;
                // 짧은 이름 (720p · 1080p · 4K): 다섯 개가 판 폭에 들어가게
                string name = r.h >= 2160 ? "4K" : $"{r.h}p";
                return (name, on, (Action)(() =>
                {
                    GameSettings.ResolutionIndex = index;
                    GameSettings.ApplyScreen();
                    Rebuild();
                }));
            }).ToArray();
            Pills(t, L.T("settings.resolution"), y, resolutions);
            y += 58;

            Heading(t, L.T("settings.battle"), y); y += 46;
            Pills(t, L.T("settings.planTime"), y, new[] { 20, 30, 45, 90 }.Select(seconds =>
                (L.F("settings.seconds", seconds), GameSettings.PlanSeconds == seconds, (Action)(() => { GameSettings.PlanSeconds = seconds; Rebuild(); }))).ToArray());
            y += 48;
            Pills(t, L.T("settings.speed"), y, new[] { ("settings.speed.normal", 1f), ("settings.speed.fast", 1.5f), ("settings.speed.faster", 2f) }.Select(s =>
                (L.T(s.Item1), Mathf.Approximately(GameSettings.BattleSpeed, s.Item2), (Action)(() => { GameSettings.BattleSpeed = s.Item2; Rebuild(); }))).ToArray());
            y += 48;
            Pills(t, L.T("settings.language"), y, new[] { ("ko", "한국어"), ("en", "English") }.Select(lang =>
                (lang.Item2, GameSettings.Language == lang.Item1, (Action)(() =>
                {
                    GameSettings.Language = lang.Item1;
                    GameSettings.ApplyLanguage();
                    Rebuild();
                    toast?.Invoke(L.T("settings.languageChanged"));
                }))).ToArray());
            y += 48;
            ServerField(t, y);
            y += 60;

            Heading(t, L.T("settings.save"), y); y += 46;
            var note = Kit.Label(t, L.T("settings.resetNote"), 19, Kit.Dim, TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
            note.textWrappingMode = TextWrappingModes.Normal;
            note.rectTransform.TopLeft(LabelX, y + 4, 470, 56);
            resetRow = Ui.Rect(t, "ResetRow");
            resetRow.TopRight(30, y, 320, 50);
            BuildResetButton();

            // 아래: 게임 종료 (체험 모드에는 없다)
            Kit.Hairline(t, 30, H - 74, W - 60, 0.3f);
            if (!GameSettings.Kiosk && !Web.WebBridge.IsWeb) // 웹은 탭을 닫으면 끝
                Band(t, L.T("ui.quit"), Kit.Navy, Ui.Hex("#F3A79C"), () => { GameSettings.Save(); Application.Quit(); }).TopRight(30, H - 64, 200, 46);

            root.gameObject.AddComponent<EscapeToClose>().OnEscape = Close;
            return root;
        }

        private void SetFullscreen(bool on)
        {
            if (GameSettings.Fullscreen == on)
                return;
            GameSettings.Fullscreen = on;
            GameSettings.ApplyScreen();
            Rebuild();
        }

        /// <summary>오른쪽 위 "Esc 닫기": 누를 수 있는 키 모양.</summary>
        private void CloseKey(Transform t)
        {
            var holder = Ui.Rect(t, "Close").gameObject.AddComponent<Image>();
            holder.color = Color.clear;
            holder.rectTransform.TopRight(30, 26, 140, 40);
            var cap = Ui.Rect(holder.transform, "Cap").gameObject.AddComponent<Image>();
            cap.sprite = KitArt.Outline(48, 31, 15.5f, 2);
            cap.color = Color.white.WithAlpha(0.8f);
            cap.raycastTarget = false;
            cap.rectTransform.TopLeft(0, 4, 48, 31);
            Kit.Label(cap.transform, "Esc", 14, Kit.Text, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain).rectTransform.Fill();
            var label = Kit.Label(holder.transform, L.T("settings.close"), 20, Kit.Text, look: Kit.Look.Plain);
            label.rectTransform.TopLeft(58, 0, 82, 40);
            var press = holder.gameObject.AddComponent<KitPress>();
            press.Label = label;
            press.Run = Close;
        }

        /// <summary>판 안 소제목: 하늘색 글자 + 아래 사라지는 실선.</summary>
        private static void Heading(Transform t, string text, float y)
        {
            Kit.Label(t, text, 21, Kit.Cyan).rectTransform.TopLeft(30, y, 300, 30);
            Kit.Hairline(t, 30, y + 34, W - 60, 0.4f);
        }

        /// <summary>이름 + 육각 알약 여러 개 (고른 것은 하늘색).</summary>
        private static void Pills(Transform t, string label, float y, (string text, bool on, Action run)[] items)
        {
            Kit.Label(t, label, 21, Kit.Text, look: Kit.Look.Plain).rectTransform.TopLeft(LabelX, y, 240, 38);
            float x = ControlX;
            foreach (var (text, on, run) in items)
            {
                var pill = Kit.PillTab(t, text, on, on ? null : run, height: 36);
                pill.TopLeft(x, y + 1, pill.sizeDelta.x, 36);
                x += pill.sizeDelta.x + 6;
            }
        }

        /// <summary>광장 서버 주소: 유리 칸에 밑줄, TMP 입력. 바꾸면 바로 다시 연결.</summary>
        private static void ServerField(Transform t, float y)
        {
            Kit.Label(t, L.T("settings.server"), 21, Kit.Text, look: Kit.Look.Plain).rectTransform.TopLeft(LabelX, y, 240, 38);
            var box = Ui.Rect(t, "ServerField").gameObject.AddComponent<Image>();
            box.color = Kit.Night.WithAlpha(0.8f);
            box.rectTransform.TopLeft(ControlX, y, 300, 38);
            var line = Ui.Rect(box.transform, "Line").gameObject.AddComponent<Image>();
            line.color = Kit.Cyan.WithAlpha(0.6f);
            line.raycastTarget = false;
            line.rectTransform.Fill(0, 0, 1, 0);
            line.rectTransform.offsetMax = new Vector2(0, 1);
            var area = Ui.Rect(box.transform, "Area");
            area.Inset(12, 2, 12, 2);
            area.gameObject.AddComponent<RectMask2D>();
            var text = Kit.Label(area, "", 19, Kit.Text, look: Kit.Look.Plain);
            text.rectTransform.Fill();
            text.richText = false;
            var input = box.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.fontAsset = text.font;
            input.pointSize = 19;
            input.characterLimit = 48;
            input.caretColor = Kit.Cyan;
            input.customCaretColor = true;
            input.selectionColor = Kit.Sky.WithAlpha(0.4f);
            input.text = GameSettings.ServerAddress;
            input.onEndEdit.AddListener(value =>
            {
                if (value.Trim() == GameSettings.ServerAddress) return;
                GameSettings.ServerAddress = value.Trim();
                GameSettings.ServerAddressChanged?.Invoke();
            });
            Kit.Label(t, L.T("settings.serverHint"), 16, Kit.Dim, look: Kit.Look.Plain).rectTransform.TopLeft(ControlX + 316, y, W - ControlX - 346, 38);
        }

        /// <summary>왼쪽이 뾰족한 작은 띠 버튼 (남색, 결정이면 붉은 밀랍색).</summary>
        private static RectTransform Band(Transform t, string text, Color fill, Color ink, Action run)
        {
            var band = Ui.Rect(t, "Band").gameObject.AddComponent<Image>();
            band.sprite = KitArt.Chevron(200, 46, 16, (0, 0.95f), (1, 0.6f));
            band.color = fill;
            var label = Kit.Label(band.transform, text, 19, ink, TextAlignmentOptions.Center, look: Kit.Look.Plain);
            label.rectTransform.Fill();
            label.rectTransform.offsetMin = new Vector2(14, 0);
            var press = band.gameObject.AddComponent<KitPress>();
            press.Label = label;
            press.Rest = ink;
            press.Hover = Color.white;
            press.Run = run;
            return band.rectTransform;
        }

        /// <summary>저장 초기화: 남색 띠 → 누르면 붉은 "정말 지우기"와 남색 "취소" 두 띠로.</summary>
        private void BuildResetButton()
        {
            Ui.Clear(resetRow);
            if (!confirmingReset)
            {
                var reset = Band(resetRow, L.T("settings.reset"), onResetSave != null ? Kit.Navy : Ui.Hex("#2A2F3A"), onResetSave != null ? Kit.Text : Kit.Dim,
                    () => { if (onResetSave == null) return; confirmingReset = true; BuildResetButton(); });
                reset.TopRight(0, 2, 200, 46);
                return;
            }
            Band(resetRow, L.T("settings.cancel"), Kit.Navy, Kit.Text, () => { confirmingReset = false; BuildResetButton(); }).TopRight(0, 2, 140, 46);
            Band(resetRow, L.T("settings.resetConfirm"), Kit.Wax, Color.white, () => onResetSave?.Invoke()).TopRight(150, 2, 170, 46);
        }

        private void Rebuild()
        {
            var layer = root.parent;
            UnityEngine.Object.Destroy(root.gameObject);
            Build(layer);
        }

        private void ApplyVolumes() => Sound.ApplyVolumes(GameSettings.MasterVolume, GameSettings.MusicVolume, GameSettings.SfxVolume);

        private void Close()
        {
            GameSettings.Save();
            UnityEngine.Object.Destroy(root.gameObject);
            onClose?.Invoke();
        }

        /// <summary>음량 한 줄: 이름 · 옅은 홈 위 하늘색 막대 · 흰 마름모 손잡이 · 퍼센트.</summary>
        private static void Slider(Transform t, string label, float y, float value, Action<float> onChange)
        {
            Kit.Label(t, label, 21, Kit.Text, look: Kit.Look.Plain).rectTransform.TopLeft(LabelX, y, 240, 38);
            var slider = Ui.Rect(t, label + "Slider").gameObject.AddComponent<Slider>();
            ((RectTransform)slider.transform).TopLeft(ControlX + 6, y + 8, 440, 22);
            var hit = slider.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var groove = Ui.Rect(slider.transform, "Groove").gameObject.AddComponent<Image>();
            groove.color = Kit.Edge.WithAlpha(0.2f);
            groove.raycastTarget = false;
            groove.rectTransform.Fill(0, 0.5f, 1, 0.5f);
            groove.rectTransform.offsetMin = new Vector2(0, -2);
            groove.rectTransform.offsetMax = new Vector2(0, 2);
            var fillArea = Ui.Rect(slider.transform, "FillArea");
            fillArea.Fill(0, 0.5f, 1, 0.5f);
            fillArea.offsetMin = new Vector2(0, -2);
            fillArea.offsetMax = new Vector2(0, 2);
            var fill = Ui.Rect(fillArea, "Fill").gameObject.AddComponent<Image>();
            fill.color = Kit.Cyan;
            fill.raycastTarget = false;
            fill.rectTransform.Fill();
            var handleArea = Ui.Rect(slider.transform, "HandleArea");
            handleArea.Fill();
            var handle = Ui.Rect(handleArea, "Handle").gameObject.AddComponent<Image>();
            handle.color = Color.white;
            handle.rectTransform.sizeDelta = new Vector2(16, 16);
            handle.rectTransform.localEulerAngles = new Vector3(0, 0, 45);
            var glow = Ui.Rect(handle.transform, "Glow").gameObject.AddComponent<Image>();
            glow.sprite = KitArt.Glow;
            glow.color = Kit.Cyan.WithAlpha(0.6f);
            glow.raycastTarget = false;
            glow.rectTransform.At(0.5f, 0.5f, 0, 0, 46, 46);
            glow.transform.SetAsFirstSibling();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.value = value;
            var percent = Kit.Label(t, $"{Mathf.RoundToInt(value * 100)}%", 22, Kit.Text, TextAlignmentOptions.MidlineRight);
            percent.rectTransform.TopLeft(ControlX + 460, y, 90, 38);
            slider.onValueChanged.AddListener(v =>
            {
                percent.text = $"{Mathf.RoundToInt(v * 100)}%";
                onChange(v);
            });
        }
    }

    /// <summary>Esc를 누르면 닫는다.</summary>
    public sealed class EscapeToClose : MonoBehaviour
    {
        public Action OnEscape;

        private void Update()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                OnEscape?.Invoke();
        }
    }
}
