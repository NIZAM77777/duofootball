using System.Collections.Generic;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>Cached runtime materials cloned from GameAssets templates.</summary>
    public static class Mat
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        public static Material Lit(Color c, float smoothness = 0.25f)
        {
            string key = "lit" + c + smoothness;
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(GameAssets.Instance.Lit) { name = key };
            m.SetColor(BaseColor, c);
            m.SetFloat(Smoothness, smoothness);
            Cache[key] = m;
            return m;
        }

        public static Material LitTextured(Texture2D tex, Color tint, float smoothness = 0.1f)
        {
            var m = new Material(GameAssets.Instance.Lit) { name = "lit-tex-" + tex.name };
            m.SetTexture(BaseMap, tex);
            m.SetColor(BaseColor, tint);
            m.SetFloat(Smoothness, smoothness);
            return m;
        }

        public static Material Emissive(Color baseColor, Color emission)
        {
            string key = "emi" + baseColor + emission;
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(GameAssets.Instance.LitEmissive) { name = key };
            m.SetColor(BaseColor, baseColor);
            m.SetColor(EmissionColor, emission);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            Cache[key] = m;
            return m;
        }

        public static Material Instanced(Color c)
        {
            var m = new Material(GameAssets.Instance.LitInstanced) { name = "instanced", enableInstancing = true };
            m.SetColor(BaseColor, c);
            return m;
        }

        public static Material Unlit(Color c)
        {
            string key = "unlit" + c;
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(GameAssets.Instance.Unlit) { name = key };
            m.SetColor(BaseColor, c);
            Cache[key] = m;
            return m;
        }

        public static Material UnlitTransparent(Color c, Texture2D tex = null)
        {
            var m = new Material(GameAssets.Instance.UnlitTransparent) { name = "unlit-t" };
            m.SetColor(BaseColor, c);
            if (tex != null) m.SetTexture(BaseMap, tex);
            return m;
        }

        public static Material Particles(bool additive)
        {
            string key = additive ? "p-add" : "p-alpha";
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(additive ? GameAssets.Instance.ParticleAdditive : GameAssets.Instance.ParticleAlpha) { name = key };
            Cache[key] = m;
            return m;
        }
    }
}
