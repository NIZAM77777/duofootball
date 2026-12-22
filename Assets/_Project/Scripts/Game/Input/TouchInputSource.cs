using MFR.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayerInput = MFR.Core.PlayerInput;

namespace MFR.Game
{
    /// <summary>
    /// The local human's controls: on-screen joystick and buttons, plus keyboard and gamepad for the Editor
    /// (WASD/arrows move, Shift sprint, J pass, Space (or K) hold to shoot, L tackle, I skill move, Q switch).
    /// </summary>
    public sealed class TouchInputSource : MonoBehaviour
    {
        public VirtualJoystick Joystick;
        public ActionButton Shoot, Pass, Tackle, Sprint, Switch, Skill;

        private readonly InputAssembler _assembler = new InputAssembler();
        private bool _wired;
        private bool _shootKey;

        public InputAssembler Assembler => _assembler;

        public void Wire()
        {
            if (_wired) return;
            _wired = true;
            if (Shoot != null) { Shoot.Pressed += () => _assembler.SetShootDown(true); Shoot.Released += () => _assembler.SetShootDown(false); }
            if (Pass != null) Pass.Pressed += _assembler.PressPass;
            if (Tackle != null) Tackle.Pressed += _assembler.PressTackle;
            if (Switch != null) Switch.Pressed += _assembler.PressSwitch;
            if (Skill != null) Skill.Pressed += _assembler.PressSkill;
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
                // Two hand positions: WASD + J/K/L/I, or arrows + Z/X/C/V.
                if (kb.jKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame) _assembler.PressPass();
                if (kb.lKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame) _assembler.PressTackle();
                if (kb.iKey.wasPressedThisFrame || kb.vKey.wasPressedThisFrame) _assembler.PressSkill();
                if (kb.qKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame) _assembler.PressSwitch();
                bool shootWas = _shootKey;
                _shootKey = kb.spaceKey.isPressed || kb.kKey.isPressed || kb.xKey.isPressed;
                if (_shootKey && !shootWas) _assembler.SetShootDown(true);
                if (!_shootKey && shootWas) _assembler.SetShootDown(false);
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
                if (pad.rightShoulder.wasPressedThisFrame) _assembler.PressSkill();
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
            _shootKey = false;
            Joystick?.Release();
        }
    }
}
