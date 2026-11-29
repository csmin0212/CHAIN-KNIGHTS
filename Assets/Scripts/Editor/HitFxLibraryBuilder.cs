using System.IO;
using System.Linq;
using ChainKnights.Client.Battle;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChainKnights.Editor
{
    /// <summary>
    /// 빌드 직전에 Cartoon FX 프리팹을 모두 Resources/Fx/HitFxLibrary.asset에 묶는다.
    /// 에셋 스토어 패키지 폴더를 옮기지 않고도 이펙트가 빌드에 들어가게 하려는 것.
    /// </summary>
    public sealed class HitFxLibraryBuilder : IPreprocessBuildWithReport
    {
        private const string Source = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs";
        private const string Target = "Assets/Resources/Fx/HitFxLibrary.asset";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) => Rebuild();

        [MenuItem("Chain Knights/Rebuild Hit FX Library")]
        public static void Rebuild()
        {
            // Cartoon FX를 아직 가져오지 않은 사본: 빈 목록으로 두면 전투는 예전 그림 터짐으로 돈다
            bool imported = AssetDatabase.IsValidFolder(Source);
            if (!imported)
                Debug.LogWarning("[hitfx] Cartoon FX Remaster Free가 없습니다. 에셋 스토어에서 받아 Assets/JMO Assets로 가져오세요.");
            var prefabs = (imported ? AssetDatabase.FindAssets("t:Prefab", new[] { Source }) : new string[0])
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(p => p, System.StringComparer.Ordinal)
                // 비 이펙트 둘은 빌드에 못 넣는 내부 데이터(HideFlags.DontSave)를 품고 있어 빌드가 깨진다
                .Where(p => !AssetDatabase.LoadAllAssetsAtPath(p).Any(o => o != null && (o.hideFlags & HideFlags.DontSave) != 0))
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .Where(p => p != null)
                .ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(Target));
            var library = AssetDatabase.LoadAssetAtPath<HitFxLibrary>(Target);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<HitFxLibrary>();
                AssetDatabase.CreateAsset(library, Target);
            }
            library.Prefabs = prefabs;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"[hitfx] {prefabs.Length} prefabs in {Target}");
        }
    }
}
