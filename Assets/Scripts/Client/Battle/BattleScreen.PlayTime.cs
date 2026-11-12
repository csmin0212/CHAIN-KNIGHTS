using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 체험 시간 재기 (-festival). 손님마다 시작부터 진행 표식(pro:* · q:* · 전투 승리)이 붙은 때를 exe 옆 festival_times.csv에 한 줄씩 남긴다.
    /// 축제가 끝난 뒤 Tools/Festival/summarize_times.py로 단계별 걸린 시간(중앙값 · 사분위)을 본다. 이름 같은 개인 정보는 남기지 않는다.
    /// 줄: 기기 시각, 손님 번호, 시작부터 초, 일, 내용
    /// </summary>
    public sealed partial class BattleScreen
    {
        private static string playTimePath;
        private int guestNumber;
        private float guestStartedAt = -1, playTimeCheckAt;
        private readonly HashSet<string> guestFlagsSeen = new HashSet<string>();
        private int guestWinsSeen;

        private void PlayTimeGuestStart()
        {
            // 확인용 실행은 남기지 않는다
            if (!festival || HasArg("-autoshot"))
                return;
            guestNumber++;
            guestStartedAt = Time.unscaledTime;
            guestFlagsSeen.Clear();
            foreach (var flag in profile.TownFlags)
                guestFlagsSeen.Add(flag);
            guestWinsSeen = profile.BattlesWon;
            PlayTimeWrite("start", "");
        }

        private void PlayTimeGuestEnd(string reason)
        {
            if (!festival || guestStartedAt < 0)
                return;
            PlayTimeTick(force: true);
            PlayTimeWrite("end", reason);
            guestStartedAt = -1;
        }

        /// <summary>Update에서. 1초마다 새 표식을 찾는다.</summary>
        private void PlayTimeTick(bool force = false)
        {
            if (!festival || guestStartedAt < 0 || profile == null)
                return;
            if (!force && Time.unscaledTime < playTimeCheckAt)
                return;
            playTimeCheckAt = Time.unscaledTime + 1f;
            foreach (var flag in profile.TownFlags.ToList())
            {
                if (!guestFlagsSeen.Add(flag))
                    continue;
                if (flag.StartsWith("pro:") || flag.StartsWith("q:") || flag.StartsWith("born"))
                    PlayTimeWrite("flag", flag);
            }
            if (profile.BattlesWon != guestWinsSeen)
            {
                guestWinsSeen = profile.BattlesWon;
                PlayTimeWrite("win", profile.BattlesWon.ToString());
            }
        }

        private void PlayTimeWrite(string kind, string detail)
        {
            try
            {
                if (playTimePath == null)
                {
                    // 몽키 테스트는 그 폴더에 (배포 폴더에 섞이지 않게)
                    var args = Environment.GetCommandLineArgs();
                    int soak = Array.IndexOf(args, "-soak");
                    string folder = soak >= 0 && soak + 1 < args.Length ? args[soak + 1] : Path.GetDirectoryName(Application.dataPath) ?? ".";
                    playTimePath = Path.Combine(folder, "festival_times.csv");
                    if (!File.Exists(playTimePath))
                        File.WriteAllText(playTimePath, "time,guest,seconds,kind,detail\n");
                }
                int seconds = guestStartedAt < 0 ? 0 : Mathf.RoundToInt(Time.unscaledTime - guestStartedAt);
                // 같은 PC에서 껐다 켜도 손님 번호가 겹치지 않게 실행 시각을 붙인다
                string guest = $"{runStamp}-{guestNumber}";
                File.AppendAllText(playTimePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss},{guest},{seconds},{kind},{detail.Replace(',', ' ')}\n");
            }
            catch (Exception)
            {
                // 기록이 안 돼도 체험은 계속
            }
        }

        private static readonly string runStamp = DateTime.Now.ToString("HHmmss");
    }
}
