using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChainKnights.Editor
{
    /// <summary>
    /// 빌드가 끝나면 프로젝트 루트의 steam_appid.txt를 실행 파일 옆에 둔다: 스팀 밖에서 exe를 켜도 스팀 API가 그 AppID로 붙게 (개발 · 시험용).
    /// 지금은 480(Spacewar, 밸브 공용 시험 앱). 스팀 배포판에는 넣지 않는다 (Docs/설계_스팀_온라인.md 4장).
    /// </summary>
    public sealed class SteamAppIdCopy : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.WebGL)
                return; // 웹 빌드에는 스팀이 없다
            string source = Path.Combine(Directory.GetCurrentDirectory(), "steam_appid.txt");
            string exeDir = Path.GetDirectoryName(report.summary.outputPath);
            if (!File.Exists(source) || string.IsNullOrEmpty(exeDir))
                return;
            File.Copy(source, Path.Combine(exeDir, "steam_appid.txt"), true);
            Debug.Log("[steam] copied steam_appid.txt next to the build");
        }
    }
}
