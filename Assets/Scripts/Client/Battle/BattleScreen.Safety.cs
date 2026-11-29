using System;
using System.Collections.Generic;
using System.IO;
using ChainKnights.Core.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 멈춤 안전망 (축제 당일 손님이 무엇을 눌러도 화면이 굳지 않게).
    /// 1) 예외는 모두 exe 옆 crash_log.txt에 남긴다 (시각 · 화면 · 스택).
    /// 2) 2초 안에 예외가 3번 이상이면 같은 자리에서 계속 터지는 것이라 보고 처음 화면으로 되돌린다.
    /// 3) 공개 연출이 45초 넘게 끝나지 않으면 (연출 코루틴이 예외로 죽은 것) 되돌린다.
    /// 4) 진행 요원용 숨은 키 Ctrl+Shift+R: 언제든 처음 화면으로.
    /// 되돌리기: 체험 모드면 FestivalRestart(새 손님), 아니면 타이틀. 되돌리기마저 실패하면 장면을 다시 읽는다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const int BurstCount = 3;
        private const float BurstWindow = 2f, ResolveStallSeconds = 45f;

        private readonly Queue<float> recentExceptions = new Queue<float>();
        private float resolvingSince = -1, travelingSince = -1;
        private bool recovering;
        private static string crashLogPath;

        /// <summary>예외 기록과 안전망을 건다 (Start에서 한 번).</summary>
        private void InstallSafetyNet()
        {
            try
            {
                crashLogPath = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "crash_log.txt");
            }
            catch (Exception)
            {
                crashLogPath = Path.Combine(Application.persistentDataPath, "crash_log.txt");
            }
            Application.logMessageReceived -= OnLogMessage;
            Application.logMessageReceived += OnLogMessage;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLogMessage;
        }

        /// <summary>Unity 로그 훅 (본 스레드). 예외만 센다.</summary>
        private void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception)
                return;
            exceptionCount++;
            WriteCrashLog(condition, stackTrace);
            recentExceptions.Enqueue(Time.unscaledTime);
        }

        /// <summary>이번 실행에서 난 예외 수 (몽키 테스트가 로그에 남긴다).</summary>
        private int exceptionCount;

        private void WriteCrashLog(string condition, string stackTrace)
        {
            try
            {
                string where = session != null ? $"battle {CurrentQuest?.Id} turn {session.Turn} resolving {resolving}"
                    : lobbyActive ? $"town {townMapId}" : atTitle ? "title" : "menu";
                File.AppendAllText(crashLogPath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {where}{(festival ? " · festival" : "")}\n{condition}\n{stackTrace}\n");
            }
            catch (Exception)
            {
                // 기록이 안 되면 그냥 넘어간다 (안전망이 또 터지면 안 된다)
            }
        }

        /// <summary>매 프레임 Update 맨 앞. 되돌려야 하면 되돌리고 true.</summary>
        private bool TickSafetyNet()
        {
            if (recovering)
                return true;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame
                && (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed)
                && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed))
            {
                Recover("staff key");
                return true;
            }

            while (recentExceptions.Count > 0 && Time.unscaledTime - recentExceptions.Peek() > BurstWindow)
                recentExceptions.Dequeue();
            if (recentExceptions.Count >= BurstCount)
            {
                Recover("exception burst");
                return true;
            }

            if (lobbyTraveling)
            {
                if (travelingSince < 0)
                    travelingSince = Time.unscaledTime;
                else if (Time.unscaledTime - travelingSince > 5f)
                {
                    Debug.LogWarning("[safety] travel flag stuck, cleared");
                    WriteCrashLog("[safety] travel flag stuck in " + townMapId, "");
                    lobbyTraveling = false;
                    travelingSince = -1;
                    foreach (var veil in new[] { "TravelVeil", "RestVeil" })
                    {
                        var left = overlayLayer != null ? overlayLayer.Find(veil) : null;
                        if (left != null)
                            Destroy(left.gameObject);
                    }
                }
            }
            else
                travelingSince = -1;

            if (resolving && session != null)
            {
                if (resolvingSince < 0)
                    resolvingSince = Time.unscaledTime;
                else if (Time.unscaledTime - resolvingSince > ResolveStallSeconds)
                {
                    Recover("resolution stalled");
                    return true;
                }
            }
            else
                resolvingSince = -1;
            return false;
        }

        /// <summary>처음 화면으로. 이 안에서 또 터지면 장면째 다시 읽는다.</summary>
        private void Recover(string reason)
        {
            recovering = true;
            recentExceptions.Clear();
            resolvingSince = -1;
            WriteCrashLog("[recover] " + reason, "");
            Debug.LogWarning("[safety] recover: " + reason);
            try
            {
                Time.timeScale = 1f;
                dreamActive = false;
                bossEventHold = false;
                tutorialHold = false;
                tutorialActive = false;
                if (festival)
                    FestivalRestart("recover");
                else
                {
                    LeaveCoop();
                    ShowTitle();
                }
                recovering = false;
                Toast(L.T("safety.recovered"));
            }
            catch (Exception e)
            {
                WriteCrashLog("[recover failed] " + e.Message, e.StackTrace);
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }
    }
}
