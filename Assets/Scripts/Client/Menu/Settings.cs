using System;
using System.Linq;
using ChainKnights.Client.UI;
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
        public static bool TutorialDone { get => PlayerPrefs.GetInt("tutorial.done", 0) == 1; set => PlayerPrefs.SetInt("tutorial.done", value ? 1 : 0); }

        public static readonly (int w, int h)[] Resolutions = { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440), (3840, 2160) };

        /// <summary>시작할 때 저장된 설정을 적용한다.</summary>
        public static void ApplyAll()
        {
            Sound.ApplyVolumes(MasterVolume, MusicVolume, SfxVolume);
            ApplyScreen();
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
            var title = Ui.Heading(panel.transform, "설정", Ui.H2, Ui.GoldHi);
            title.rectTransform.TopLeft(28, 18, 300, 36);
            var close = Ui.FrameButton(panel.transform, "닫기  Esc", Ui.Small, Close, out _);
            ((RectTransform)close.transform).TopRight(24, 22, 120, 36);
            Ui.Rule(panel.transform, 28, 66, 688);

            float y = 84;
            Ui.Section(panel.transform, "소리", 28, y, 688); y += 34;
            Slider(panel.transform, "전체", y, GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; ApplyVolumes(); }); y += 46;
            Slider(panel.transform, "음악", y, GameSettings.MusicVolume, v => { GameSettings.MusicVolume = v; ApplyVolumes(); }); y += 46;
            Slider(panel.transform, "효과음", y, GameSettings.SfxVolume, v => { GameSettings.SfxVolume = v; ApplyVolumes(); Sound.Play("sfx_button"); }); y += 56;

            Ui.Section(panel.transform, "화면", 28, y, 688); y += 34;
            Row(panel.transform, "전체 화면", y, () =>
            {
                var toggle = Ui.Chip(panel.transform, GameSettings.Fullscreen ? "켜짐" : "꺼짐", GameSettings.Fullscreen, () =>
                {
                    GameSettings.Fullscreen = !GameSettings.Fullscreen;
                    GameSettings.ApplyScreen();
                    Rebuild();
                }, 100, 34);
                return (RectTransform)toggle.transform;
            });
            y += 46;
            var resLabel = Ui.Label(panel.transform, "해상도", Ui.Body, Ui.Text);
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

            Ui.Section(panel.transform, "전투", 28, y, 688); y += 34;
            var timeLabel = Ui.Label(panel.transform, "카드 고르는 시간", Ui.Body, Ui.Text);
            timeLabel.rectTransform.TopLeft(40, y + 4, 180, 30);
            rx = 220;
            foreach (int seconds in new[] { 20, 30, 45, 90 })
            {
                int captured = seconds;
                var chip = Ui.Chip(panel.transform, $"{seconds}초", GameSettings.PlanSeconds == seconds, () => { GameSettings.PlanSeconds = captured; Rebuild(); }, 80, 34);
                ((RectTransform)chip.transform).TopLeft(rx, y, 80, 34);
                rx += 86;
            }
            y += 46;
            var speedLabel = Ui.Label(panel.transform, "연출 속도", Ui.Body, Ui.Text);
            speedLabel.rectTransform.TopLeft(40, y + 4, 180, 30);
            rx = 220;
            foreach (var (name, speed) in new[] { ("보통", 1f), ("빠름", 1.5f), ("매우 빠름", 2f) })
            {
                float captured = speed;
                var chip = Ui.Chip(panel.transform, name, Mathf.Approximately(GameSettings.BattleSpeed, speed), () => { GameSettings.BattleSpeed = captured; Rebuild(); }, 100, 34);
                ((RectTransform)chip.transform).TopLeft(rx, y, 100, 34);
                rx += 106;
            }
            y += 56;

            Ui.Section(panel.transform, "저장", 28, y, 688); y += 34;
            var saveNote = Ui.Label(panel.transform, "카드, 덱, 깬 의뢰가 모두 지워지고 처음부터 시작합니다.", Ui.Small, Ui.Dim);
            saveNote.rectTransform.TopLeft(40, y + 6, 420, 24);
            resetRow = Ui.Rect(panel.transform, "ResetRow");
            ((RectTransform)resetRow).TopRight(28, y, 260, 40);
            BuildResetButton();
            y += 52;
            var quit = Ui.FrameButton(panel.transform, "게임 종료", Ui.Small, () => { GameSettings.Save(); Application.Quit(); }, out var quitLabel);
            quitLabel.color = Ui.Danger;
            ((RectTransform)quit.transform).BottomRight(28, 34, 120, 36);
            var hint = Ui.Label(panel.transform, "설정은 바꾸는 즉시 적용되고 닫을 때 저장됩니다.", Ui.Caption, Ui.Dim.WithAlpha(0.8f), TextAnchor.LowerLeft);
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
                var reset = Ui.FrameButton(resetRow, "저장 초기화", Ui.Small, () => { confirmingReset = true; BuildResetButton(); }, out _);
                ((RectTransform)reset.transform).Fill();
                reset.interactable = onResetSave != null;
                return;
            }
            var yes = Ui.PrimaryButton(resetRow, "정말 지우기", Ui.Small, () => { onResetSave?.Invoke(); }, out var yesLabel);
            yesLabel.color = Ui.Memo;
            yes.GetComponent<Image>().color = Ui.Wax;
            ((RectTransform)yes.transform).Fill(0, 0, 0.52f, 1);
            var no = Ui.FrameButton(resetRow, "취소", Ui.Small, () => { confirmingReset = false; BuildResetButton(); }, out _);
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
