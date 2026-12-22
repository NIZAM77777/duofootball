using System;
using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Drives the fixed 50 Hz simulation from Unity's variable frame rate and keeps the last two states so views
    /// can interpolate. Never runs more than MaxCatchUpTicks per frame (phone calls, hitches).
    /// </summary>
    public sealed class TickRunner : MonoBehaviour, IMatchView
    {
        public const int MaxCatchUpTicks = 5;

        public MatchSim Sim { get; private set; }
        public Func<PlayerInput[]> InputProvider;
        public bool Paused;
        /// <summary>Game-speed multiplier for slow motion (1 = normal).</summary>
        public float TimeScale = 1f;
        /// <summary>The match's pace (Practice GAME SPEED: slow, normal, fast); multiplies <see cref="TimeScale"/>.</summary>
        public float Pace = 1f;
        /// <summary>Interpolation factor between the previous and current tick, 0..1.</summary>
        public float Alpha { get; private set; }

        /// <summary>Raised after every simulation tick.</summary>
        public event Action Ticked;

        private float _accumulator;
        private Vector3[] _prevPlayers, _curPlayers;
        private Vector3 _prevBall, _curBall;
        private readonly PlayerInput[] _idle = new PlayerInput[Squad.MaxPlayers];

        public void Init(MatchSim sim)
        {
            Sim = sim;
            int n = sim.Players.Count;
            _prevPlayers = new Vector3[n];
            _curPlayers = new Vector3[n];
            Snapshot();
            Array.Copy(_curPlayers, _prevPlayers, n);
            _prevBall = _curBall;
            _accumulator = 0f;
        }

        /// <summary>How many fixed ticks to run this frame; caps catch-up and keeps the leftover time.</summary>
        public static int TicksToRun(ref float accumulator, float frameDt, float dt, int max)
        {
            if (frameDt <= 0f) return 0;
            accumulator += frameDt;
            int n = (int)(accumulator / dt);
            if (n > max)
            {
                n = max;
                accumulator = Mathf.Min(accumulator - n * dt, dt);
            }
            else
            {
                accumulator -= n * dt;
            }
            if (accumulator < 0f) accumulator = 0f;
            return n;
        }

        private void Update()
        {
            if (Sim == null || Paused) return;
            float dt = Sim.Config.Dt;
            int n = TicksToRun(ref _accumulator, Time.unscaledDeltaTime * TimeScale * Pace, dt, MaxCatchUpTicks);
            for (int i = 0; i < n; i++) StepOnce();
            Alpha = Mathf.Clamp01(_accumulator / dt);
        }

        /// <summary>Runs exactly one simulation tick (also used by tests).</summary>
        public void StepOnce()
        {
            Array.Copy(_curPlayers, _prevPlayers, _curPlayers.Length);
            _prevBall = _curBall;
            int kickoffs = Sim.KickoffCount;
            var inputs = InputProvider?.Invoke() ?? _idle;
            Sim.Step(inputs);
            Snapshot();
            // A kickoff reset teleports everyone: don't interpolate across it.
            if (Sim.KickoffCount != kickoffs)
            {
                Array.Copy(_curPlayers, _prevPlayers, _curPlayers.Length);
                _prevBall = _curBall;
            }
            Ticked?.Invoke();
        }

        private void Snapshot()
        {
            for (int i = 0; i < Sim.Players.Count; i++)
            {
                var p = Sim.Players[i].Pos;
                _curPlayers[i] = new Vector3(p.X, 0f, p.Y);
            }
            var b = Sim.Ball.Position;
            _curBall = new Vector3(b.X, b.Y, b.Z);
        }

        public Vector3 PlayerPosition(int index) => Vector3.LerpUnclamped(_prevPlayers[index], _curPlayers[index], Alpha);

        public Vector3 BallPosition => Vector3.LerpUnclamped(_prevBall, _curBall, Alpha);

        private void OnApplicationPause(bool pause)
        {
            if (pause) Paused = true;
        }
    }
}
