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

        public static void ToPractice()
        {
            UnityEngine.Time.timeScale = 1f;
            UnityEngine.AudioListener.pause = false;
            SceneManager.LoadScene(MatchScene);
        }
    }
}
