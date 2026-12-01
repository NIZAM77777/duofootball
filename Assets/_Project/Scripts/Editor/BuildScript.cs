using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MFR.Editor
{
    /// <summary>Batch-mode builds: -executeMethod MFR.Editor.BuildScript.BuildAndroid</summary>
    public static class BuildScript
    {
        public const string AndroidOutput = "Builds/Android/MiniFootballRivals.apk";

        [MenuItem("MFR/Build Android APK")]
        public static void BuildAndroid()
        {
            SceneBuilder.BuildAll();
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            Directory.CreateDirectory(Path.GetDirectoryName(AndroidOutput));
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = AndroidOutput,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[MFR] Android build {s.result}: {s.outputPath} ({s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime})");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        [MenuItem("MFR/Build Windows (for desktop testing)")]
        public static void BuildWindows()
        {
            SceneBuilder.BuildAll();
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Builds/Windows/MiniFootballRivals.exe",
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[MFR] Windows build {report.summary.result}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
