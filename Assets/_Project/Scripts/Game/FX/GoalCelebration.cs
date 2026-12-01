using System.Collections;
using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// The goal moment: confetti in the scorer's colour, net billow, crowd jump wave and roar, camera punch-in,
    /// a short slow-motion beat and a heavy haptic.
    /// </summary>
    public sealed class GoalCelebration : MonoBehaviour
    {
        public TickRunner Runner;
        public MatchCamera Camera;
        public FxSpawner Fx;
        public CrowdAnimator Crowd;
        public GoalNet NetBlue, NetRed;
        public HudController Hud;
        public bool HumanIsBlue = true;

        public void Bind()
        {
            Runner.Sim.GoalScored += OnGoal;
        }

        private void OnDestroy()
        {
            if (Runner != null && Runner.Sim != null) Runner.Sim.GoalScored -= OnGoal;
        }

        private void OnGoal(Team scorer)
        {
            var sim = Runner.Sim;
            var g = sim.Geometry;
            Team conceding = scorer.Other();
            var goalCentre = g.GoalCenter(conceding);
            var mouth = new Vector3(goalCentre.X, 0.2f, goalCentre.Y);

            Fx?.Confetti(mouth, Palette.TeamColor(scorer));
            (conceding == Team.Blue ? NetBlue : NetRed)?.Billow(1f);
            Crowd?.GoalWave(goalCentre.X > 0f);
            Camera?.Punch(1f);
            Camera?.Focus(mouth, 0.9f);
            AudioDirector.Instance?.PlayNet();
            AudioDirector.Instance?.PlayRoar();
            bool ours = (scorer == Team.Blue) == HumanIsBlue;
            if (ours) Haptics.Play(Haptics.Strength.Heavy);
            Hud?.ShowGoal(scorer, ours, sim.LastScorerId);
            StartCoroutine(SlowMo());
        }

        private IEnumerator SlowMo()
        {
            Runner.TimeScale = 0.3f;
            yield return new WaitForSecondsRealtime(0.3f);
            Runner.TimeScale = 1f;
        }
    }
}
