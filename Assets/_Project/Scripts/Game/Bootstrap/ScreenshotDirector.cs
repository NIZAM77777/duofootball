using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MFR.Game
{
    /// <summary>
    /// Developer tool: when the player is started with "-mfrshots &lt;folder&gt;" it walks through the menu and a
    /// match, saves screenshots and quits. Does nothing otherwise.
    /// </summary>
    public sealed class ScreenshotDirector : MonoBehaviour
    {
        private string _dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-mfrshots");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("ScreenshotDirector");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<ScreenshotDirector>();
            d._dir = args[i + 1];
            Directory.CreateDirectory(d._dir);
        }

        private IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(3f);
            Shot("1-menu");
            yield return new WaitForSecondsRealtime(0.5f);
            MainMenu.Current?.OpenPractice();
            yield return new WaitForSecondsRealtime(0.5f);
            Shot("2-practice-setup");
            PracticeMatchController.OverrideSeconds = 60f;
            SceneFlow.ToPractice();
            yield return new WaitForSecondsRealtime(1.2f);
            Shot("3-countdown");
            yield return new WaitForSecondsRealtime(5f);
            Shot("4-play");
            yield return new WaitForSecondsRealtime(4f);
            Shot("5-play");
            var m = PracticeMatchController.Current;
            if (m != null)
            {
                m.Sim.Possession.Reset();
                m.Sim.Ball.Place(new System.Numerics.Vector3(17f, 0.22f, 0.8f));
                m.Sim.Ball.Kick(new System.Numerics.Vector3(26f, 1.2f, 0f));
            }
            yield return new WaitForSecondsRealtime(0.5f);
            Shot("6-goal");
            yield return new WaitForSecondsRealtime(1.0f);
            Shot("7-goal-later");
            m?.Pause.Open();
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("8-pause");
            m?.Pause.Close();
            yield return new WaitForSecondsRealtime(62f);
            Shot("9-results");
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log($"[MFR] fps≈{1f / Time.smoothDeltaTime:0}");
            Application.Quit();
        }

        private void Shot(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            Debug.Log("[MFR] screenshot " + name);
        }
    }
}
