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
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.55f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.33f, 0.28f);
            // No fog: scenes are built at runtime, so the build strips fog shader variants and lit objects would vanish.
            RenderSettings.fog = false;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.SkyTop;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 160f;

            var go = new GameObject("Sun");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Hard;
            light.shadowStrength = 0.65f;
            go.transform.rotation = Quaternion.Euler(58f, -30f, 0f);
            return light;
        }
    }
}
