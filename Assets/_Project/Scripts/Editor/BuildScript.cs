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
        public const string AndroidOutput = "Builds/Android/GoalRushArena.apk";

        [MenuItem("MFR/Build Android APK")]
        public static void BuildAndroid()
        {
            SceneBuilder.BuildAll();
            ContentBuilder.Build(BuildTarget.Android);
            // 64-bit only: every phone the stores still accept runs it, and it halves the native code in the APK.
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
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

        public const string WebGLOutput = "Builds/WebGL";
        public const string WebGLZip = "Builds/GoalRushArena-CrazyGames.zip";

        /// <summary>
        /// Browser build for CrazyGames: Brotli-compressed (what they recommend), hashed file names, size-optimised
        /// code, and the full-window "CrazyGames" page template (it starts the CrazyGames SDK and carries the
        /// friends-play transport, mfrnet.js). Upload <see cref="WebGLZip"/> to CrazyGames as an HTML5 game: it
        /// holds index.html at its root plus Build/.
        /// </summary>
        [MenuItem("MFR/Build WebGL (CrazyGames)")]
        public static void BuildWebGL()
        {
            SceneBuilder.BuildAll();
            ContentBuilder.Build(BuildTarget.WebGL);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
            PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
            PlayerSettings.WebGL.showDiagnostics = false;
            PlayerSettings.WebGL.template = "PROJECT:CrazyGames";
            // Keep running when the window loses focus: the host's browser runs a friends match for everyone.
            // Solo play still pauses on focus loss (PauseMenu.OnApplicationFocus).
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetIl2CppCodeGeneration(UnityEditor.Build.NamedBuildTarget.WebGL, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
            // Strip every unused class and method from all assemblies (the default for IL2CPP only strips the engine
            // and .NET libraries). Our own assemblies are kept whole by Assets/_Project/link.xml, because the page
            // calls some of their methods by name.
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.stripUnusedMeshComponents = true;
            // Start with enough memory for a match so the heap doesn't have to grow (and copy) several times during
            // start-up; geometric growth after that.
            PlayerSettings.WebGL.initialMemorySize = 96;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            Debug.Log("[MFR] WebGL build: online packages " + (HasPackage("com.unity.netcode.gameobjects") ? "PRESENT (use build-web.ps1 for the small build)" : "left out"));
            SetWasmCodeOptimization("DiskSizeLTO");

            if (Directory.Exists(WebGLOutput)) Directory.Delete(WebGLOutput, true);
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = WebGLOutput,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            long bytes = Directory.Exists(WebGLOutput + "/Build")
                ? new DirectoryInfo(WebGLOutput + "/Build").GetFiles().Sum(f => f.Length) : 0;
            Debug.Log($"[MFR] WebGL build {s.result}: {WebGLOutput} (Build folder {bytes / (1024f * 1024f):0.0} MB, {s.totalErrors} errors, {s.totalTime})");
            if (s.result == BuildResult.Succeeded)
            {
                // An empty StreamingAssets folder is just noise in the upload.
                string sa = WebGLOutput + "/StreamingAssets";
                if (Directory.Exists(sa) && Directory.GetFileSystemEntries(sa).Length == 0) Directory.Delete(sa);
                if (File.Exists(WebGLZip)) File.Delete(WebGLZip);
                WriteZip(WebGLOutput, WebGLZip);
                Debug.Log($"[MFR] CrazyGames upload zip: {WebGLZip} ({new FileInfo(WebGLZip).Length / (1024f * 1024f):0.0} MB)");
            }
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        private static bool HasPackage(string name) =>
            File.Exists("Packages/manifest.json") && File.ReadAllText("Packages/manifest.json").Contains("\"" + name + "\"");

        /// <summary>Zips a folder's contents with forward-slash entry names (web servers need those).</summary>
        private static void WriteZip(string folder, string zipPath)
        {
            string root = Path.GetFullPath(folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            using (var stream = File.Create(zipPath))
            using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create))
            {
                foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                {
                    string name = Path.GetFullPath(file).Substring(root.Length).Replace('\\', '/');
                    // Brotli files are already compressed: store them as they are.
                    var level = file.EndsWith(".br") ? System.IO.Compression.CompressionLevel.NoCompression : System.IO.Compression.CompressionLevel.Optimal;
                    var entry = zip.CreateEntry(name, level);
                    using (var src = File.OpenRead(file))
                    using (var dst = entry.Open()) src.CopyTo(dst);
                }
            }
        }

        /// <summary>Sets the Web "Code Optimization" option (an Editor-extension setting, reached by reflection).</summary>
        private static void SetWasmCodeOptimization(string value)
        {
            try
            {
                var settings = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("UnityEditor.WebGL.UserBuildSettings"))
                    .FirstOrDefault(t => t != null);
                var prop = settings?.GetProperty("codeOptimization");
                if (prop == null) { Debug.Log("[MFR] WebGL code optimization setting not found; using default"); return; }
                prop.SetValue(null, Enum.Parse(prop.PropertyType, value));
                Debug.Log($"[MFR] WebGL code optimization = {value}");
            }
            catch (Exception e) { Debug.LogWarning("[MFR] Could not set WebGL code optimization: " + e.Message); }
        }

        [MenuItem("MFR/Build Windows (for desktop testing)")]
        public static void BuildWindows()
        {
            SceneBuilder.BuildAll();
            ContentBuilder.Build(BuildTarget.StandaloneWindows64);
            // Smaller download: drop unused .NET library code and ship one graphics backend.
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Standalone, ManagedStrippingLevel.Low);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Builds/Windows/GoalRushArena.exe",
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[MFR] Windows build {report.summary.result}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
