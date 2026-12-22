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

        /// <summary>Outfield footballers per side for Practice: 1-4 (every side also has a goalkeeper).</summary>
        public static int TeamSize
        {
            get => Core.Squad.ClampTeamSize(PlayerPrefs.GetInt("mfr.teamsize", 2));
            set { PlayerPrefs.SetInt("mfr.teamsize", Core.Squad.ClampTeamSize(value)); PlayerPrefs.Save(); }
        }

        /// <summary>Set once the player has finished (or skipped) the guided tutorial.</summary>
        public static bool TutorialDone
        {
            get => PlayerPrefs.GetInt("mfr.tutorial", 0) == 1 || CrazyGames.LoadData("mfr.tutorial") == "1";
            set { PlayerPrefs.SetInt("mfr.tutorial", value ? 1 : 0); PlayerPrefs.Save(); CrazyGames.SaveData("mfr.tutorial", value ? "1" : "0"); }
        }

        /// <summary>On-screen controls size: 0 small, 1 medium (default), 2 large.</summary>
        public static int ControlSize
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("mfr.controlsize", 1), 0, 2);
            set { PlayerPrefs.SetInt("mfr.controlsize", Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
        }

        /// <summary>Scale applied to the touch joystick and buttons (their layout is designed in millimetres).</summary>
        public static float TouchControlScale => ControlSize == 0 ? 0.85f : ControlSize == 2 ? 1.18f : 1f;

        /// <summary>Practice match pace: 0 slow, 1 normal (default), 2 fast.</summary>
        public static int GameSpeed
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("mfr.speed", 1), 0, 2);
            set { PlayerPrefs.SetInt("mfr.speed", Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
        }

        /// <summary>How fast the match clock and everyone on the pitch run at each GAME SPEED.</summary>
        public static float PaceOf(int speed) => speed == 0 ? 0.8f : speed == 2 ? 1.2f : 1f;

        /// <summary>Practice match length in minutes: 1, 3 or 5.</summary>
        public static int MatchMinutes
        {
            get => PlayerPrefs.GetInt("mfr.minutes", 3);
            set { PlayerPrefs.SetInt("mfr.minutes", value); PlayerPrefs.Save(); }
        }

        public static void ApplyGraphics()
        {
            // A browser paces frames itself (requestAnimationFrame); a fixed target makes Unity fall back to timers
            // there, which stutters. Everywhere else 60 keeps phones cool.
            Application.targetFrameRate = Platform.IsWeb ? -1 : 60;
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
