using System.IO;
using MFR.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MFR.Editor
{
    /// <summary>
    /// Generates the project's content that must exist as assets: template materials (so shader variants survive
    /// stripping), the GameAssets registry, the two scenes, build settings and URP mobile settings.
    /// </summary>
    public static class SceneBuilder
    {
        private const string Root = "Assets/_Project";
        private const string MatDir = Root + "/Art/Materials";
        private const string ResDir = Root + "/Resources";
        public const string MenuScenePath = Root + "/Scenes/MainMenu.unity";
        public const string MatchScenePath = Root + "/Scenes/Match.unity";
        public const string OnlineScenePath = Root + "/Scenes/OnlineMatch.unity";

        [MenuItem("MFR/Build Scenes and Assets")]
        public static void BuildAll()
        {
            ProjectSetup.Apply();
            BuildMaterials();
            ConfigureUrp();
            DisableSsao();
            BuildScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MFR] Scenes, materials and settings generated.");
        }

        private static Material SaveMat(string name, Shader shader, System.Action<Material> setup)
        {
            Directory.CreateDirectory(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;
            setup(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void MakeTransparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        public static void BuildMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            var assets = AssetDatabase.LoadAssetAtPath<GameAssets>($"{ResDir}/GameAssets.asset");
            if (assets == null)
            {
                Directory.CreateDirectory(ResDir);
                assets = ScriptableObject.CreateInstance<GameAssets>();
                AssetDatabase.CreateAsset(assets, $"{ResDir}/GameAssets.asset");
            }

            assets.Lit = SaveMat("MFR_Lit", lit, m => { m.SetFloat("_Smoothness", 0.3f); m.enableInstancing = false; });
            assets.LitEmissive = SaveMat("MFR_LitEmissive", lit, m =>
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            });
            assets.LitInstanced = SaveMat("MFR_LitInstanced", lit, m => m.enableInstancing = true);
            assets.Unlit = SaveMat("MFR_Unlit", unlit, m => { });
            assets.UnlitTransparent = SaveMat("MFR_UnlitTransparent", unlit, m => MakeTransparent(m, false));
            assets.ParticleAlpha = SaveMat("MFR_ParticleAlpha", particles, m => MakeTransparent(m, false));
            assets.ParticleAdditive = SaveMat("MFR_ParticleAdditive", particles, m => MakeTransparent(m, true));
            EditorUtility.SetDirty(assets);
            AssetDatabase.SaveAssets();
        }

        public static void ConfigureUrp()
        {
            foreach (var path in new[] { "Assets/Settings/Mobile_RPAsset.asset", "Assets/Settings/PC_RPAsset.asset" })
            {
                var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (urp == null) continue;
                bool mobile = path.Contains("Mobile");
                urp.msaaSampleCount = mobile ? 2 : 4;
                urp.shadowDistance = 60f;
                urp.renderScale = mobile ? 0.9f : 1f;
                var so = new SerializedObject(urp);
                SetBool(so, "m_MainLightShadowsSupported", true);
                SetBool(so, "m_SoftShadowsSupported", false); // soft-shadow variants went missing in players and blanked every lit object
                SetBool(so, "m_SupportsHDR", !mobile);
                var res = so.FindProperty("m_MainLightShadowmapResolution");
                if (res != null) res.intValue = mobile ? 1024 : 2048;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urp);
            }
        }

        /// <summary>SSAO costs too much on phones and its resources get stripped from players: switch it off.</summary>
        public static void DisableSsao()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/Settings" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null) continue;
                // The game uses no post-processing: without this the film-grain and SMAA textures (2.8 MB that
                // doesn't compress) and the post shaders ship in every build.
                if (data.postProcessData != null)
                {
                    data.postProcessData = null;
                    EditorUtility.SetDirty(data);
                }
                foreach (var f in data.rendererFeatures)
                {
                    if (f != null && f.GetType().Name.Contains("AmbientOcclusion") && f.isActive)
                    {
                        f.SetActive(false);
                        EditorUtility.SetDirty(f);
                        EditorUtility.SetDirty(data);
                    }
                }
            }
        }

        private static void SetBool(SerializedObject so, string name, bool v)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = v;
        }

        public static void BuildScenes()
        {
            Directory.CreateDirectory(Root + "/Scenes");
            MakeScene(MenuScenePath, "MainMenu", go => go.AddComponent<MainMenu>());
            MakeScene(MatchScenePath, "Match", go => go.AddComponent<PracticeMatchController>());
            MakeScene(OnlineScenePath, "OnlineMatch", go => go.AddComponent<OnlineMatchController>());
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(MatchScenePath, true),
                new EditorBuildSettingsScene(OnlineScenePath, true),
            };
            if (File.Exists("Assets/Scenes/SampleScene.unity")) AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");
            if (AssetDatabase.IsValidFolder("Assets/Scenes") && AssetDatabase.FindAssets("", new[] { "Assets/Scenes" }).Length == 0)
                AssetDatabase.DeleteAsset("Assets/Scenes");
        }

        private static void MakeScene(string path, string name, System.Action<GameObject> addBootstrap)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Bootstrap");
            addBootstrap(go);
            EditorSceneManager.SaveScene(scene, path);
        }
    }
}
