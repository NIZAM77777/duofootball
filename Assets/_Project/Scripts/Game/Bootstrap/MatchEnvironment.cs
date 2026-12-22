using UnityEngine;
using UnityEngine.Rendering;

namespace MFR.Game
{
    /// <summary>Lighting for an early-evening floodlit match.</summary>
    public static class MatchEnvironment
    {
        public static Light Setup()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Dusk under floodlights: cool, fairly dark fill so the lit pitch stands out against the stands.
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.54f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.42f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.26f, 0.24f);
            // No fog: scenes are built at runtime, so the build strips fog shader variants and lit objects would vanish.
            RenderSettings.fog = false;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.SkyTop;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 160f;

            var go = new GameObject("Sun");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.98f, 0.94f);
            light.intensity = 1.38f;
            light.shadows = LightShadows.Hard;
            light.shadowStrength = 0.65f;
            go.transform.rotation = Quaternion.Euler(58f, -30f, 0f);
            return light;
        }
    }
}
