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
            yield return new WaitForSecondsRealtime(0.4f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mfrdiag") >= 0)
            {
                var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                var lit = GameAssets.Instance.Lit;
                Debug.Log($"[MFR] diag rp={urp?.name} quality={QualitySettings.GetQualityLevel()} lit={lit?.shader?.name} supported={lit?.shader?.isSupported} " +
                          $"renderers={FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Length} msaa={urp?.msaaSampleCount} shadowDist={urp?.shadowDistance} scale={urp?.renderScale}");
                yield return new WaitForSecondsRealtime(0.3f);
                urp.shadowDistance = 0f;
                yield return new WaitForSecondsRealtime(0.5f);
                Shot("d1-noshadows");
                yield return new WaitForSecondsRealtime(0.4f);
                yield return new WaitForSecondsRealtime(0.3f);
                urp.msaaSampleCount = 1;
                yield return new WaitForSecondsRealtime(0.5f);
                Shot("d2-nomsaa");
                yield return new WaitForSecondsRealtime(0.4f);
                yield return new WaitForSecondsRealtime(0.3f);
                urp.renderScale = 1f;
                yield return new WaitForSecondsRealtime(0.5f);
                Shot("d3-scale1");
                yield return new WaitForSecondsRealtime(0.4f);
                yield return new WaitForSecondsRealtime(0.3f);
                Application.Quit();
                yield break;
            }
            // The first-launch walkthrough: welcome, pass & shoot, skill moves.
            MainMenu.Current?.ShowIntro();
            yield return new WaitForSecondsRealtime(0.8f);
            Shot("0a-intro");
            yield return new WaitForSecondsRealtime(0.4f);
            var intro = FindFirstObjectByType<IntroTutorial>();
            intro?.Jump(1);
            yield return new WaitForSecondsRealtime(0.8f);
            Shot("0b-intro-move");
            yield return new WaitForSecondsRealtime(0.4f);
            intro?.Jump(3);
            yield return new WaitForSecondsRealtime(0.8f);
            Shot("0c-intro-skill");
            yield return new WaitForSecondsRealtime(0.4f);
            intro?.Jump(5);
            yield return new WaitForSecondsRealtime(0.8f);
            Shot("0d-intro-modes");
            yield return new WaitForSecondsRealtime(0.4f);
            intro?.Close();
            yield return new WaitForSecondsRealtime(0.5f);
            MainMenu.Current?.OpenSettings();
            yield return new WaitForSecondsRealtime(0.6f);
            Shot("1b-settings");
            yield return new WaitForSecondsRealtime(0.4f);
            MainMenu.Current?.OpenHowTo();
            yield return new WaitForSecondsRealtime(0.6f);
            Shot("1c-howto");
            yield return new WaitForSecondsRealtime(0.4f);
            MainMenu.Current?.OpenLocker();
            yield return new WaitForSecondsRealtime(1.0f);
            Shot("2a-locker");
            yield return new WaitForSecondsRealtime(0.4f);
            if (Platform.OnlineAvailable) {
            MainMenu.Current?.OpenRanked();
            yield return new WaitForSecondsRealtime(1.0f);
            Shot("2b-ranked");
            yield return new WaitForSecondsRealtime(0.4f);
            MainMenu.Current?.OpenFriends();
            yield return new WaitForSecondsRealtime(0.5f);
            Shot("2c-friends");
            yield return new WaitForSecondsRealtime(0.4f);
            MainMenu.PrepareOnline();
            MFR.Net.OnlineSession.Ensure().Host(MFR.Core.Net.MatchMode.Friends, 1);
            MainMenu.Current?.OpenLobby();
            yield return new WaitForSecondsRealtime(2.5f);
            Shot("2d-lobby");
            yield return new WaitForSecondsRealtime(0.4f);
            MFR.Net.OnlineSession.Instance?.Leave();
            yield return new WaitForSecondsRealtime(0.5f);
            }
            MainMenu.Current?.OpenPractice();
            yield return new WaitForSecondsRealtime(0.5f);
            Shot("2-practice-setup");
            yield return new WaitForSecondsRealtime(0.4f);
            MainMenu.Current?.OpenCup();
            yield return new WaitForSecondsRealtime(0.5f);
            Shot("2e-cup");
            yield return new WaitForSecondsRealtime(0.4f);
            // The guided tutorial: first lesson, a middle one, and the finish card.
            SceneFlow.ToTutorial();
            yield return new WaitForSecondsRealtime(5.5f);
            Shot("3a-tutorial");
            yield return new WaitForSecondsRealtime(0.4f);
            PracticeMatchController.Current?.Tutorial?.Jump(3);
            yield return new WaitForSecondsRealtime(1.2f);
            Shot("3b-tutorial-skill");
            yield return new WaitForSecondsRealtime(0.4f);
            PracticeMatchController.Current?.Tutorial?.Jump(6);
            yield return new WaitForSecondsRealtime(1.2f);
            Shot("3c-tutorial-done");
            yield return new WaitForSecondsRealtime(0.4f);

            // A 4v4 match with keepers.
            PracticeMatchController.OverrideSeconds = 25f;
            PracticeMatchController.OverrideTeamSize = 4;
            SceneFlow.ToPractice();
            yield return new WaitForSecondsRealtime(1.2f);
            Shot("3-countdown");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return new WaitForSecondsRealtime(5f);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("4-play");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return new WaitForSecondsRealtime(4f);
            Shot("5-play");
            yield return new WaitForSecondsRealtime(0.4f);
            var m = PracticeMatchController.Current;
            if (m != null)
            {
                // A sliding tackle on the run.
                var me = m.Sim.Players[m.Switcher.ControlledId];
                if (m.Sim.Possession.OwnerId == me.Id) m.Sim.Possession.Reset();
                me.Vel = me.Facing * 7f;
                m.Hud.Input.Assembler.PressTackle();
                yield return new WaitForSecondsRealtime(0.22f);
                Shot("5b-slide");
                yield return new WaitForSecondsRealtime(1.2f);
                // A rainbow flick.
                me = m.Sim.Players[m.Switcher.ControlledId];
                m.Sim.Possession.GiveTo(me.Id);
                yield return new WaitForSecondsRealtime(0.2f);
                m.Hud.Input.Assembler.PressSkill();
                yield return new WaitForSecondsRealtime(0.35f);
                Shot("5c-rainbow");
                yield return new WaitForSecondsRealtime(1.0f);
                // A shot past a keeper caught off his line.
                float hl = m.Sim.Geometry.HalfLength;
                m.Sim.Players[MFR.Core.Squad.RedKeeper].Pos = new System.Numerics.Vector2(hl - 4f, -6f);
                m.Sim.Possession.Reset();
                m.Sim.Ball.Place(new System.Numerics.Vector3(hl - 3f, 0.22f, 0.8f));
                m.Sim.Ball.Kick(new System.Numerics.Vector3(26f, 1.2f, 0f));
            }
            yield return new WaitForSecondsRealtime(0.5f);
            Shot("6-goal");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return new WaitForSecondsRealtime(1.0f);
            Shot("7-goal-later");
            yield return new WaitForSecondsRealtime(0.4f);
            m?.Pause.Open();
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("8-pause");
            yield return new WaitForSecondsRealtime(0.4f);
            m?.Pause.Close();
            yield return new WaitForSecondsRealtime(60f);
            Shot("9-results");
            yield return new WaitForSecondsRealtime(0.4f);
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
