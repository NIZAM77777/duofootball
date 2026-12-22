using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>
    /// Developer tool for store art: "-mfrcover &lt;file.png&gt;" plays a match until an attacker is on the ball,
    /// freezes it, frames a low action shot, puts the game's title on top and saves one image at the window's size
    /// (run it at 1920x1080, 800x1200 and 800x800 for CrazyGames' three covers). Does nothing otherwise.
    /// </summary>
    public sealed class CoverDirector : MonoBehaviour
    {
        private string _file;
        private int _superSize = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-mfrcover");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("CoverDirector");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<CoverDirector>();
            d._file = Path.GetFullPath(args[i + 1]);
            // "-mfrcoverscale 2" renders at twice the window size (for covers taller than the screen).
            int s = Array.IndexOf(args, "-mfrcoverscale");
            if (s >= 0 && s + 1 < args.Length && int.TryParse(args[s + 1], out int n)) d._superSize = Mathf.Clamp(n, 1, 4);
        }

        private IEnumerator Start()
        {
            GameSettings.TutorialDone = true;
            yield return new WaitForSecondsRealtime(2f);
            PracticeMatchController.OverrideSeconds = 120f;
            PracticeMatchController.OverrideTeamSize = 2;
            PracticeMatchController.OverrideDifficulty = Core.Difficulty.Hard;
            SceneFlow.ToPractice();
            yield return new WaitForSecondsRealtime(9f);

            // Wait for an outfielder carrying the ball forward in the attacking half: the most "football" moment.
            PracticeMatchController m = null;
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until)
            {
                m = PracticeMatchController.Current;
                var sim = m != null ? m.Sim : null;
                if (sim != null && sim.Possession.OwnerId.HasValue)
                {
                    var p = sim.Players[sim.Possession.OwnerId.Value];
                    float attack = p.Team == Core.Team.Blue ? 1f : -1f;
                    bool forward = p.Pos.X * attack > 3f && p.Pos.X * attack < sim.Geometry.HalfLength - 6f;
                    if (!p.IsKeeper && forward && p.Vel.Length() > 3f) break;
                }
                yield return null;
            }
            if (m == null) { Application.Quit(); yield break; }

            m.Runner.Paused = true;
            foreach (var c in m.Hud.GetComponentsInChildren<Canvas>(true)) c.enabled = false;
            // No game markers in store art: hide the gold "you control this one" rings.
            // (The views switch the ring back on every frame, so hide its renderer instead.)
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "ControlRing" && t.TryGetComponent<Renderer>(out var r)) r.enabled = false;
            Frame(m);
            BuildTitle();
            yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(0.5f);
            Directory.CreateDirectory(Path.GetDirectoryName(_file));
            ScreenCapture.CaptureScreenshot(_file, _superSize);
            yield return new WaitForSecondsRealtime(1.5f);
            Debug.Log($"[MFR] Cover saved: {_file} ({Screen.width * _superSize}x{Screen.height * _superSize})");
            Application.Quit();
        }

        /// <summary>A low camera beside and behind the ball carrier, looking toward the goal he attacks.</summary>
        private static void Frame(PracticeMatchController m)
        {
            var sim = m.Sim;
            var carrier = sim.Players[sim.Possession.OwnerId.Value];
            float dir = carrier.Team == Core.Team.Blue ? 1f : -1f;
            var mc = m.MatchCam;
            mc.enabled = false;
            var cam = mc.Cam;
            Vector3 ball = m.BallView.transform.position;
            float aspect = (float)Screen.width / Screen.height;
            // Portrait needs a wider vertical view to keep players, goal and title in frame.
            cam.fieldOfView = aspect < 0.9f ? 62f : aspect < 1.2f ? 52f : 42f;
            float back = aspect < 0.9f ? 8.5f : 7f;
            cam.transform.position = ball + new Vector3(-dir * back, 3.4f, -5.5f);
            cam.transform.LookAt(ball + new Vector3(dir * 4f, 0.9f, 1.2f));
        }

        /// <summary>The game's title, centred near the top over a soft dark fade (the only text CrazyGames allows).</summary>
        private static void BuildTitle()
        {
            var canvas = Ui.Canvas("Cover", 200);
            var root = (RectTransform)canvas.transform;
            float aspect = (float)Screen.width / Screen.height;

            var fadeTex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) fadeTex.SetPixel(0, y, new Color(0.02f, 0.05f, 0.14f, Mathf.Pow(y / 63f, 1.6f) * 0.8f));
            fadeTex.Apply();
            var fade = new GameObject("Fade", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            fade.transform.SetParent(root, false);
            fade.texture = fadeTex;
            fade.rectTransform.anchorMin = new Vector2(0f, aspect < 0.9f ? 0.6f : 0.5f);
            fade.rectTransform.anchorMax = Vector2.one;
            fade.rectTransform.offsetMin = fade.rectTransform.offsetMax = Vector2.zero;

            // CrazyGames draws its "New" / "Updated" labels over the top-left corner of a cover (about 40% of the
            // width and 20-30% of the height), so the title sits right of that corner on the wide and square covers
            // and below it on the tall one.
            float top = aspect < 0.9f ? -330f : aspect < 1.2f ? -140f : -70f;
            float cx = aspect < 0.9f ? 0.5f : aspect < 1.2f ? 0.62f : 0.63f;
            float k = aspect < 1.2f ? 1.25f : 1f;
            var t1 = Ui.Text("Mini", root, "GOAL RUSH", Mathf.RoundToInt(120 * k), Color.white);
            Ui.Place(t1.rectTransform, new Vector2(cx, 1f), new Vector2(0, top), new Vector2(1900, 170 * k), new Vector2(0.5f, 1f));
            Shadowed(t1, 6f);
            var t2 = Ui.Text("Rivals", root, "ARENA", Mathf.RoundToInt(230 * k), Palette.Gold);
            Ui.Place(t2.rectTransform, new Vector2(cx, 1f), new Vector2(0, top - 140 * k), new Vector2(1900, 280 * k), new Vector2(0.5f, 1f));
            Shadowed(t2, 10f);
        }

        /// <summary>One soft drop shadow (the default 4-way outline smears into a ghost copy on big titles).</summary>
        private static void Shadowed(Text t, float d)
        {
            var o = t.GetComponent<Outline>();
            if (o != null) DestroyImmediate(o);
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.02f, 0.05f, 0.14f, 0.85f);
            sh.effectDistance = new Vector2(d * 0.5f, -d);
        }
    }
}
