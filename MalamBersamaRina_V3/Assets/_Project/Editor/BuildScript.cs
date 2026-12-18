using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MRezStudio.EditorTools
{
    public static class BuildScript
    {
        const string DefaultOut = "Builds/Android/MalamBersamaRina_V3.apk";

        /// <summary>Entry point untuk GitHub Actions / batchmode: bangun proyek, validasi, lalu build APK.</summary>
        public static void CiBuild()
        {
            try
            {
                ProjectBuilder.BuildEverything();
                var failures = Validation.Run();
                if (failures.Count > 0)
                {
                    foreach (var f in failures) Debug.LogError("[VALIDASI GAGAL] " + f);
                    EditorApplication.Exit(2); return;
                }
                BuildAndroid();
            }
            catch (Exception e)
            {
                Debug.LogError("[CiBuild] " + e);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("MR.REZ STUDIO/Build Android APK (setelah Build Everything)")]
        public static void BuildAndroid()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            ProjectBuilder.ConfigurePlayerSettings();
            EditorUserBuildSettings.buildAppBundle = false;

            string outPath = DefaultOut, name = "MalamBersamaRina_V3";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-customBuildPath") outPath = args[i + 1];
                if (args[i] == "-customBuildName") name = args[i + 1];
            }
            if (!outPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) outPath = Path.Combine(outPath, name + ".apk");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));

            var opts = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = outPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            var sum = rep.summary;
            Debug.Log("[Build] hasil: " + sum.result + ", ukuran: " + (sum.totalSize / 1048576) + " MB, waktu: " + sum.totalTime);
            if (sum.result != BuildResult.Succeeded)
            {
                Debug.LogError("[Build] GAGAL: errors=" + sum.totalErrors);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (!File.Exists(outPath)) { Debug.LogError("[Build] APK tidak ditemukan di " + outPath); if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            Debug.Log("[Build] APK: " + outPath);
        }
    }
}
