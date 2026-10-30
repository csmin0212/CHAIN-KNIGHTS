using System;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>게임 설정 (PlayerPrefs). 소리 음량, 전체 화면, 해상도, 전투 제한 시간.</summary>
    public static class GameSettings
    {
        public static float MasterVolume { get => PlayerPrefs.GetFloat("volume.master", 1f); set => PlayerPrefs.SetFloat("volume.master", value); }
        public static float MusicVolume { get => PlayerPrefs.GetFloat("volume.music", 0.8f); set => PlayerPrefs.SetFloat("volume.music", value); }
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
    /// 설정 화면 (모달). 접수대의 설정 타일과 전투의 ≡ 버튼에서 연다.
    /// 소리 · 화면 · 전투 · 저장 네 묶음. 바꾸면 바로 적용되고 닫을 때 저장한다.
    /// </summary>
    public sealed class SettingsScreen
    {
        private readonly Action onClose;
        private readonly Action onResetSave;
        private readonly Action<string> toast;
        private RectTransform root;
        private bool confirmingReset;
        private Transform resetRow;

        public SettingsScreen(Action<string> toast, Action onClose, Action onResetSave = null)
        {
            this.toast = toast;
            this.onClose = onClose;
            this.onResetSave = onResetSave;
        }

        public RectTransform Build(Transform layer)
        {
            root = Ui.Rect(layer, "Settings").Fill();
            Ui.Backdrop(root, 0.72f, blockClicks: true);
            var panel = Ui.Frame(root, "Panel");
            ((RectTransform)panel.transform.parent).At(0.5f, 0.5f, 0, 0, 760, 760);
            var title = Ui.Heading(panel.transform, L.T("settings.title"), Ui.H2, Ui.GoldHi);
            title.rectTransform.TopLeft(28, 18, 300, 36);
            var close = Ui.FrameButton(panel.transform, L.T("settings.closeEsc"), Ui.Small, Close, out _);
            ((RectTransform)close.transform).TopRight(24, 22, 120, 36);
            Ui.Rule(panel.transform, 28, 66, 688);

            float y = 84;
            Ui.Section(panel.transform, L.T("settings.sound"), 28, y, 688); y += 34;
            Slider(panel.transform, L.T("settings.master"), y, GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; ApplyVolumes(); }); y += 46;
            Slider(panel.transform, L.T("settings.music"), y, GameSettings.MusicVolume, v => { GameSettings.MusicVolume = v; ApplyVolumes(); }); y += 46;
            Slider(panel.transform, L.T("settings.sfx"), y, GameSettings.SfxVolume, v => { GameSettings.SfxVolume = v; ApplyVolumes(); Sound.Play("sfx_button"); }); y += 56;

            Ui.Section(panel.transform, L.T("settings.screen"), 28, y, 688); y += 34;
            Row(panel.transform, L.T("settings.fullscreen"), y, () =>
            {
                var toggle = Ui.Chip(panel.transform, GameSettings.Fullscreen ? L.T("settings.on") : L.T("settings.off"), GameSettings.Fullscreen, () =>
                {
                    GameSettings.Fullscreen = !GameSettings.Fullscreen;
                    GameSettings.ApplyScreen();
                    Rebuild();
                }, 100, 34);
                return (RectTransform)toggle.transform;
            });
            y += 46;
            var resLabel = Ui.Label(panel.transform, L.T("settings.resolution"), Ui.Body, Ui.Text);
            resLabel.rectTransform.TopLeft(40, y + 4, 160, 30);
            float rx = 220;
            for (int i = 0; i < GameSettings.Resolutions.Length; i++)
            {
                int index = i;
                var (w, h) = GameSettings.Resolutions[i];
                bool on = GameSettings.ResolutionIndex == i || (GameSettings.ResolutionIndex < 0 && Screen.width == w && Screen.height == h);
                var chip = Ui.Chip(panel.transform, $"{w}×{h}", on, () =>
                {
                    GameSettings.ResolutionIndex = index;
                    GameSettings.ApplyScreen();
                    Rebuild();
                }, 96, 34);
                ((RectTransform)chip.transform).TopLeft(rx, y, 96, 34);
                rx += 102;
            }
            y += 56;

            Ui.Section(panel.transform, L.T("settings.battle"), 28, y, 688); y += 34;
            var timeLabel = Ui.Label(panel.transform, L.T("settings.planTime"), Ui.Body, Ui.Text);
            timeLabel.rectTransform.TopLeft(40, y + 4, 180, 30);
            rx = 220;
            foreach (int seconds in new[] { 20, 30, 45, 90 })
            {
                int captured = seconds;
                var chip = Ui.Chip(panel.transform, L.F("settings.seconds", seconds), GameSettings.PlanSeconds == seconds, () => { GameSettings.PlanSeconds = captured; Rebuild(); }, 80, 34);
                ((RectTransform)chip.transform).TopLeft(rx, y, 80, 34);
                rx += 86;
            }
            y += 46;
            var speedLabel = Ui.Label(panel.transform, L.T("settings.speed"), Ui.Body, Ui.Text);
            speedLabel.rectTransform.TopLeft(40, y + 4, 180, 30);
            rx = 220;
            foreach (var (name, speed) in new[] { (L.T("settings.speed.normal"), 1f), (L.T("settings.speed.fast"), 1.5f), (L.T("settings.speed.faster"), 2f) })
            {
                float captured = speed;
                var chip = Ui.Chip(panel.transform, name, Mathf.Approximately(GameSettings.BattleSpeed, speed), () => { GameSettings.BattleSpeed = captured; Rebuild(); }, 100, 34);
                ((RectTransform)chip.transform).TopLeft(rx, y, 100, 34);
                rx += 106;
            }
            y += 46;
            var langLabel = Ui.Label(panel.transform, L.T("settings.language"), Ui.Body, Ui.Text);
            langLabel.rectTransform.TopLeft(40, y + 4, 180, 30);
            rx = 220;
            foreach (var (code, name) in new[] { ("ko", "한국어"), ("en", "English") })
            {
                string captured = code;
                var chip = Ui.Chip(panel.transform, name, GameSettings.Language == code, () =>
                {
                    GameSettings.Language = captured;
                    GameSettings.ApplyLanguage();
                    Rebuild();
                    toast?.Invoke(captured == "ko" ? "한국어로 바꿨습니다. 다른 화면은 다시 열면 적용됩니다." : "Switched to English. Other screens update when reopened.");
                }, 110, 34);
                ((RectTransform)chip.transform).TopLeft(rx, y, 110, 34);
                rx += 116;
            }
            y += 50;
            var serverLabel = Ui.Label(panel.transform, L.T("settings.server"), Ui.Body, Ui.Text);
            serverLabel.rectTransform.TopLeft(40, y + 4, 180, 30);
            var serverBox = Ui.Box(panel.transform, "ServerField", Ui.Ink.WithAlpha(0.8f), 6);
            serverBox.rectTransform.TopLeft(220, y, 300, 36);
            var serverLine = Ui.Rect(serverBox.transform, "Line").gameObject.AddComponent<Image>();
            serverLine.sprite = UiSprites.Ring(1);
            serverLine.color = Ui.GoldDark;
            serverLine.rectTransform.Fill();
            serverLine.raycastTarget = false;
            var serverInput = serverBox.gameObject.AddComponent<InputField>();
            var serverText = Ui.Label(serverBox.transform, "", Ui.Small, Ui.Text, TextAnchor.MiddleLeft);
            serverText.rectTransform.Inset(12, 0, 12, 0);
            serverText.supportRichText = false;
            serverInput.textComponent = serverText;
            serverInput.characterLimit = 48;
            serverInput.text = GameSettings.ServerAddress;
            serverInput.caretColor = Ui.GoldHi;
            serverInput.onEndEdit.AddListener(value =>
            {
                if (value.Trim() == GameSettings.ServerAddress) return;
                GameSettings.ServerAddress = value.Trim();
                GameSettings.ServerAddressChanged?.Invoke();
            });
            var serverHint = Ui.Label(panel.transform, L.T("settings.serverHint"), Ui.Caption, Ui.Dim);
            serverHint.rectTransform.TopLeft(530, y + 2, 190, 34);
            y += 56;

            Ui.Section(panel.transform, L.T("settings.save"), 28, y, 688); y += 34;
            var saveNote = Ui.Label(panel.transform, L.T("settings.resetNote"), Ui.Small, Ui.Dim);
            saveNote.rectTransform.TopLeft(40, y + 6, 420, 24);
            resetRow = Ui.Rect(panel.transform, "ResetRow");
            ((RectTransform)resetRow).TopRight(28, y, 260, 40);
            BuildResetButton();
            y += 52;
            var quit = Ui.FrameButton(panel.transform, L.T("ui.quit"), Ui.Small, () => { GameSettings.Save(); Application.Quit(); }, out var quitLabel);
            quitLabel.color = Ui.Danger;
            ((RectTransform)quit.transform).BottomRight(28, 34, 120, 36);
            var hint = Ui.Label(panel.transform, L.T("settings.hint"), Ui.Caption, Ui.Dim.WithAlpha(0.8f), TextAnchor.LowerLeft);
            hint.rectTransform.Inset(28, 18, 28, 0);
            hint.rectTransform.anchorMax = new Vector2(1, 0);
            hint.rectTransform.offsetMax = new Vector2(-28, 40);

            root.gameObject.AddComponent<EscapeToClose>().OnEscape = Close;
            return root;
        }

        private void BuildResetButton()
        {
            Ui.Clear(resetRow);
            if (!confirmingReset)
            {
                var reset = Ui.FrameButton(resetRow, L.T("settings.reset"), Ui.Small, () => { confirmingReset = true; BuildResetButton(); }, out _);
                ((RectTransform)reset.transform).Fill();
                reset.interactable = onResetSave != null;
                return;
            }
            var yes = Ui.PrimaryButton(resetRow, L.T("settings.resetConfirm"), Ui.Small, () => { onResetSave?.Invoke(); }, out var yesLabel);
            yesLabel.color = Ui.Memo;
            yes.GetComponent<Image>().color = Ui.Wax;
            ((RectTransform)yes.transform).Fill(0, 0, 0.52f, 1);
            var no = Ui.FrameButton(resetRow, L.T("settings.cancel"), Ui.Small, () => { confirmingReset = false; BuildResetButton(); }, out _);
            ((RectTransform)no.transform).Fill(0.56f, 0, 1, 1);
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

        private static void Row(Transform panel, string label, float y, Func<RectTransform> control)
        {
            var text = Ui.Label(panel, label, Ui.Body, Ui.Text);
            text.rectTransform.TopLeft(40, y + 4, 160, 30);
            control().TopLeft(220, y, 100, 34);
        }

        /// <summary>슬라이더 한 줄: 이름 · 홈 · 손잡이 · 퍼센트.</summary>
        private static void Slider(Transform panel, string label, float y, float value, Action<float> onChange)
        {
            var text = Ui.Label(panel, label, Ui.Body, Ui.Text);
            text.rectTransform.TopLeft(40, y + 4, 160, 30);
            var slider = Ui.Rect(panel, label + "Slider").gameObject.AddComponent<Slider>();
            slider.GetComponent<RectTransform>().TopLeft(220, y + 8, 400, 22);
            var groove = Ui.Box(slider.transform, "Groove", Ui.Hex("#0B0C10"), 3);
            groove.rectTransform.Fill(0, 0.3f, 1, 0.7f);
            var line = Ui.Box(groove.transform, "Line", Ui.Line, 3);
            line.rectTransform.Fill();
            line.raycastTarget = false;
            var fillArea = Ui.Rect(slider.transform, "FillArea");
            fillArea.Fill(0, 0.3f, 1, 0.7f, 1);
            var fill = Ui.Box(fillArea, "Fill", Ui.Gold, 2);
            fill.rectTransform.Fill();
            fill.raycastTarget = false;
            var handleArea = Ui.Rect(slider.transform, "HandleArea");
            handleArea.Fill();
            var handle = Ui.Circle(handleArea, "Handle", Ui.GoldHi);
            handle.rectTransform.sizeDelta = new Vector2(22, 22);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.value = value;
            var percent = Ui.Number(panel, $"{Mathf.RoundToInt(value * 100)}%", Ui.Body, Ui.GoldHi, TextAnchor.MiddleRight);
            percent.rectTransform.TopLeft(636, y + 4, 80, 30);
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
