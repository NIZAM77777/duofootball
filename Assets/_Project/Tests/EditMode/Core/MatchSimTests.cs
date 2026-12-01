using System;
using System.Numerics;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class MatchSimTests
    {
        private static readonly PlayerInput[] Idle = new PlayerInput[4];

        private static MatchSim NewSim(Action<MatchConfig> tweak = null, int seed = 1)
        {
            var c = MatchConfig.Default;
            tweak?.Invoke(c);
            return new MatchSim(c, seed);
        }

        private static void Run(MatchSim m, float seconds, PlayerInput[] inputs = null)
        {
            int n = (int)Math.Round(seconds / m.Config.Dt);
            for (int i = 0; i < n; i++) m.Step(inputs ?? Idle);
        }

        private static void SkipCountdown(MatchSim m)
        {
            while (m.Phase == MatchPhase.Countdown) m.Step(Idle);
        }

        /// <summary>Fires the ball into the goal that <paramref name="against"/> defends.</summary>
        private static void ShootInto(MatchSim m, Team against)
        {
            float s = against == Team.Blue ? -1f : 1f;
            m.Possession.Reset();
            m.Ball.Place(new Vector3(s * 18f, m.Config.BallRadius, 0f));
            m.Ball.Kick(new Vector3(s * 20f, 0f, 0f));
        }

        [Test]
        public void NewMatch_StartsInCountdown_PlayersAtKickoffSpots()
        {
            var m = NewSim();
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Countdown));
            Assert.That(m.PhaseTimer, Is.EqualTo(3f));
            Assert.That(m.TimeRemaining, Is.EqualTo(180f).Within(1e-3f));
            Assert.That(m.KickoffTeam, Is.EqualTo(Team.Blue));
            Assert.That(m.Players[0].Pos, Is.EqualTo(new Vector2(-1f, 0f)), "kicker 1 m from the ball");
            Assert.That(m.Players[1].Pos, Is.EqualTo(new Vector2(-6f, 4f)));
            Assert.That(m.Players[2].Pos, Is.EqualTo(new Vector2(6f, -4f)));
            Assert.That(m.Players[3].Pos, Is.EqualTo(new Vector2(6f, 4f)));
            Assert.That(m.Players[0].Team, Is.EqualTo(Team.Blue));
            Assert.That(m.Players[2].Team, Is.EqualTo(Team.Red));
            Assert.That(m.Ball.Position, Is.EqualTo(new Vector3(0f, m.Config.BallRadius, 0f)));
        }

        [Test]
        public void AfterCountdown_Playing_ClockRuns()
        {
            var m = NewSim();
            Run(m, 2.9f);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Countdown));
            Run(m, 0.1f);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Playing));
            Assert.That(m.TimeRemaining, Is.EqualTo(180f).Within(1e-3f));
            Run(m, 1f);
            Assert.That(m.TimeRemaining, Is.EqualTo(179f).Within(1e-3f));
        }

        [Test]
        public void InputsIgnored_DuringCountdown()
        {
            var m = NewSim();
            var push = new PlayerInput[4];
            for (int i = 0; i < 4; i++) push[i] = new PlayerInput { Move = Vector2.UnitY, Sprint = true, TacklePressed = true };
            Run(m, 2f, push);
            Assert.That(m.Players[1].Pos, Is.EqualTo(new Vector2(-6f, 4f)));
            Assert.That(m.Players[2].TackleCooldown, Is.EqualTo(0f));
        }

        [Test]
        public void Goal_IncrementsScore_AndResetsToKickoff_ConcedingTeamKicks()
        {
            var m = NewSim();
            SkipCountdown(m);
            Team? scorer = null;
            m.GoalScored += t => scorer = t;
            ShootInto(m, Team.Red);
            Run(m, 0.3f);
            Assert.That(scorer, Is.EqualTo(Team.Blue));
            Assert.That(m.ScoreBlue, Is.EqualTo(1));
            Assert.That(m.ScoreRed, Is.EqualTo(0));
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.GoalScored));
            Run(m, 3f);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Countdown));
            Assert.That(m.KickoffTeam, Is.EqualTo(Team.Red));
            Assert.That(m.Players[2].Pos, Is.EqualTo(new Vector2(1f, 0f)), "Red's first player takes the kickoff");
            Assert.That(m.Players[0].Pos, Is.EqualTo(new Vector2(-6f, -4f)));
            Assert.That(m.Ball.Position, Is.EqualTo(new Vector3(0f, m.Config.BallRadius, 0f)));
            Assert.That(m.Possession.OwnerId, Is.Null);
        }

        [Test]
        public void OwnGoal_CountsForTheOtherTeam()
        {
            var m = NewSim();
            SkipCountdown(m);
            ShootInto(m, Team.Blue);
            Run(m, 0.3f);
            Assert.That(m.ScoreRed, Is.EqualTo(1));
        }

        [Test]
        public void Clock_Paused_DuringCelebration()
        {
            var m = NewSim();
            SkipCountdown(m);
            Run(m, 1f);
            ShootInto(m, Team.Red);
            Run(m, 0.2f);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.GoalScored));
            float t = m.TimeRemaining;
            Run(m, 2.5f);
            Assert.That(m.TimeRemaining, Is.EqualTo(t));
            Run(m, 3.3f); // rest of celebration + most of the countdown
            Assert.That(m.TimeRemaining, Is.EqualTo(t));
            Run(m, 1f);
            Assert.That(m.TimeRemaining, Is.LessThan(t));
        }

        [Test]
        public void Clock_HitsZero_FullTime_WithWinner()
        {
            var m = NewSim(c => c.MatchSeconds = 10f);
            MatchResult fired = null;
            m.FullTime += r => fired = r;
            SkipCountdown(m);
            ShootInto(m, Team.Blue);
            Run(m, 0.3f);
            Run(m, 30f);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.FullTime));
            Assert.That(m.TimeRemaining, Is.EqualTo(0f));
            Assert.That(m.Result, Is.Not.Null);
            Assert.That(m.Result.Winner, Is.EqualTo(Team.Red));
            Assert.That(m.Result.ScoreRed, Is.EqualTo(1));
            Assert.That(fired, Is.SameAs(m.Result));
        }

        [Test]
        public void EqualScore_FullTime_IsDraw()
        {
            var m = NewSim(c => c.MatchSeconds = 2f);
            Assert.That(m.Result, Is.Null);
            Run(m, 6f);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.FullTime));
            Assert.That(m.Result.Winner, Is.Null);
            Assert.That(m.Result.IsDraw, Is.True);
        }

        [Test]
        public void Goal_OnFinalTick_Counts()
        {
            var m = NewSim(c => c.MatchSeconds = 1f);
            SkipCountdown(m);
            Run(m, 1f - 0.02f);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Playing));
            Assert.That(m.TimeRemaining, Is.EqualTo(0.02f).Within(1e-4f));
            // On the last tick the ball crosses the line.
            m.Possession.Reset();
            m.Ball.Place(new Vector3(20.1f, m.Config.BallRadius, 0f));
            m.Ball.Kick(new Vector3(10f, 0f, 0f));
            m.Step(Idle);
            Assert.That(m.ScoreBlue, Is.EqualTo(1), "the goal counts");
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.FullTime), "then full time");
            Assert.That(m.Result.Winner, Is.EqualTo(Team.Blue));
        }

        [Test]
        public void Owner_Passes_And_Shoots_ThroughInputs()
        {
            var m = NewSim();
            SkipCountdown(m);
            int kicks = 0;
            m.Kicked += () => kicks++;
            var inputs = new PlayerInput[4];
            inputs[0].Move = Vector2.UnitX;
            Run(m, 0.2f, inputs);
            Assert.That(m.Possession.OwnerId, Is.EqualTo(0), "kicker walks onto the ball");
            inputs[0] = new PlayerInput { PassPressed = true };
            m.Step(inputs);
            Assert.That(kicks, Is.EqualTo(1));
            Assert.That(m.Stats.Passes[(int)Team.Blue], Is.EqualTo(1));
            Assert.That(m.Possession.OwnerId, Is.Null);
        }

        [Test]
        public void HoldingShoot_Charges_ReleaseFires()
        {
            var m = NewSim();
            SkipCountdown(m);
            var inputs = new PlayerInput[4];
            inputs[0].Move = Vector2.UnitX;
            Run(m, 0.2f, inputs);
            Assert.That(m.Possession.OwnerId, Is.EqualTo(0));
            inputs[0] = new PlayerInput { ShootHeld = true };
            Run(m, 0.5f, inputs);
            Assert.That(m.Players[0].ShootCharge, Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(m.Possession.OwnerId, Is.EqualTo(0));
            inputs[0] = new PlayerInput();
            m.Step(inputs);
            Assert.That(m.Possession.OwnerId, Is.Null);
            Assert.That(m.Stats.Shots[(int)Team.Blue], Is.EqualTo(1));
            Assert.That(m.Ball.Velocity.X, Is.GreaterThan(20f));
        }

        [Test]
        public void SameSeedSameInputs_SameState()
        {
            MatchSim Play()
            {
                var m = NewSim(seed: 42);
                var rng = new Random(7);
                var inputs = new PlayerInput[4];
                for (int t = 0; t < 3000; t++)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        inputs[i] = new PlayerInput
                        {
                            Move = new Vector2((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1),
                            Sprint = rng.Next(3) == 0,
                            PassPressed = rng.Next(40) == 0,
                            ShootHeld = rng.Next(5) == 0,
                            TacklePressed = rng.Next(60) == 0,
                        };
                    }
                    m.Step(inputs);
                }
                return m;
            }

            var a = Play();
            var b = Play();
            Assert.That(a.Tick, Is.EqualTo(3000));
            Assert.That(b.Ball.Position, Is.EqualTo(a.Ball.Position));
            Assert.That(b.Ball.Velocity, Is.EqualTo(a.Ball.Velocity));
            for (int i = 0; i < 4; i++) Assert.That(b.Players[i].Pos, Is.EqualTo(a.Players[i].Pos));
            Assert.That((b.ScoreBlue, b.ScoreRed, b.TimeRemaining, b.Phase), Is.EqualTo((a.ScoreBlue, a.ScoreRed, a.TimeRemaining, a.Phase)));
        }
    
        private static MatchSim WithBlueCarrier(float facingX)
        {
            var m = NewSim();
            SkipCountdown(m);
            var p = m.Players[0];
            p.Pos = new Vector2(0f, 0f);
            p.Facing = new Vector2(facingX, 0f);
            m.Players[1].Pos = new Vector2(-10f, 0f);
            m.Players[2].Pos = new Vector2(10f, 10f);
            m.Players[3].Pos = new Vector2(12f, -10f);
            m.Possession.GiveTo(0);
            m.Step(Idle);
            return m;
        }

        [Test]
        public void Pass_ToTeammateBehind_TravelsBackward()
        {
            var m = WithBlueCarrier(1f);
            var inputs = new PlayerInput[4];
            inputs[0] = new PlayerInput { Move = Vector2.UnitX, PassPressed = true };
            m.Step(inputs);
            inputs[0] = new PlayerInput { Move = Vector2.UnitX };
            for (int i = 0; i < 5; i++) m.Step(inputs);
            Assert.That(m.Ball.Velocity.X, Is.LessThan(-10f), "ball heads back to the teammate");
            Assert.That(m.Ball.Position.X, Is.LessThan(-0.5f));
        }

        [Test]
        public void Shot_WhileRunningAwayFromTarget_GoesTowardGoal()
        {
            var m = WithBlueCarrier(-1f); // facing own goal
            var inputs = new PlayerInput[4];
            inputs[0] = new PlayerInput { Move = -Vector2.UnitX, ShootHeld = true };
            for (int i = 0; i < 20; i++) m.Step(inputs);
            inputs[0] = new PlayerInput { Move = -Vector2.UnitX };
            for (int i = 0; i < 5; i++) m.Step(inputs);
            Assert.That(m.Ball.Velocity.X, Is.GreaterThan(10f), "shot goes at the Red goal, not back");
        }

        [Test]
        public void Pass_AwayFromAdjacentPresser_IsNotStolenOnTheKickTick()
        {
            var m = WithBlueCarrier(1f);
            m.Players[2].Pos = new Vector2(0.9f, 0.35f); // pressing right on the ball
            var inputs = new PlayerInput[4];
            inputs[0] = new PlayerInput { PassPressed = true };
            m.Step(inputs);
            for (int i = 0; i < 3; i++) m.Step(Idle);
            Assert.That(m.Possession.OwnerId, Is.Not.EqualTo(2));
        }

        [Test]
        public void CancelCharges_ZeroesShootCharge()
        {
            var m = WithBlueCarrier(1f);
            var inputs = new PlayerInput[4];
            inputs[0] = new PlayerInput { ShootHeld = true };
            for (int i = 0; i < 10; i++) m.Step(inputs);
            Assert.That(m.Players[0].ShootCharge, Is.GreaterThan(0f));
            m.CancelCharges();
            m.Step(Idle);
            Assert.That(m.Stats.Shots[0], Is.EqualTo(0), "no shot fires after a cancelled charge");
        }

        [Test]
        public void LobbedPass_ClearsDefenderInLane()
        {
            var m = WithBlueCarrier(-1f);
            m.Players[1].Pos = new Vector2(-12f, 0f);
            m.Players[2].Pos = new Vector2(-6f, 0.3f); // in the lane
            var inputs = new PlayerInput[4];
            inputs[0] = new PlayerInput { PassPressed = true };
            m.Step(inputs);
            int? firstOwner = null;
            for (int i = 0; i < 100 && firstOwner == null; i++) { m.Step(Idle); firstOwner = m.Possession.OwnerId; }
            Assert.That(firstOwner, Is.EqualTo(1), "the lob reaches the teammate over the defender");
        }
    }
}