using MFR.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayerInput = MFR.Core.PlayerInput;

namespace MFR.Game
{
    /// <summary>
    /// The local human's controls: on-screen joystick and buttons, plus keyboard and gamepad for the Editor
    /// (WASD/arrows move, Shift sprint, J pass, K hold to shoot, L tackle, Space switch).
    /// </summary>
    public sealed class TouchInputSource : MonoBehaviour
    {
        public VirtualJoystick Joystick;
        public ActionButton Shoot, Pass, Tackle, Sprint, Switch;

        private readonly InputAssembler _assembler = new InputAssembler();
        private bool _wired;

        public InputAssembler Assembler => _assembler;

        public void Wire()
        {
            if (_wired) return;
            _wired = true;
            if (Shoot != null) { Shoot.Pressed += () => _assembler.SetShootDown(true); Shoot.Released += () => _assembler.SetShootDown(false); }
            if (Pass != null) Pass.Pressed += _assembler.PressPass;
            if (Tackle != null) Tackle.Pressed += _assembler.PressTackle;
            if (Switch != null) Switch.Pressed += _assembler.PressSwitch;
        }

        private void Update()
        {
            Vector2 stick = Joystick != null ? Joystick.Value : Vector2.zero;
            bool sprint = Sprint != null && Sprint.Held;

            var kb = Keyboard.current;
            if (kb != null)
            {
                Vector2 k = Vector2.zero;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) k.x -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) k.x += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) k.y -= 1;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) k.y += 1;
                if (k != Vector2.zero) stick = k.normalized;
                sprint |= kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (kb.jKey.wasPressedThisFrame) _assembler.PressPass();
                if (kb.lKey.wasPressedThisFrame) _assembler.PressTackle();
                if (kb.spaceKey.wasPressedThisFrame) _assembler.PressSwitch();
                if (kb.kKey.wasPressedThisFrame) _assembler.SetShootDown(true);
                if (kb.kKey.wasReleasedThisFrame) _assembler.SetShootDown(false);
            }

            var pad = Gamepad.current;
            if (pad != null)
            {
                var ls = pad.leftStick.ReadValue();
                if (ls.sqrMagnitude > 0.04f) stick = Vector2.ClampMagnitude(ls, 1f);
                sprint |= pad.rightTrigger.isPressed || pad.leftShoulder.isPressed;
                if (pad.buttonSouth.wasPressedThisFrame) _assembler.PressPass();
                if (pad.buttonWest.wasPressedThisFrame) _assembler.PressTackle();
                if (pad.buttonNorth.wasPressedThisFrame) _assembler.PressSwitch();
                if (pad.buttonEast.wasPressedThisFrame) _assembler.SetShootDown(true);
                if (pad.buttonEast.wasReleasedThisFrame) _assembler.SetShootDown(false);
            }

            _assembler.Stick = stick;
            _assembler.SprintHeld = sprint;
        }

        /// <summary>Consumes this tick's input.</summary>
        public PlayerInput Read() => _assembler.Build();

        public void ResetState()
        {
            _assembler.Clear();
            Joystick?.Release();
        }
    }
}
