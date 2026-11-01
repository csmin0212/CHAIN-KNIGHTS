using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ChainKnights.Editor
{
    /// <summary>
    /// UI 도구 준비: TextMeshPro 기본 자원(셰이더·설정)을 프로젝트에 넣는다.
    /// 명령줄: Unity -batchmode -projectPath . -executeMethod ChainKnights.Editor.UiToolsSetup.ImportTmpEssentialsAndExit
    /// </summary>
    public static class UiToolsSetup
    {
        [MenuItem("Chain Knights/UI 도구/TextMeshPro 기본 자원 넣기")]
        public static void ImportTmpEssentials()
        {
            if (Directory.Exists("Assets/TextMesh Pro"))
            {
                Debug.Log("TextMeshPro 기본 자원이 이미 있습니다.");
                return;
            }
            var ugui = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui/package.json");
            string root = ugui != null ? ugui.resolvedPath : Directory.GetDirectories("Library/PackageCache", "com.unity.ugui@*").First();
            string package = Path.Combine(root, "Package Resources", "TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(package, false);
            AssetDatabase.Refresh();
            Debug.Log($"TextMeshPro 기본 자원을 넣었습니다: {package}");
        }

        /// <summary>패키지 넣기는 비동기라, 끝났다는 알림을 받고 나서 에디터를 닫는다.</summary>
        public static void ImportTmpEssentialsAndExit()
        {
            if (Directory.Exists("Assets/TextMesh Pro"))
            {
                EditorApplication.Exit(0);
                return;
            }
            AssetDatabase.importPackageCompleted += _ => EditorApplication.Exit(0);
            AssetDatabase.importPackageFailed += (_, error) =>
            {
                Debug.LogError(error);
                EditorApplication.Exit(1);
            };
            ImportTmpEssentials();
        }
    }
}
