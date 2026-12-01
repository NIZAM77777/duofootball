using System.Collections;
using System.IO;
using MFR.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MFR.Game.Tests
{
    public class MatchScenePlayTests
    {
        private readonly System.Collections.Generic.List<string> _ourErrors = new System.Collections.Generic.List<string>();

        [SetUp]
        public void SetUp()
        {
            PracticeMatchController.OverrideSeconds = 180f;
            PracticeMatchController.OverrideDifficulty = Difficulty.Normal;
            // The Editor sometimes logs unrelated package import errors during a batch run; fail only on errors
            // and exceptions raised by the game's own code.
            LogAssert.ignoreFailingMessages = true;
            _ourErrors.Clear();
            Application.logMessageReceived += Capture;
        }

        private void Capture(string msg, string stack, LogType type)
        {
            if ((type == LogType.Exception || type == LogType.Error || type == LogType.Assert) && (stack.Contains("MFR.") || msg.Contains("MFR")))
                _ourErrors.Add(msg + "\n" + stack);
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= Capture;
            PracticeMatchController.OverrideSeconds = null;
            PracticeMatchController.OverrideDifficulty = null;
            PracticeMatchController.OverrideTeamSize = null;
            Assert.That(_ourErrors, Is.Empty, "game code logged errors");
        }

        [UnityTest]
        public IEnumerator OneVsOne_Practice_ShowsTwoFootballers_AndPlays()
        {
            PracticeMatchController.OverrideTeamSize = 1;
            yield return LoadMatch();
            var m = PracticeMatchController.Current;
            Assert.That(m.Footballers[1].gameObject.activeSelf, Is.False);
            Assert.That(m.Footballers[3].gameObject.activeSelf, Is.False);
            Assert.That(m.Footballers[0].gameObject.activeSelf && m.Footballers[2].gameObject.activeSelf, Is.True);
            yield return WaitReal(4.5f);
            Assert.That(m.Sim.TimeRemaining, Is.LessThan(180f));
            Assert.That(m.Switcher.ControlledId, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator ShortMatch_EndsWithResultsScreen()
        {
            PracticeMatchController.OverrideSeconds = 2f;
            yield return LoadMatch();
            var m = PracticeMatchController.Current;
            float t = 0f;
            while (!m.Results.IsOpen && t < 25f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.That(m.Sim.Phase, Is.EqualTo(MatchPhase.FullTime));
            Assert.That(m.Results.IsOpen, Is.True, "results screen shown");
            Assert.That(GameObject.Find("Again"), Is.Not.Null, "PLAY AGAIN button");
        }

        private static IEnumerator LoadMatch()
        {
            SceneManager.LoadScene(SceneFlow.MatchScene);
            float t = 0f;
            while (PracticeMatchController.Current == null && t < 10f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.That(PracticeMatchController.Current, Is.Not.Null, "Match scene did not start");
        }

        private static IEnumerator WaitReal(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator MatchScene_Loads_AndClockRuns()
        {
            yield return LoadMatch();
            var m = PracticeMatchController.Current;
            Assert.That(m.Sim.Phase, Is.EqualTo(MatchPhase.Countdown));
            yield return WaitReal(5f);
            Assert.That(m.Sim.Phase, Is.EqualTo(MatchPhase.Playing).Or.EqualTo(MatchPhase.GoalScored));
            Assert.That(m.Sim.TimeRemaining, Is.LessThan(180f));
        }

        [UnityTest]
        public IEnumerator BallView_FollowsSim()
        {
            yield return LoadMatch();
            yield return WaitReal(4f);
            var m = PracticeMatchController.Current;
            for (int i = 0; i < 30; i++)
            {
                yield return null; // resumes after this frame's Update, before the views' LateUpdate
                var v = m.Sim.Ball.Velocity;
                float frameTravel = new System.Numerics.Vector3(v.X, v.Y, v.Z).Length() * Time.deltaTime;
                Assert.That(Vector3.Distance(m.BallView.Position, m.Runner.BallPosition), Is.LessThan(0.3f + frameTravel));
                var b = m.Sim.Ball.Position;
                Assert.That(Vector3.Distance(m.BallView.Position, new Vector3(b.X, b.Y, b.Z)), Is.LessThan(1.0f), "within a tick of the sim");
            }
        }

        [UnityTest]
        public IEnumerator Pause_StopsClock()
        {
            yield return LoadMatch();
            yield return WaitReal(4f);
            var m = PracticeMatchController.Current;
            m.Pause.Open();
            Assert.That(m.Pause.IsOpen, Is.True);
            float t = m.Sim.TimeRemaining;
            yield return WaitReal(1f);
            Assert.That(m.Sim.TimeRemaining, Is.EqualTo(t));
            m.Pause.Close();
            yield return WaitReal(1f);
            Assert.That(m.Sim.TimeRemaining, Is.LessThan(t));
        }

        [UnityTest]
        public IEnumerator Menu_Practice_StartsMatch()
        {
            SceneManager.LoadScene(SceneFlow.MenuScene);
            yield return null;
            yield return null;
            Assert.That(MainMenu.Current, Is.Not.Null);
            MainMenu.Current.OpenPractice();
            yield return null;
            var play = GameObject.Find("Play");
            Assert.That(play, Is.Not.Null, "PLAY button");
            play.GetComponent<Button>().onClick.Invoke();
            float t = 0f;
            while (PracticeMatchController.Current == null && t < 10f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.That(PracticeMatchController.Current, Is.Not.Null);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneFlow.MatchScene));
        }

        [UnityTest]
        public IEnumerator HumanInput_MovesControlledPlayer()
        {
            yield return LoadMatch();
            var m = PracticeMatchController.Current;
            yield return WaitReal(3.3f);
            int id = m.Switcher.ControlledId;
            var start = m.Sim.Players[id].Pos;
            m.Hud.Input.Assembler.Stick = Vector2.up; // TouchInputSource overwrites per frame; drive via assembler in LateUpdate
            float end = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < end)
            {
                m.Hud.Input.enabled = false;
                m.Hud.Input.Assembler.Stick = Vector2.up;
                yield return null;
            }
            m.Hud.Input.enabled = true;
            float moved = m.Sim.Players[id].Pos.Y - start.Y;
            Assert.That(moved > 1f || m.Switcher.ControlledId != id, Is.True, $"controlled player moved {moved} m toward +Z");
        }

        /// <summary>Not a gate: renders the menu and the match to PNGs for a visual check.</summary>
        [UnityTest, Explicit, Category("Screenshots")]
        public IEnumerator Screenshots()
        {
            string dir = Path.GetFullPath("TestResults/screens");
            Directory.CreateDirectory(dir);
            SceneManager.LoadScene(SceneFlow.MenuScene);
            yield return WaitReal(2.5f);
            Capture(Path.Combine(dir, "menu.png"));
            yield return LoadMatch();
            yield return WaitReal(1.0f);
            Capture(Path.Combine(dir, "match-countdown.png"));
            yield return WaitReal(6f);
            Capture(Path.Combine(dir, "match-play.png"));
            var m = PracticeMatchController.Current;
            // Force a goal to see the celebration.
            m.Sim.Possession.Reset();
            m.Sim.Ball.Place(new System.Numerics.Vector3(18f, 0.22f, 0.5f));
            m.Sim.Ball.Kick(new System.Numerics.Vector3(25f, 1f, 0f));
            yield return WaitReal(0.9f);
            Capture(Path.Combine(dir, "match-goal.png"));
            m.Pause.Open();
            yield return null;
            Capture(Path.Combine(dir, "pause.png"));
        }

        private static void Capture(string path)
        {
            var cam = Camera.main;
            int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            // Overlay canvases are not in the camera render; also grab the full screen if available.
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(rt);
            Object.Destroy(tex);
            ScreenCapture.CaptureScreenshot(path.Replace(".png", "-screen.png"));
        }
    }
}
