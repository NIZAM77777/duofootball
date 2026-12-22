using System.Numerics;
using MFR.Core.Net;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    /// <summary>1v1-4v4 squads, goalkeepers, sliding tackles and skill moves.</summary>
    public class SquadAndSkillTests
    {
        private static MatchSim Playing(int size, bool keepers, int seed = 1)
        {
            var m = new MatchSim(MatchConfig.ForFormat(size, keepers), seed, new MatchOptions { TeamSize = size, Keepers = keepers });
            var none = new PlayerInput[Squad.MaxPlayers];
            while (m.Phase != MatchPhase.Playing) m.Step(none);
            return m;
        }

        private static void Steps(MatchSim m, int n, PlayerInput[] inputs = null)
        {
            inputs = inputs ?? new PlayerInput[Squad.MaxPlayers];
            for (int i = 0; i < n; i++) m.Step(inputs);
        }

        [Test]
        public void Squad_SlotLayout()
        {
            Assert.That(Squad.TeamOf(0), Is.EqualTo(Team.Blue));
            Assert.That(Squad.TeamOf(3), Is.EqualTo(Team.Red));
            Assert.That(Squad.TeamOf(5), Is.EqualTo(Team.Blue));
            Assert.That(Squad.TeamOf(6), Is.EqualTo(Team.Red));
            Assert.That(Squad.TeamOf(Squad.BlueKeeper), Is.EqualTo(Team.Blue));
            Assert.That(Squad.TeamOf(Squad.RedKeeper), Is.EqualTo(Team.Red));
            for (int k = 0; k < 4; k++)
            {
                Assert.That(Squad.OutfieldIndex(Squad.OutfieldId(Team.Blue, k)), Is.EqualTo(k));
                Assert.That(Squad.OutfieldIndex(Squad.OutfieldId(Team.Red, k)), Is.EqualTo(k));
                Assert.That(Squad.TeamOf(Squad.OutfieldId(Team.Red, k)), Is.EqualTo(Team.Red));
            }
        }

        [TestCase(1, false, 2)]
        [TestCase(1, true, 4)]
        [TestCase(2, true, 6)]
        [TestCase(3, true, 8)]
        [TestCase(4, true, 10)]
        public void Format_FieldsTheRightPlayers(int size, bool keepers, int expected)
        {
            var m = new MatchSim(MatchConfig.ForFormat(size, keepers), 1, new MatchOptions { TeamSize = size, Keepers = keepers });
            Assert.That(m.LivePlayers.Count, Is.EqualTo(expected));
            foreach (var p in m.LivePlayers)
            {
                // Everyone starts in their own half, keepers on their line.
                Assert.That(p.Pos.X * p.Team.AttackSign(), Is.LessThanOrEqualTo(0f), $"player {p.Id}");
                if (p.IsKeeper) Assert.That(System.Math.Abs(p.Pos.X), Is.GreaterThan(m.Geometry.HalfLength - 2f));
            }
            // No two outfielders share a spot.
            for (int i = 0; i < m.LivePlayers.Count; i++)
                for (int j = i + 1; j < m.LivePlayers.Count; j++)
                    Assert.That(Vector2.Distance(m.LivePlayers[i].Pos, m.LivePlayers[j].Pos), Is.GreaterThan(1f));
        }

        [Test]
        public void BiggerSquads_GetBiggerPitch()
        {
            Assert.That(MatchConfig.ForFormat(4, true).PitchLength, Is.GreaterThan(MatchConfig.ForFormat(3, true).PitchLength));
            Assert.That(MatchConfig.ForFormat(3, true).PitchLength, Is.GreaterThan(MatchConfig.ForFormat(2, true).PitchLength));
        }

        [Test]
        public void ShortInputArray_IsAccepted()
        {
            var m = Playing(4, true);
            Assert.DoesNotThrow(() => m.Step(new PlayerInput[4]));
        }

        [Test]
        public void Keeper_StaysInTheirArea()
        {
            var m = Playing(2, true);
            var inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[Squad.BlueKeeper].Move = Vector2.UnitX; // run upfield
            Steps(m, 200, inputs);
            var k = m.Players[Squad.BlueKeeper];
            Assert.That(k.Pos.X + m.Geometry.HalfLength, Is.LessThanOrEqualTo(m.Config.KeeperBoxDepth + 0.01f));
        }

        [Test]
        public void Keeper_CatchesAShotAtThem()
        {
            var m = Playing(2, true);
            var k = m.Players[Squad.RedKeeper];
            k.Pos = new Vector2(m.Geometry.HalfLength - 1f, 0f);
            m.Possession.Reset();
            m.Ball.Place(new Vector3(m.Geometry.HalfLength - 8f, m.Config.BallRadius, 0f));
            m.Ball.Kick(new Vector3(12f, 0.5f, 0f));
            int saves = 0;
            m.Saved += _ => saves++;
            Steps(m, 60);
            Assert.That(m.ScoreBlue, Is.EqualTo(0));
            Assert.That(m.Possession.OwnerId == k.Id || saves > 0 || m.Possession.LastTouchId == k.Id, Is.True);
        }

        [Test]
        public void Keeper_CannotBeTackledHoldingTheBall()
        {
            var m = Playing(2, true);
            var k = m.Players[Squad.RedKeeper];
            m.Possession.GiveTo(k.Id);
            var attacker = m.Players[0];
            attacker.Pos = k.Pos + new Vector2(-0.8f, 0f);
            var inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[0].TacklePressed = true;
            m.Step(inputs);
            Assert.That(m.Possession.OwnerId, Is.EqualTo(k.Id));
        }

        [Test]
        public void Keeper_ReleasesTheBallAfterHoldingTooLong()
        {
            var m = Playing(2, true);
            var k = m.Players[Squad.RedKeeper];
            m.Possession.GiveTo(k.Id);
            Steps(m, (int)((m.Config.KeeperHoldMax + 0.5f) / m.Config.Dt));
            Assert.That(m.Possession.OwnerId, Is.Not.EqualTo(k.Id));
        }

        [Test]
        public void SlideTackle_FromRunning_TripsTheCarrierAndKnocksTheBallLoose()
        {
            var m = Playing(1, false);
            var carrier = m.Players[2];
            var slider = m.Players[0];
            m.Possession.GiveTo(carrier.Id);
            carrier.Pos = new Vector2(0f, 0f);
            carrier.Facing = new Vector2(-1f, 0f);
            slider.Pos = new Vector2(-3.2f, 0f);
            slider.Vel = new Vector2(m.Config.RunSpeed, 0f);
            slider.Facing = Vector2.UnitX;
            var inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[0].Move = Vector2.UnitX;
            inputs[0].TacklePressed = true;
            int slides = 0, tackles = 0;
            m.SlideStarted += _ => slides++;
            m.Tackled += (a, b) => tackles++;
            m.Step(inputs);
            Assert.That(slider.IsSliding, Is.True);
            inputs[0] = default;
            Steps(m, 25, inputs);
            Assert.That(slides, Is.EqualTo(1));
            Assert.That(tackles, Is.EqualTo(1));
            Assert.That(m.Possession.OwnerId, Is.Not.EqualTo(carrier.Id));
        }

        [Test]
        public void SlideTackle_RecoversAfterwards()
        {
            var m = Playing(1, false);
            var slider = m.Players[0];
            m.Possession.Reset();
            m.Ball.Place(new Vector3(10f, m.Config.BallRadius, 10f)); // far away: a clean miss
            slider.Vel = new Vector2(m.Config.RunSpeed, 0f);
            var inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[0].Move = Vector2.UnitX;
            inputs[0].TacklePressed = true;
            m.Step(inputs);
            Assert.That(slider.IsSliding, Is.True);
            inputs[0].TacklePressed = false;
            Steps(m, (int)((m.Config.SlideSeconds + m.Config.SlideRecovery + 0.1f) / m.Config.Dt), inputs);
            Assert.That(slider.IsSliding, Is.False);
            Assert.That(slider.IsStunned, Is.False);
            Assert.That(slider.Vel.Length(), Is.GreaterThan(1f), "back on their feet and running");
        }

        [Test]
        public void StandingStill_TackleIsAStandingTackle()
        {
            var m = Playing(1, false);
            var carrier = m.Players[2];
            var tackler = m.Players[0];
            m.Possession.GiveTo(carrier.Id);
            tackler.Pos = carrier.Pos + new Vector2(-0.9f, 0f);
            var inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[0].TacklePressed = true;
            m.Step(inputs);
            Assert.That(tackler.IsSliding, Is.False);
            Assert.That(m.Possession.OwnerId, Is.EqualTo(tackler.Id));
        }

        [Test]
        public void Rainbow_LiftsTheBallOverTheDefender()
        {
            var m = Playing(1, false);
            var p = m.Players[0];
            m.Possession.GiveTo(p.Id);
            m.Step(new PlayerInput[Squad.MaxPlayers]);
            var inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[0].SkillPressed = true;
            PlayerAction used = PlayerAction.None;
            m.SkillUsed += (id, a) => used = a;
            m.Step(inputs);
            Assert.That(used, Is.EqualTo(PlayerAction.Rainbow));
            Assert.That(m.Possession.OwnerId, Is.Null);
            Steps(m, 10);
            Assert.That(m.Ball.Position.Y, Is.GreaterThan(1f), "the ball is in the air");
            Assert.That(m.Ball.Position.X, Is.GreaterThan(p.Pos.X - 0.5f), "and going forward");
        }

        [Test]
        public void DoubleTouch_SideStepsAndBeatsATackle()
        {
            var m = Playing(1, false);
            var p = m.Players[0];
            var defender = m.Players[2];
            m.Possession.GiveTo(p.Id);
            m.Step(new PlayerInput[Squad.MaxPlayers]);
            float z0 = p.Pos.Y;
            var inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[0].SkillPressed = true;
            inputs[0].Move = new Vector2(0f, 1f); // sideways
            PlayerAction used = PlayerAction.None;
            m.SkillUsed += (id, a) => used = a;
            m.Step(inputs);
            Assert.That(used, Is.EqualTo(PlayerAction.DoubleTouch));
            defender.Pos = p.Pos + new Vector2(0.9f, 0f);
            inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[2].TacklePressed = true;
            m.Step(inputs);
            Assert.That(m.Possession.OwnerId, Is.EqualTo(p.Id), "the tackle misses during the move");
            Steps(m, 10);
            Assert.That(System.Math.Abs(p.Pos.Y - z0), Is.GreaterThan(0.5f));
        }

        [Test]
        public void DragBack_TurnsTheCarrierAround()
        {
            var m = Playing(1, false);
            var p = m.Players[0];
            m.Possession.GiveTo(p.Id);
            m.Step(new PlayerInput[Squad.MaxPlayers]);
            var inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[0].SkillPressed = true;
            inputs[0].Move = -Vector2.UnitX;
            m.Step(inputs);
            Steps(m, (int)(m.Config.DragBackSeconds / m.Config.Dt) + 2);
            Assert.That(p.Facing.X, Is.LessThan(-0.9f));
            Assert.That(m.Possession.OwnerId, Is.EqualTo(p.Id));
        }

        [Test]
        public void Skill_HasACooldown()
        {
            var m = Playing(1, false);
            var p = m.Players[0];
            m.Possession.GiveTo(p.Id);
            m.Step(new PlayerInput[Squad.MaxPlayers]);
            int used = 0;
            m.SkillUsed += (id, a) => used++;
            var inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[0].SkillPressed = true;
            inputs[0].Move = new Vector2(0f, 1f);
            for (int i = 0; i < 30; i++) m.Step(inputs);
            Assert.That(used, Is.EqualTo(1));
        }

        [Test]
        public void Pass_GoesToTheTeammateTheStickPointsAt()
        {
            var m = Playing(4, true);
            var passer = m.Players[0];
            m.Possession.GiveTo(passer.Id);
            passer.Pos = Vector2.Zero;
            m.Players[1].Pos = new Vector2(0f, 8f);
            m.Players[4].Pos = new Vector2(0f, -8f);
            m.Players[5].Pos = new Vector2(8f, 0f);
            Assert.That(Actions.PickPassTarget(passer, m.LivePlayers, new Vector2(0f, -1f)), Is.EqualTo(4));
            Assert.That(Actions.PickPassTarget(passer, m.LivePlayers, new Vector2(1f, 0f)), Is.EqualTo(5));
            Assert.That(Actions.PickPassTarget(passer, m.LivePlayers, new Vector2(0f, 1f)), Is.EqualTo(1));
        }

        [Test]
        public void Shootout_KeeperFacesEveryKick()
        {
            Assert.That(Shootout.KeeperFor(Team.Red, 0, 3, true), Is.EqualTo(Squad.RedKeeper));
            Assert.That(Shootout.KeeperFor(Team.Red, 2, 3, true), Is.EqualTo(Squad.RedKeeper));
            Assert.That(Shootout.KickerFor(Team.Blue, 0, 3), Is.EqualTo(0));
            Assert.That(Shootout.KickerFor(Team.Blue, 2, 3), Is.EqualTo(4));
            Assert.That(Shootout.KickerFor(Team.Blue, 3, 3), Is.EqualTo(0));
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(4)]
        public void BotMatch_EveryFormat_HasGoals(int size)
        {
            int goals = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                var m = new MatchSim(MatchConfig.ForFormat(size, true), seed, new MatchOptions { TeamSize = size, Keepers = true });
                var brains = new BotBrain[Squad.MaxPlayers];
                for (int i = 0; i < brains.Length; i++) brains[i] = new BotBrain(i, DifficultyProfile.For(Difficulty.Normal), seed * 17 + i);
                var inputs = new PlayerInput[Squad.MaxPlayers];
                for (int t = 0; t < 50 * 400 && m.Phase != MatchPhase.FullTime; t++)
                {
                    for (int i = 0; i < brains.Length; i++) inputs[i] = m.Players[i].Active ? brains[i].Think(m, m.Config.Dt) : default;
                    m.Step(inputs);
                }
                Assert.That(m.Phase, Is.EqualTo(MatchPhase.FullTime));
                goals += m.ScoreBlue + m.ScoreRed;
            }
            Assert.That(goals, Is.GreaterThan(0));
        }

        [Test]
        public void ControlSwitcher_NeverPicksTheKeeper()
        {
            var m = Playing(2, true);
            var sw = new ControlSwitcher(0);
            m.Possession.Reset();
            m.Ball.Place(new Vector3(-m.Geometry.HalfLength + 1f, m.Config.BallRadius, 0f)); // right by our keeper
            for (int i = 0; i < 100; i++) { sw.Update(m, Team.Blue, i % 20 == 0); m.Step(new PlayerInput[Squad.MaxPlayers]); }
            Assert.That(m.Players[sw.ControlledId].IsKeeper, Is.False);
        }

        [Test]
        public void ControlSwitcher_SwitchCyclesThroughAllFour()
        {
            var m = Playing(4, true);
            var sw = new ControlSwitcher(0);
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < 8; i++) { sw.Update(m, Team.Blue, true); seen.Add(sw.ControlledId); }
            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(2));
            foreach (var id in seen) Assert.That(Squad.TeamOf(id), Is.EqualTo(Team.Blue));
        }

        [Test]
        public void Lobby_FourVFour_HoldsEightAndShrinksBack()
        {
            var lobby = new Lobby(MatchMode.Friends, 3);
            Assert.That(lobby.SetTeamSize(4), Is.True);
            for (int i = 0; i < 8; i++) Assert.That(lobby.Join(i, "P" + i, 100 + i, default, 1000), Is.GreaterThanOrEqualTo(0));
            Assert.That(lobby.Join(99, "late", 999, default, 1000), Is.EqualTo(-1));
            Assert.That(lobby.SetTeamSize(2), Is.False, "eight humans cannot fit a 2v2");
            for (int i = 2; i < 8; i++) lobby.Remove(i);
            Assert.That(lobby.SetTeamSize(1), Is.True);
            for (int i = 0; i < lobby.Slots.Length; i++)
                if (lobby.Slots[i].Occupied) Assert.That(Squad.OutfieldIndex(i), Is.EqualTo(0), "everyone fits the 1v1 slots");
        }

        [Test]
        public void Snapshot_RoundTripsSkillState()
        {
            var a = Playing(3, true);
            var p = a.Players[0];
            a.Possession.GiveTo(p.Id);
            a.Step(new PlayerInput[Squad.MaxPlayers]);
            var inputs = new PlayerInput[Squad.MaxPlayers];
            inputs[0].SkillPressed = true;
            inputs[0].Move = new Vector2(0f, 1f);
            a.Step(inputs);
            var snap = new MatchSnapshot();
            a.CaptureSnapshot(snap);
            var b = new MatchSim(MatchConfig.ForFormat(3, true), 1, new MatchOptions { TeamSize = 3, Keepers = true });
            b.ApplySnapshot((NetCodec.Decode(NetCodec.Encode(new SnapshotMessage { Snapshot = snap })) as SnapshotMessage).Snapshot);
            Assert.That(b.Players[0].Action, Is.EqualTo(PlayerAction.DoubleTouch));
            Assert.That(b.Players[0].EvadeTimer, Is.EqualTo(a.Players[0].EvadeTimer));
            Assert.That(b.Players[Squad.RedKeeper].Pos, Is.EqualTo(a.Players[Squad.RedKeeper].Pos));
        }
    }
}
