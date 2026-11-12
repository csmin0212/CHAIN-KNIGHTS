using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 몽키 테스트 (-soak 폴더 [-minutes 분], 체험 모드로 돈다). 손님처럼 아무 키나 누르고 아무 데나 누르며 카드를 끌어 놓는다.
    /// 예외 · 되돌리기 · 같은 화면에서 2분 넘게 안 움직이는 것(멈춤)을 폴더의 soak.log에 남기고, 그때마다 화면을 찍는다.
    /// 내 저장과 설정은 건드리지 않는다 (체험 모드 + 설정 창은 누르지 않고 닫으며, 끝날 때 설정 값을 되돌린다).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private void StartSoakIfRequested()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-soak");
            if (index < 0 || index + 1 >= args.Length)
                return;
            int minutesAt = Array.IndexOf(args, "-minutes");
            float minutes = minutesAt >= 0 && minutesAt + 1 < args.Length && float.TryParse(args[minutesAt + 1], out float m) ? m : 30;
            Application.runInBackground = true;
            var runner = new GameObject("Soak").AddComponent<SoakRunner>();
            runner.Begin(this, args[index + 1], minutes);
        }

        private sealed class SoakRunner : MonoBehaviour
        {
            private BattleScreen screen;
            private string folder;
            private float endAt;
            private Keyboard keyboard;
            private readonly System.Random random = new System.Random(Environment.TickCount);
            private StreamWriter log;
            private string lastState;
            private float stateSince;
            private int actions, stalls, recovers, shots;
            // 시작 때의 설정 값 (끝날 때 되돌린다). 저장 모양이 키마다 달라 셋으로 나눈다
            private readonly Dictionary<string, float> floatPrefs = new Dictionary<string, float>();
            private readonly Dictionary<string, int> intPrefs = new Dictionary<string, int>();
            private readonly Dictionary<string, string> stringPrefs = new Dictionary<string, string>();
            private static readonly string[] FloatKeys = { "volume.master", "volume.music", "volume.sfx", "battle.speed", "town.zoom" };
            private static readonly string[] IntKeys = { "screen.fullscreen", "screen.resolution", "battle.planSeconds", "tutorial.done" };
            private static readonly string[] StringKeys = { "language", "server.address", "plaza.recent" };

            private static readonly Key[] Common = { Key.E, Key.E, Key.E, Key.Enter, Key.Enter, Key.Space, Key.Space };
            private static readonly Key[] Rare =
            {
                Key.Escape, Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
                Key.Q, Key.Tab, Key.H, Key.M, Key.A, Key.D, Key.Minus, Key.Equals, Key.Backspace,
            };
            private static readonly Key[] Walk = { Key.W, Key.A, Key.S, Key.D };

            public void Begin(BattleScreen target, string outputFolder, float minutes)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                log = new StreamWriter(Path.Combine(folder, "soak.log"), false) { AutoFlush = true };
                endAt = Time.unscaledTime + minutes * 60f;
                foreach (var key in FloatKeys.Where(PlayerPrefs.HasKey))
                    floatPrefs[key] = PlayerPrefs.GetFloat(key);
                foreach (var key in IntKeys.Where(PlayerPrefs.HasKey))
                    intPrefs[key] = PlayerPrefs.GetInt(key);
                foreach (var key in StringKeys.Where(PlayerPrefs.HasKey))
                    stringPrefs[key] = PlayerPrefs.GetString(key);
                keyboard = InputSystem.AddDevice<Keyboard>("SoakKeyboard");
                Application.logMessageReceived += OnLog;
                Write($"start {minutes} min");
                StartCoroutine(Run());
            }

            private void OnLog(string condition, string stack, LogType type)
            {
                if (type == LogType.Exception)
                {
                    Write("EXCEPTION " + condition + " | " + (stack ?? "").Split('\n').FirstOrDefault());
                    Shot("exception");
                }
                else if (condition.StartsWith("[safety] recover"))
                {
                    recovers++;
                    Write(condition);
                }
            }

            private void Write(string line)
            {
                try { log?.WriteLine($"[{DateTime.Now:HH:mm:ss}] {line}"); } catch (Exception) { }
            }

            private void Shot(string tag)
            {
                if (shots >= 60)
                    return;
                shots++;
                try { ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{shots:000}_{tag}.png")); } catch (Exception) { }
            }

            /// <summary>지금 화면을 한 줄로 (이게 2분 동안 그대로면 멈춘 것으로 본다).</summary>
            private string State()
            {
                var s = screen;
                return $"title={s.atTitle} town={(s.lobbyActive ? s.townMapId : "-")} pos={(s.lobbyActive ? ((int)(s.lobbyPos.x / 200)) + "," + ((int)(s.lobbyPos.y / 200)) : "-")} "
                    + $"battle={(s.session != null ? s.session.Turn + "/" + s.session.Phase : "-")} resolving={s.resolving} dialogue={(s.dialogue != null)} prose={s.proseOpen} "
                    + $"dream={s.dreamActive} tip={s.tutorialHold} rules={(s.rulesPanel != null)} settings={s.settingsOpen}"
                    + (s.lobbyActive ? $" chat={(s.lobbyChatInput != null && s.lobbyChatInput.isFocused)} travel={s.lobbyTraveling} menu={(s.lobbyMenu != null)} list={(s.townList != null)} map={(s.worldMap != null)} near={s.lobbyNear?.Key ?? "-"}" : "");
            }

            private IEnumerator Run()
            {
                yield return new WaitForSecondsRealtime(2f);
                float reportAt = Time.unscaledTime + 60;
                stateSince = Time.unscaledTime;
                while (Time.unscaledTime < endAt)
                {
                    keyboard.MakeCurrent();
                    // 설정 창은 누르지 않고 닫는다 (내 PC 설정이 바뀌지 않게)
                    if (screen.settingsOpen)
                    {
                        yield return Tap(Key.Escape);
                        continue;
                    }
                    int roll = random.Next(100);
                    if (roll < 45)
                        yield return Tap(Common[random.Next(Common.Length)]);
                    else if (roll < 63)
                        yield return Tap(Rare[random.Next(Rare.Length)]);
                    else if (roll < 75 && screen.lobbyActive)
                    {
                        // 반쯤은 길 안내 화살표 쪽으로 (그래야 손님 동선 끝까지 간다), 나머지는 아무 데로
                        if (random.Next(10) < 6)
                            yield return WalkToObjective();
                        else
                            yield return Hold(Walk[random.Next(Walk.Length)], 0.3f + (float)random.NextDouble() * 1.4f);
                    }
                    else if (roll < 88)
                        ClickSomething();
                    else if (roll < 94)
                        DragCard();
                    else if (roll < 96)
                        InputSystem.QueueTextEvent(keyboard, "가렌이사ab"[random.Next(6)]);
                    else
                        yield return new WaitForSecondsRealtime(0.5f + (float)random.NextDouble() * 2f);
                    actions++;
                    yield return new WaitForSecondsRealtime(0.05f + (float)random.NextDouble() * 0.25f);

                    string state = State();
                    if (state != lastState)
                    {
                        lastState = state;
                        stateSince = Time.unscaledTime;
                    }
                    else if (Time.unscaledTime - stateSince > 120)
                    {
                        stalls++;
                        Write("STALL 120s " + state);
                        Shot("stall");
                        stateSince = Time.unscaledTime;
                    }
                    if (Time.unscaledTime > reportAt)
                    {
                        reportAt = Time.unscaledTime + 60;
                        Write($"alive actions={actions} exceptions={screen.exceptionCount} recovers={recovers} stalls={stalls} | {state}");
                    }
                }
                Write($"END actions={actions} exceptions={screen.exceptionCount} recovers={recovers} stalls={stalls}");
                Finish();
            }

            private IEnumerator Tap(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }

            private IEnumerator WalkToObjective()
            {
                var point = screen.ObjectivePoint(out _);
                if (!point.HasValue)
                {
                    yield return Hold(Walk[random.Next(Walk.Length)], 0.5f);
                    yield break;
                }
                var delta = point.Value - screen.lobbyPos;
                if (delta.magnitude < 90)
                {
                    yield return Tap(Key.E);
                    yield break;
                }
                var keys = new List<Key>();
                if (Mathf.Abs(delta.x) > 40)
                    keys.Add(delta.x > 0 ? Key.D : Key.A);
                if (Mathf.Abs(delta.y) > 40)
                    keys.Add(delta.y > 0 ? Key.W : Key.S);
                if (random.Next(3) == 0)
                    keys.Add(Key.LeftShift);
                yield return Hold(keys.ToArray(), 0.5f + (float)random.NextDouble());
            }

            private IEnumerator Hold(Key key, float seconds) => Hold(new[] { key }, seconds);

            private IEnumerator Hold(Key[] keys, float seconds)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                yield return new WaitForSecondsRealtime(seconds);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }

            /// <summary>보이는 누를 것 중 하나를 진짜 클릭과 같은 길(포인터 클릭 이벤트)로 누른다. 설정 창 안은 빼고.</summary>
            private void ClickSomething()
            {
                var targets = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                    .Where(b => b is IPointerClickHandler && b.isActiveAndEnabled && !InSettings(b.transform) && b.name != "Quit")
                    .ToList();
                if (targets.Count == 0 || EventSystem.current == null)
                    return;
                var target = targets[random.Next(targets.Count)];
                var data = new PointerEventData(EventSystem.current)
                {
                    button = random.Next(10) == 0 ? PointerEventData.InputButton.Right : PointerEventData.InputButton.Left,
                    position = RectTransformUtility.WorldToScreenPoint(null, target.transform.position),
                };
                ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerClickHandler);
                ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerExitHandler);
            }

            private static bool InSettings(Transform t)
            {
                for (; t != null; t = t.parent)
                    if (t.name.IndexOf("Settings", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                return false;
            }

            /// <summary>손패 카드 하나를 끌어 아무 데나 놓는다 (적 위 · 위쪽 · 손패 안).</summary>
            private void DragCard()
            {
                var lifts = FindObjectsByType<HoverLift>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled).ToList();
                if (lifts.Count == 0 || EventSystem.current == null)
                    return;
                var lift = lifts[random.Next(lifts.Count)];
                var start = (Vector2)RectTransformUtility.WorldToScreenPoint(null, lift.transform.position);
                var end = new Vector2(random.Next(Screen.width), random.Next(Screen.height));
                var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = start, pressPosition = start };
                ExecuteEvents.Execute(lift.gameObject, data, ExecuteEvents.beginDragHandler);
                for (int i = 1; i <= 4; i++)
                {
                    data.position = Vector2.Lerp(start, end, i / 4f);
                    ExecuteEvents.Execute(lift.gameObject, data, ExecuteEvents.dragHandler);
                }
                ExecuteEvents.Execute(lift.gameObject, data, ExecuteEvents.endDragHandler);
            }

            private void Finish()
            {
                Application.logMessageReceived -= OnLog;
                try
                {
                    InputSystem.RemoveDevice(keyboard);
                }
                catch (Exception) { }
                RestorePrefs();
                log?.Dispose();
                Application.Quit();
            }

            private void OnApplicationQuit() => RestorePrefs();

            private bool restored;

            /// <summary>설정 값을 시작 때로 (몽키가 무엇을 바꿨든).</summary>
            private void RestorePrefs()
            {
                if (restored)
                    return;
                restored = true;
                foreach (var key in FloatKeys)
                    if (floatPrefs.TryGetValue(key, out float f)) PlayerPrefs.SetFloat(key, f); else PlayerPrefs.DeleteKey(key);
                foreach (var key in IntKeys)
                    if (intPrefs.TryGetValue(key, out int i)) PlayerPrefs.SetInt(key, i); else PlayerPrefs.DeleteKey(key);
                foreach (var key in StringKeys)
                    if (stringPrefs.TryGetValue(key, out string s)) PlayerPrefs.SetString(key, s); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }
    }
}
