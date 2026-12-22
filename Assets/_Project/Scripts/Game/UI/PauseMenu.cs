using MFR.Core;
using UnityEngine;
using UnityEngine.UI;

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
            var panel = Ui.Card("Panel", canvas.transform, Online ? "MENU" : "PAUSED", new Vector2(700, Online ? 640 : 760));
            var stack = Ui.Rect("Buttons", panel.transform);
            Ui.Place(stack, new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(520, Online ? 250 : 490), new Vector2(0.5f, 0f));
            Ui.VStack(stack, 24);
            Ui.Size(Ui.Button("Resume", stack, "RESUME", Ui.ButtonGreen, Close, 50), 120);
            if (Online)
            {
                Ui.Place(Ui.Text("Note", panel.transform, "The match keeps going while this is open", 28, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Normal, false).rectTransform,
                    new Vector2(0.5f, 1f), new Vector2(0, -Ui.TitleBarHeight - 40), new Vector2(640, 40));
                Ui.Size(Ui.Button("Leave", stack, "LEAVE MATCH", Ui.ButtonRed, () => OnLeave?.Invoke()), 104);
            }
            else
            {
                Button sound = null;
                sound = Ui.Button("Sound", stack, "", Ui.ButtonGrey, () =>
                {
                    bool on = !(GameSettings.Sound || GameSettings.Music);
                    GameSettings.Sound = on;
                    GameSettings.Music = on;
                    PaintSound(sound);
                });
                PaintSound(sound);
                Ui.Size(sound, 96);
                Ui.Size(Ui.Button("Restart", stack, "RESTART", Ui.ButtonBlue, SceneFlow.ToPractice), 96);
                Ui.Size(Ui.Button("Quit", stack, "QUIT TO MENU", Ui.ButtonRed, SceneFlow.ToMenu), 96);
            }
            _root.SetActive(false);
        }

        private static void PaintSound(UnityEngine.UI.Button b)
        {
            bool on = GameSettings.Sound || GameSettings.Music;
            Ui.SetLabel(b, on ? "SOUND: ON" : "SOUND: OFF");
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
            if (!Online) CrazyGames.GameplayStop();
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
                CrazyGames.GameplayStart();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && !Online) Open();
        }

        private void OnApplicationFocus(bool focus)
        {
            // Phones, and browsers when the player clicks away from the game: don't keep playing unattended.
            if (!focus && !Online && (Application.isMobilePlatform || Platform.IsWeb)) Open();
        }

        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            // P as well as Esc: in a browser Esc first leaves fullscreen.
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
            {
                if (IsOpen) Close(); else Open();
            }
        }
    }
}
