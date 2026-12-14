using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChainKnights.Editor
{
    /// <summary>
    /// 웹(WebGL) 빌드 한 번에: 그림을 웹에서만 줄이고 압축(데스크톱 설정은 그대로) → 웹 설정 → Builds/Web.
    /// 배치 실행: Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod ChainKnights.Editor.WebBuild.Build
    /// 출력 폴더를 그대로 itch.io(HTML5)에 zip으로 올린다. 압축은 gzip + 풀기 대비(Decompression Fallback)라 어느 호스팅에서도 열린다.
    /// </summary>
    public static class WebBuild
    {
        private const string Output = "Builds/Web";
        private const string ArtRoot = "Assets/Resources/Art";

        // 크게 보이지 않는 큰 그림은 웹에서 1024로 (전신 스탠딩 1200×2000, 의뢰 일러스트, 카드). 배경은 화면을 채워서 2048
        private static readonly string[] Cap1024 = { "Characters", "Quests", "Cards", "Arthurs", "Gacha" };

        [MenuItem("Chain Knights/Web Build")]
        public static void Build()
        {
            int changed = ApplyTextureOverrides();
            Debug.Log($"[web] texture overrides changed: {changed}");

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.template = "PROJECT:ChainKnights"; // Assets/WebGLTemplates/ChainKnights: 창에 맞춘 16:9 · 불러오기 막대
            PlayerSettings.runInBackground = true; // 탭을 옮겨도 광장 연결 · 협동 턴이 멈추지 않게
            EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.DXT;

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (Directory.Exists(Output))
                Directory.Delete(Output, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Output,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            Debug.Log($"[web] result {summary.result} · {summary.totalSize / (1024 * 1024)} MB · {summary.totalTime} · errors {summary.totalErrors}");
            if (Application.isBatchMode)
                EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>Resources/Art 그림에 WebGL 전용 설정을 단다: 최대 크기와 Crunch 압축. 바뀐 수를 돌려준다.</summary>
        private static int ApplyTextureOverrides()
        {
            int changed = 0;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot });
            try
            {
                AssetDatabase.StartAssetEditing();
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                        continue;
                    string folder = path.Substring(ArtRoot.Length + 1).Split('/')[0];
                    var defaults = importer.GetDefaultPlatformTextureSettings();
                    int max = Cap1024.Contains(folder) ? 1024 : Mathf.Min(2048, defaults.maxTextureSize);
                    // 도트(마을 · 로비 · 아이콘)는 작고 선명해야 해서 압축하지 않는다
                    bool pixel = importer.filterMode == FilterMode.Point;
                    if (pixel)
                        max = defaults.maxTextureSize;
                    var web = importer.GetPlatformTextureSettings("WebGL");
                    bool want = !pixel;
                    if (web.overridden && web.maxTextureSize == max && web.crunchedCompression == want
                        && web.textureCompression == (pixel ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed))
                        continue;
                    web.overridden = true;
                    web.maxTextureSize = max;
                    web.format = TextureImporterFormat.Automatic;
                    web.textureCompression = pixel ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
                    web.crunchedCompression = want;
                    web.compressionQuality = 60;
                    importer.SetPlatformTextureSettings(web);
                    importer.SaveAndReimport();
                    changed++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            return changed;
        }
    }
}
