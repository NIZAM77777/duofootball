using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Practice: pauses the match (resume, restart, quit), also when the app is backgrounded.
    /// Online: the match can't stop for everyone, so this is a menu over the live game (resume, leave).
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public TickRunner Runner;
        public HudController Hud;
        public bool Online;
        public System.Action OnLeave;
        public bool IsOpen { get; private set; }

        private GameObject _root;

        public void Build()
        {
            var canvas = Ui.Canvas("PauseMenu", 30);
            canvas.transform.SetParent(transform, false);
            _root = canvas.gameObject;
            var dim = Ui.Image("Dim", canvas.transform, new Color(0f, 0f, 0f, Online ? 0.35f : 0.6f), null, true);
            Ui.Stretch(dim.rectTransform);
            var panel = Ui.Panel("Panel", canvas.transform, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, Online ? 560 : 700));
            var title = Ui.Text("Title", panel.transform, Online ? "MENU" : "PAUSED", 80, Color.white);
            Ui.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -80), new Vector2(600, 100));
            var stack = Ui.Rect("Buttons", panel.transform);
            Ui.Place(stack, new Vector2(0.5f, 0.5f), new Vector2(0, Online ? -50 : -70), new Vector2(480, Online ? 250 : 380));
            Ui.VStack(stack, 26);
            Ui.Size(Ui.Button("Resume", stack, "RESUME", new Color(0.2f, 0.75f, 0.35f), Close), 104);
            if (Online)
            {
                Ui.Place(Ui.Text("Note", panel.transform, "The match keeps going while this is open", 28, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter, FontStyle.Normal).rectTransform,
                    new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(600, 40));
                Ui.Size(Ui.Button("Leave", stack, "LEAVE MATCH", new Color(0.85f, 0.3f, 0.3f), () => OnLeave?.Invoke()), 104);
            }
            else
            {
                Ui.Size(Ui.Button("Restart", stack, "RESTART", new Color(0.2f, 0.5f, 0.95f), SceneFlow.ToPractice), 104);
                Ui.Size(Ui.Button("Quit", stack, "QUIT TO MENU", new Color(0.85f, 0.3f, 0.3f), SceneFlow.ToMenu), 104);
            }
            _root.SetActive(false);
        }

        public void Open()
        {
            if (IsOpen) return;
            if (!Online && (Runner == null || Runner.Sim == null || Runner.Sim.Phase == MatchPhase.FullTime)) return;
            IsOpen = true;
            if (!Online)
            {
                Runner.Paused = true;
                Runner.Sim.CancelCharges(); // a held SHOOT must not fire on resume
                AudioDirector.Instance?.SetPaused(true);
            }
            Hud?.Input?.ResetState();
            Hud?.SetControlsVisible(false);
            _root.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _root.SetActive(false);
            Hud?.Input?.ResetState();
            Hud?.SetControlsVisible(true);
            if (!Online)
            {
                AudioDirector.Instance?.SetPaused(false);
                Runner.Paused = false;
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && !Online) Open();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus && !Online && Application.isMobilePlatform) Open();
        }

        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (IsOpen) Close(); else Open();
            }
        }
    }
}
