using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Turns stick + button state into one PlayerInput per simulation tick. Presses latch until a tick consumes
    /// them, so a tap shorter than a tick is never lost and never counted twice.
    /// </summary>
    public sealed class InputAssembler
    {
        /// <summary>Stick in screen space: x right, y up. The camera looks along +Z, so this maps straight onto the pitch.</summary>
        public Vector2 Stick;
        public bool SprintHeld;

        private bool _shootDown;
        private bool _shootTapLatched;
        private bool _pass, _tackle, _switch, _skill;

        public void SetShootDown(bool down)
        {
            if (down && !_shootDown) _shootTapLatched = true;
            _shootDown = down;
        }

        public void PressPass() => _pass = true;
        public void PressTackle() => _tackle = true;
        public void PressSwitch() => _switch = true;
        public void PressSkill() => _skill = true;

        public bool ShootDown => _shootDown;

        public PlayerInput Build()
        {
            var input = new PlayerInput
            {
                Move = new System.Numerics.Vector2(Stick.x, Stick.y),
                Sprint = SprintHeld,
                PassPressed = _pass,
                ShootHeld = _shootDown || _shootTapLatched,
                TacklePressed = _tackle,
                SwitchPressed = _switch,
                SkillPressed = _skill,
            };
            _pass = _tackle = _switch = _skill = false;
            _shootTapLatched = false;
            return input;
        }

        public void Clear()
        {
            Stick = Vector2.zero;
            SprintHeld = false;
            _shootDown = _shootTapLatched = _pass = _tackle = _switch = _skill = false;
        }
    }
}
