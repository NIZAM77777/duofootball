using UnityEngine;

namespace MFR.Game
{
    /// <summary>Pause overlay: resume, restart, quit to menu. Opens on the pause button or when the app is backgrounded.</summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public TickRunner Runner;
        public HudController Hud;
        public bool IsOpen { get; private set; }

        private GameObject _root;

        public void Build()
        {
            var canvas = Ui.Canvas("PauseMenu", 30);
            canvas.transform.SetParent(transform, false);
            _root = canvas.gameObject;
            var dim = Ui.Image("Dim", canvas.transform, new Color(0f, 0f, 0f, 0.6f), null, true);
            Ui.Stretch(dim.rectTransform);
            var panel = Ui.Panel("Panel", canvas.transform, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 700));
            var title = Ui.Text("Title", panel.transform, "PAUSED", 80, Color.white);
            Ui.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -80), new Vector2(600, 100));
            var stack = Ui.Rect("Buttons", panel.transform);
            Ui.Place(stack, new Vector2(0.5f, 0.5f), new Vector2(0, -70), new Vector2(480, 380));
            Ui.VStack(stack, 26);
            Ui.Size(Ui.Button("Resume", stack, "RESUME", new Color(0.2f, 0.75f, 0.35f), Close), 104);
            Ui.Size(Ui.Button("Restart", stack, "RESTART", new Color(0.2f, 0.5f, 0.95f), SceneFlow.ToPractice), 104);
            Ui.Size(Ui.Button("Quit", stack, "QUIT TO MENU", new Color(0.85f, 0.3f, 0.3f), SceneFlow.ToMenu), 104);
            _root.SetActive(false);
        }

        public void Open()
        {
            if (IsOpen || Runner == null || Runner.Sim == null || Runner.Sim.Phase == MFR.Core.MatchPhase.FullTime) return;
            IsOpen = true;
            Runner.Paused = true;
            Runner.Sim.CancelCharges(); // a held SHOOT must not fire on resume
            Hud?.Input?.ResetState();
            Hud?.SetControlsVisible(false);
            AudioDirector.Instance?.SetPaused(true);
            _root.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _root.SetActive(false);
            Hud?.Input?.ResetState();
            Hud?.SetControlsVisible(true);
            AudioDirector.Instance?.SetPaused(false);
            Runner.Paused = false;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Open();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus && Application.isMobilePlatform) Open();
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
