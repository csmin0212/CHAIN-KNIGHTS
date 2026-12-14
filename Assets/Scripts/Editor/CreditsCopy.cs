using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChainKnights.Editor
{
    /// <summary>
    /// 빌드가 끝나면 Docs/CREDITS.txt를 실행 파일 옆에, Docs/Art/Licenses/의 라이선스 원문을 Licenses/ 폴더로 둔다.
    /// 음악 CC-BY 3.0 표기와 글꼴 OFL · Steamworks.NET MIT 고지는 게임과 함께 배포해야 하는 조건이라 스팀 배포판에도 들어간다.
    /// </summary>
    public sealed class CreditsCopy : IPostprocessBuildWithReport
    {
        public int callbackOrder => 1;

        public void OnPostprocessBuild(BuildReport report)
        {
            string root = Directory.GetCurrentDirectory();
            // 웹 빌드는 출력 경로가 폴더 자체 (index.html이 그 안에)
            string exeDir = report.summary.platform == BuildTarget.WebGL ? report.summary.outputPath : Path.GetDirectoryName(report.summary.outputPath);
            if (string.IsNullOrEmpty(exeDir))
                return;
            string credits = Path.Combine(root, "Docs", "CREDITS.txt");
            if (File.Exists(credits))
                File.Copy(credits, Path.Combine(exeDir, "CREDITS.txt"), true);
            string licenses = Path.Combine(root, "Docs", "Art", "Licenses");
            if (Directory.Exists(licenses))
            {
                string target = Path.Combine(exeDir, "Licenses");
                Directory.CreateDirectory(target);
                foreach (string file in Directory.GetFiles(licenses, "*.txt"))
                    File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            }
            Debug.Log("[credits] copied CREDITS.txt and Licenses/ next to the build");
        }
    }
}
