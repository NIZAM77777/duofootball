using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>Player preferences, persisted with PlayerPrefs.</summary>
    public static class GameSettings
    {
        public static bool Sound
        {
            get => PlayerPrefs.GetInt("mfr.sound", 1) == 1;
            set { PlayerPrefs.SetInt("mfr.sound", value ? 1 : 0); PlayerPrefs.Save(); AudioDirector.Instance?.ApplySettings(); }
        }

        public static bool Music
        {
            get => PlayerPrefs.GetInt("mfr.music", 1) == 1;
            set { PlayerPrefs.SetInt("mfr.music", value ? 1 : 0); PlayerPrefs.Save(); AudioDirector.Instance?.ApplySettings(); }
        }

        public static bool Haptics
        {
            get => PlayerPrefs.GetInt("mfr.haptics", 1) == 1;
            set { PlayerPrefs.SetInt("mfr.haptics", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>0 = Low, 1 = Medium, 2 = High.</summary>
        public static int Graphics
        {
            get => PlayerPrefs.GetInt("mfr.graphics", 1);
            set { PlayerPrefs.SetInt("mfr.graphics", Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); ApplyGraphics(); }
        }

        public static Difficulty Difficulty
        {
            get => (Difficulty)PlayerPrefs.GetInt("mfr.difficulty", (int)Difficulty.Normal);
            set { PlayerPrefs.SetInt("mfr.difficulty", (int)value); PlayerPrefs.Save(); }
        }

        /// <summary>Footballers per side for Practice: 1 (1v1) or 2 (2v2).</summary>
        public static int TeamSize
        {
            get => PlayerPrefs.GetInt("mfr.teamsize", 2) <= 1 ? 1 : 2;
            set { PlayerPrefs.SetInt("mfr.teamsize", value <= 1 ? 1 : 2); PlayerPrefs.Save(); }
        }

        /// <summary>Practice match length in minutes: 1, 3 or 5.</summary>
        public static int MatchMinutes
        {
            get => PlayerPrefs.GetInt("mfr.minutes", 3);
            set { PlayerPrefs.SetInt("mfr.minutes", value); PlayerPrefs.Save(); }
        }

        public static void ApplyGraphics()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            // In the Editor the URP asset is the project's own file: never rewrite it from a play session.
            if (Application.isEditor) return;
            var urp = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset
                      ?? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp == null) return;
            switch (Graphics)
            {
                case 0: urp.renderScale = 0.75f; urp.shadowDistance = 0f; urp.msaaSampleCount = 1; break;
                case 2: urp.renderScale = 1f; urp.shadowDistance = 70f; urp.msaaSampleCount = 4; break;
                default: urp.renderScale = 0.9f; urp.shadowDistance = 60f; urp.msaaSampleCount = 2; break;
            }
        }
    }
}
