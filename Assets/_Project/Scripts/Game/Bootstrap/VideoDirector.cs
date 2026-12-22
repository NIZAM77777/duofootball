using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Developer tool for store videos: "-mfrvideo &lt;folder&gt;" plays a bots-only match and saves every frame as a
    /// JPG at a steady 30 frames per second (no mouse cursor, no key strip), plus "events.txt" listing the frames
    /// where goals were scored. "-mfrvideoscale 2" renders at twice the window size, "-mfrvideoseconds N" sets the
    /// length. MFR.Editor.VideoEncoder turns the frames into an MP4. Does nothing otherwise.
    /// </summary>
    public sealed class VideoDirector : MonoBehaviour
    {
        private string _dir;
        private int _scale = 1;
        private float _seconds = 60f;
        private Transform _hint, _pause;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-mfrvideo");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("VideoDirector");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<VideoDirector>();
            d._dir = Path.GetFullPath(args[i + 1]);
            int s = Array.IndexOf(args, "-mfrvideoscale");
            if (s >= 0 && s + 1 < args.Length && int.TryParse(args[s + 1], out int n)) d._scale = Mathf.Clamp(n, 1, 4);
            int t = Array.IndexOf(args, "-mfrvideoseconds");
            if (t >= 0 && t + 1 < args.Length && float.TryParse(args[t + 1], out float sec)) d._seconds = Mathf.Clamp(sec, 5f, 180f);
        }

        private IEnumerator Start()
        {
            GameSettings.TutorialDone = true;
            Directory.CreateDirectory(_dir);
            yield return new WaitForSecondsRealtime(2f);
            PracticeMatchController.OverrideSeconds = 180f;
            PracticeMatchController.OverrideTeamSize = 2;
            PracticeMatchController.OverrideDifficulty = Core.Difficulty.Normal; // Blue plays at Hard in demo mode
            PracticeMatchController.DemoMode = true;
            SceneFlow.ToPractice();

            PracticeMatchController m = null;
            while (m == null || m.Sim == null || m.Sim.Phase != Core.MatchPhase.Playing)
            {
                m = PracticeMatchController.Current;
                yield return null;
            }

            int frame = 0;
            var events = new StringWriter();
            m.Sim.GoalScored += team => events.WriteLine($"goal {frame} {team}");
            Time.captureFramerate = 30;
            int total = Mathf.RoundToInt(_seconds * 30f);
            var wait = new WaitForEndOfFrame();
            for (; frame < total; frame++)
            {
                yield return wait;
                var tex = ScreenCapture.CaptureScreenshotAsTexture(_scale);
                File.WriteAllBytes(Path.Combine(_dir, $"f{frame:D5}.jpg"), tex.EncodeToJPG(95));
                Destroy(tex);
            }
            File.WriteAllText(Path.Combine(_dir, "events.txt"), events.ToString());
            Debug.Log($"[MFR] Video frames saved: {total} in {_dir} ({Screen.width * _scale}x{Screen.height * _scale})");
            Application.Quit();
        }

        private void LateUpdate()
        {
            // The keyboard help strip and the pause button are not part of a store video.
            var m = PracticeMatchController.Current;
            if (m == null || m.Hud == null) return;
            if (_hint == null)
                foreach (var t in m.Hud.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Hint") _hint = t;
                    else if (t.name == "Pause") _pause = t;
                }
            if (_hint != null && _hint.gameObject.activeSelf) _hint.gameObject.SetActive(false);
            if (_pause != null && _pause.gameObject.activeSelf) _pause.gameObject.SetActive(false);
        }
    }
}
