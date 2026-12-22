using UnityEngine.SceneManagement;

namespace MFR.Game
{
    public static class SceneFlow
    {
        public const string MenuScene = "MainMenu";
        public const string MatchScene = "Match";
        public const string OnlineMatchScene = "OnlineMatch";

        public static void ToMenu()
        {
            UnityEngine.Time.timeScale = 1f;
            UnityEngine.AudioListener.pause = false;
            SceneManager.LoadScene(MenuScene);
        }

        public static void ToOnlineMatch()
        {
            UnityEngine.Time.timeScale = 1f;
            SceneManager.LoadScene(OnlineMatchScene);
        }

        /// <summary>The guided tutorial: a practice pitch where each control is taught in turn.</summary>
        public static void ToTutorial()
        {
            PracticeMatchController.TutorialRequested = true;
            ToPractice();
        }

        /// <summary>The next tie of the Arena Cup.</summary>
        public static void ToCup()
        {
            LoadMatch(true);
        }

        public static void ToPractice()
        {
            LoadMatch(false);
        }

        private static void LoadMatch(bool cup)
        {
            CupRun.Active = cup;
            UnityEngine.Time.timeScale = 1f;
            UnityEngine.AudioListener.pause = false;
            SceneManager.LoadScene(MatchScene);
        }
    }
}
