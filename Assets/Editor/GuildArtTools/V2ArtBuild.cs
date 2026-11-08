using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChainKnights.GuildArtTools
{
    /// <summary>Import the delivered sprites, validate them, then build the visual review player.</summary>
    public static class V2ArtBuild
    {
        [Serializable] private class ImportReport { public string[] errors = Array.Empty<string>(); }

        public static void BuildAndExit() => Build(true);

        public static void RebuildAndExit() => Build(false);

        private static void Build(bool configure)
        {
            try
            {
                if (configure) GuildArtImport.Configure();
                var audit = JsonUtility.FromJson<ImportReport>(File.ReadAllText("Docs/Art/guild_unity_import_report.json"));
                if (audit.errors.Length != 0)
                    throw new InvalidOperationException(string.Join("\n", audit.errors));
                const string output = "Builds/V2Art/ChainKnights.exe";
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
                EditorApplication.Exit(build.summary.result == BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }
    }
}
