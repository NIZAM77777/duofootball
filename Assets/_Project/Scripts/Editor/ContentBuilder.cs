using System.IO;
using System.Linq;
using MFR.Game;
using UnityEditor;
using UnityEngine;

namespace MFR.Editor
{
    /// <summary>
    /// Packs Assets/_Project/Content (music, crowd sounds, big textures; made by Tools/content/*.py) into the
    /// content bundle the game streams in after it has started: Assets/StreamingAssets/grcontent. Built again for
    /// each platform, because each one wants its own texture and audio formats.
    /// </summary>
    public static class ContentBuilder
    {
        private const string Dir = "Assets/_Project/Content";
        private const string StreamingDir = "Assets/StreamingAssets";

        [MenuItem("MFR/Build Content Pack (current platform)")]
        public static void BuildForActiveTarget() => Build(EditorUserBuildSettings.activeBuildTarget);

        public static void Build(BuildTarget target)
        {
            ConfigureImporters();
            var assets = AssetDatabase.FindAssets("t:Texture2D", new[] { Dir })
                .Concat(AssetDatabase.FindAssets("t:AudioClip", new[] { Dir }))
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).ToArray();
            if (assets.Length == 0)
            {
                Debug.LogWarning("[MFR] no content files found; the game will use its built-in stand-ins");
                return;
            }
            string outDir = "Library/mfr-content/" + target;
            Directory.CreateDirectory(outDir);
            var builds = Enumerable.Range(1, ContentPack.Parts).Select(part => new AssetBundleBuild
            {
                assetBundleName = ContentPack.BundleName + part,
                assetNames = assets.Where(a => ContentPack.PartOf(Path.GetFileNameWithoutExtension(a),
                    AssetDatabase.GetMainAssetTypeAtPath(a) == typeof(Texture2D)) == part).ToArray(),
            }).ToArray();
            var manifest = BuildPipeline.BuildAssetBundles(outDir, builds,
                BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target);
            Directory.CreateDirectory(StreamingDir);
            string old = StreamingDir + "/" + ContentPack.BundleName;
            if (File.Exists(old)) AssetDatabase.DeleteAsset(old);
            float total = 0f;
            string sizes = "";
            foreach (var b in builds)
            {
                string built = Path.Combine(outDir, b.assetBundleName);
                if (manifest == null || !File.Exists(built))
                {
                    Debug.LogError("[MFR] content pack build failed: " + b.assetBundleName);
                    if (Application.isBatchMode) EditorApplication.Exit(1);
                    return;
                }
                string dest = StreamingDir + "/" + b.assetBundleName;
                File.Copy(built, dest, true);
                float mb = new FileInfo(dest).Length / (1024f * 1024f);
                total += mb;
                sizes += $" {mb:0.0}";
            }
            AssetDatabase.Refresh();
            Debug.Log($"[MFR] content pack for {target}: {assets.Length} files, {total:0.0} MB in parts of{sizes} MB");
        }

        /// <summary>Import settings for every content file (kept in code so a fresh checkout builds the same pack).</summary>
        public static void ConfigureImporters()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Dir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                bool wide = name == "pitch" || name == "sky";
                var s = new TextureImporterSettings();
                imp.ReadTextureSettings(s);
                s.textureType = TextureImporterType.Default;
                s.sRGBTexture = true;
                s.alphaSource = TextureImporterAlphaSource.None;
                s.mipmapEnabled = true;
                s.npotScale = TextureImporterNPOTScale.None;
                s.filterMode = name == "pitch" ? FilterMode.Trilinear : FilterMode.Bilinear;
                s.aniso = name == "pitch" ? 8 : name == "sky" ? 1 : 4;
                s.wrapModeU = name == "pitch" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                s.wrapModeV = name == "pitch" || name == "sky" || name == "ball" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.SetTextureSettings(s);
                imp.maxTextureSize = wide ? 4096 : 1024;
                imp.textureCompression = TextureImporterCompression.Compressed;
                imp.crunchedCompression = false;
                imp.SaveAndReimport();
            }
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Dir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp == null) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                bool music = name.StartsWith("music_");
                bool longClip = music || name == "crowd_bed" || name.StartsWith("chant_") || name.StartsWith("roar") || name == "applause";
                var s = imp.defaultSampleSettings;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = music ? MusicQuality : longClip ? 0.5f : 0.6f;
                s.loadType = longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                s.preloadAudioData = true;
                imp.defaultSampleSettings = s;
                imp.forceToMono = false;
                imp.loadInBackground = false;
                imp.SaveAndReimport();
            }
        }

        /// <summary>Vorbis/AAC quality of the three music tracks, the biggest files in the pack.</summary>
        public const float MusicQuality = 0.6f;
    }
}
