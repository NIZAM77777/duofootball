using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace MFR.Game
{
    /// <summary>
    /// The game's big files (music, crowd recordings, the high-resolution pitch, sky and crowd textures) live in one
    /// asset bundle beside the game, <see cref="BundleName"/> in StreamingAssets, made by ContentBuilder at build
    /// time. It is fetched after the first screen is already up, so it adds nothing to the time it takes to start
    /// playing: until it arrives the game uses its small built-in stand-ins, then swaps the real thing in.
    /// </summary>
    public sealed class ContentPack : MonoBehaviour
    {
        public const string BundleName = "grcontent";
        /// <summary>The pack comes in parts (each small enough for any upload form): grcontent1, grcontent2, ...</summary>
        public const int Parts = 4;

        /// <summary>Which part a content file travels in: pictures first, then the sounds a match needs, then music.</summary>
        public static int PartOf(string fileName, bool texture)
        {
            if (texture) return 1;
            if (fileName == "music_menu" || fileName == "music_stadium") return 3;
            if (fileName == "music_street") return 4;
            return 2;
        }

        public static bool Ready { get; private set; }
        /// <summary>Raised once, when everything in the pack can be used.</summary>
        public static event Action Loaded;
        /// <summary>Raised each time one part of the pack has arrived.</summary>
        public static event Action PartLoaded;

        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        private static readonly List<Binding> Pending = new List<Binding>();
        private static ContentPack _instance;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private struct Binding
        {
            public Material Material;
            public string Texture;
            public Color? Tint;
            public Vector2? Tiling;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => Ensure();

        public static void Ensure()
        {
            if (_instance != null || Ready) return;
            var go = new GameObject("ContentPack");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ContentPack>();
            _instance.StartCoroutine(_instance.Load());
        }

        /// <summary>A texture from the pack, or null while it is still on its way.</summary>
        public static Texture2D Tex(string name) => Textures.TryGetValue(name, out var t) ? t : null;

        /// <summary>A sound from the pack, or null while it is still on its way.</summary>
        public static AudioClip Clip(string name) => Clips.TryGetValue(name, out var c) ? c : null;

        /// <summary>
        /// Puts a pack texture on a material: straight away if the pack is here, otherwise the moment it lands.
        /// <paramref name="tint"/> replaces the material's colour at the same time (a stand-in is usually a flat
        /// colour, the real texture wants white).
        /// </summary>
        public static void Bind(Material material, string texture, Color? tint = null, Vector2? tiling = null)
        {
            var b = new Binding { Material = material, Texture = texture, Tint = tint, Tiling = tiling };
            if (Ready) Apply(b);
            else Pending.Add(b);
        }

        private static void Apply(Binding b)
        {
            if (b.Material == null) return;
            var tex = Tex(b.Texture);
            if (tex == null) return;
            b.Material.SetTexture(BaseMap, tex);
            if (b.Tint.HasValue) b.Material.SetColor(BaseColor, b.Tint.Value);
            if (b.Tiling.HasValue) b.Material.SetTextureScale(BaseMap, b.Tiling.Value);
        }

        private static void Add(UnityEngine.Object asset)
        {
            if (asset is Texture2D t) Textures[t.name] = t;
            else if (asset is AudioClip c) Clips[c.name] = c;
        }

        private IEnumerator Load()
        {
#if UNITY_EDITOR
            // In the Editor the files are read straight from the project: no bundle needs building to press Play.
            yield return null;
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("", new[] { "Assets/_Project/Content" }))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                Add(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path));
            }
            Finish();
#else
            int got = 0;
            for (int part = 1; part <= Parts; part++)
            {
            string path = Application.streamingAssetsPath + "/" + BundleName + part;
            AssetBundle bundle = null;
            if (path.Contains("://"))
            {
                // A browser or an Android package: the file comes through a web request.
                using (var req = UnityWebRequestAssetBundle.GetAssetBundle(path))
                {
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success) bundle = DownloadHandlerAssetBundle.GetContent(req);
                    else Debug.LogWarning("[MFR] content pack not loaded: " + req.error);
                }
            }
            else if (System.IO.File.Exists(path))
            {
                var open = AssetBundle.LoadFromFileAsync(path);
                yield return open;
                bundle = open.assetBundle;
            }
            if (bundle == null) continue; // the game carries on with its built-in stand-ins for this part
            got++;

            // Pictures first (they change what is on screen), then sound.
            var textures = bundle.LoadAllAssetsAsync<Texture2D>();
            yield return textures;
            foreach (var a in textures.allAssets) Add(a);
            var clips = bundle.LoadAllAssetsAsync<AudioClip>();
            yield return clips;
            foreach (var a in clips.allAssets) Add(a);
            // Show what has landed straight away: the pictures are in the first part.
            foreach (var b in Pending) Apply(b);
            PartLoaded?.Invoke();
            }
            if (got > 0) Finish();
#endif
        }

        private static void Finish()
        {
            Ready = true;
            foreach (var b in Pending) Apply(b);
            Pending.Clear();
            Debug.Log($"[MFR] content pack ready: {Textures.Count} textures, {Clips.Count} sounds");
            Loaded?.Invoke();
        }
    }
}
