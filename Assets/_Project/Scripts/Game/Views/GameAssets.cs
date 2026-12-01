using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Template materials saved as assets (so their shader variants are kept in builds). Everything visual in the
    /// game is cloned from these at runtime. Created by MFR/Build Scenes and Assets.
    /// </summary>
    [CreateAssetMenu(menuName = "MFR/Game Assets")]
    public sealed class GameAssets : ScriptableObject
    {
        public Material Lit;
        public Material LitEmissive;
        public Material LitInstanced;
        public Material Unlit;
        public Material UnlitTransparent;
        public Material ParticleAlpha;
        public Material ParticleAdditive;

        private static GameAssets _instance;

        public static GameAssets Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<GameAssets>("GameAssets");
                if (_instance == null)
                {
                    // Fallback for a project where the asset has not been generated yet (Editor only in practice).
                    _instance = CreateInstance<GameAssets>();
                    var lit = Shader.Find("Universal Render Pipeline/Lit");
                    var unlit = Shader.Find("Universal Render Pipeline/Unlit");
                    var particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    _instance.Lit = new Material(lit);
                    _instance.LitEmissive = new Material(lit);
                    _instance.LitEmissive.EnableKeyword("_EMISSION");
                    _instance.LitInstanced = new Material(lit) { enableInstancing = true };
                    _instance.Unlit = new Material(unlit);
                    _instance.UnlitTransparent = new Material(unlit);
                    _instance.ParticleAlpha = new Material(particles);
                    _instance.ParticleAdditive = new Material(particles);
                }
                return _instance;
            }
        }
    }
}
