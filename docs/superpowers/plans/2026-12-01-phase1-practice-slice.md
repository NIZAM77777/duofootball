# Phase 1: Offline Practice Vertical Slice — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A fully playable offline 2v2 Practice match (human + AI teammate vs 2 AI) on Android, with real ball physics, touch controls, player switching, HUD, menus, audio and FX.

**Architecture:** All rules live in a pure C# simulation (`MFR.Core`, no UnityEngine references) ticked at 50 Hz and unit-tested in EditMode. Unity (`MFR.Game`) only reads sim state to render (with interpolation) and writes `PlayerInput`s from touch/AI. This same sim will run on the server in phase 2.

**Tech Stack:** Unity 6 LTS, URP (mobile), C# 9, Unity Test Framework (NUnit), Input System (EnhancedTouch), uGUI + TextMeshPro, System.Numerics.Vector2/Vector3 in Core.

**Spec:** `docs/superpowers/specs/2026-12-01-mini-football-rivals-design.md`

## Global Constraints

- Unity 6 LTS, URP, landscape only, target 60 fps on mid-range Android; Android first, iOS in phase 4.
- `MFR.Core` asmdef has `noEngineReferences: true`. No `UnityEngine` in Core, ever.
- Fixed tick `dt = 0.02` (50 Hz). Pitch on X/Z; Blue defends −X goal, Red defends +X goal; Y up.
- All tunables come from `MatchConfig` (values in the spec table); no magic numbers in sim code.
- Default match 180 s; casual draw allowed.
- All names, kits, brands and art are original. No real clubs, players, logos or kits.
- Practice works with no network: no service calls on the Practice path.
- Commit after every green task. Conventional commit messages.

## Review Focus

1. **Fast ball near posts/walls/players (tunnelling):** a 30 m/s shot aimed at a post or a player 0.5 m away must bounce/stop, never pass through. → Task 3 `Shot_AtPost_Rebounds_NoTunnel`, Task 5 `FastBall_HitsPlayer_DoesNotPassThrough`.
2. **Ball pinned in a corner or stuck dead between players:** play must not stall. → Task 3 `Ball_InCorner_NeverLeavesPitch`, Task 7 `MatchSim_IdleBall_IsReachable` (AI picks it up within 5 s).
3. **Goal scored on the exact tick the timer hits zero:** the goal counts, then full time. → Task 7 `Goal_OnFinalTick_Counts`.
4. **Simultaneous tackles / both teams touching the ball the same tick:** exactly one possessor, deterministic by tick order (closest wins, tie → lower player index). → Task 5 `TwoPlayersReachBall_ClosestGetsIt`.
5. **App pause / phone call mid-match and large frame hitches:** the sim must not run hundreds of catch-up ticks (cap 5 ticks per frame) and pause stops the clock. → Task 9 `TickRunner_CapsCatchUpTicks`.

---

## File Structure

```
MiniFootballRivals/
  Assets/_Project/
    Scripts/Core/            MFR.Core.asmdef (noEngineReferences)
      MatchConfig.cs         tunables
      Types.cs               Team, PlayerId, PlayerInput, MatchPhase, Difficulty
      PitchGeometry.cs       walls, goals, posts, goal-line tests
      BallSim.cs             ball state + integration + swept collision
      PlayerSim.cs           footballer state + movement + stamina
      PossessionRules.cs     pickup, dribble, interception, tackle resolution
      Actions.cs             pass target selection, shot vector, tackle
      MatchSim.cs            match state machine, score, timer, Tick()
      ControlSwitcher.cs     which footballer the local human controls
      AI/BotBrain.cs         utility AI producing PlayerInput
      AI/DifficultyProfile.cs
    Scripts/Game/            MFR.Game.asmdef (refs MFR.Core)
      Bootstrap/TickRunner.cs, PracticeMatchController.cs
      Views/BallView.cs, FootballerView.cs, PitchBuilder.cs, StadiumBuilder.cs
      Camera/MatchCamera.cs
      Input/VirtualJoystick.cs, ActionButton.cs, TouchInputSource.cs, Haptics.cs
      UI/HudController.cs, MainMenu.cs, PracticeSetup.cs, PauseMenu.cs, ResultsScreen.cs
      FX/GoalCelebration.cs, CrowdAnimator.cs, AudioDirector.cs
    Tests/EditMode/          MFR.Core.Tests.asmdef
    Scenes/MainMenu.unity, Match.unity
    Art/  Audio/  Prefabs/
  docs/superpowers/...
```

---

### Task 1: Project, asmdefs and git

**Files:** Create the Unity project `MiniFootballRivals` (Unity 6 LTS, Universal 3D template), `.gitignore` (Unity standard), the three asmdefs above, `Tests/EditMode/SmokeTests.cs`.

**Interfaces:** Produces assembly names `MFR.Core`, `MFR.Game`, `MFR.Core.Tests`.

- [ ] Create project via Unity Hub CLI or `unity:unity-cli`; switch platform to Android; landscape-only; set Input System as active input handler; add packages `com.unity.inputsystem`, `com.unity.test-framework`, `com.unity.textmeshpro` (if not bundled), `com.unity.mobile.notifications` not needed.
- [ ] Write `SmokeTests.Core_HasNoUnityReference`: asserts `typeof(MatchConfig).Assembly.GetReferencedAssemblies()` contains no name starting with `UnityEngine`. (Add an empty `MatchConfig` class to compile.)
- [ ] Run EditMode tests in batch mode: `Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile -` → 1 passed.
- [ ] `git init`, commit `chore: create Unity project with core/game/test assemblies`.

### Task 2: Config, types, pitch geometry

**Files:** `MatchConfig.cs`, `Types.cs`, `PitchGeometry.cs`; test `PitchGeometryTests.cs`.

**Interfaces (Produces):**
- `class MatchConfig` with public fields for every value in the spec table (e.g. `PitchLength=40f, PitchWidth=26f, GoalWidth=6f, GoalHeight=2.2f, MatchSeconds=180f, KickoffCountdown=3f, CelebrationSeconds=3f, RunSpeed=6.5f, SprintSpeed=9.5f, SprintStamina=2.5f, StaminaRefill=4f, BallRadius=0.22f, BallRollDecel=4f, WallRestitution=0.7f, Gravity=9.81f, PassSpeedMin=14f, PassSpeedMax=20f, ShotSpeedMin=16f, ShotSpeedMax=30f, ShotChargeTime=0.8f, ShotMaxLift=4f, ControlRadius=0.9f, DribbleOffset=0.6f, KickLockout=0.25f, TackleReach=1.6f, TackleCooldown=1f, TackleStun=0.4f, PlayerRadius=0.4f, Dt=0.02f`) and `static MatchConfig Default`.
- `enum Team { Blue, Red }`, `enum MatchPhase { Countdown, Playing, GoalScored, FullTime }`, `enum Difficulty { Easy, Normal, Hard }`.
- `struct PlayerInput { Vector2 Move; bool Sprint; bool PassPressed; bool ShootHeld; bool TacklePressed; bool SwitchPressed; }` (Move magnitude clamped to 1).
- `class PitchGeometry(MatchConfig)`: `float HalfLength, HalfWidth`; `Vector2 GoalCenter(Team defending)`; `bool IsInsideGoalMouth(Vector3 ballPos, out Team scoredAgainst)` (ball fully past goal line, |z| < GoalWidth/2, y < GoalHeight); `IReadOnlyList<Vector2> PostCenters` (4 posts, radius 0.1 m).

- [ ] Tests: `GoalCenter_Blue_IsNegativeX` (−20,0); `BallPastLineInsideMouth_IsGoal` ((−20.3,0.2,1) → goal against Blue); `BallPastLineOutsideMouth_NotGoal` (z=3.5); `BallOverCrossbar_NotGoal` (y=2.5); `BallOnLine_NotGoal` (x=−20.0 exactly, centre on line).
- [ ] Run → fail; implement; run → pass; commit `feat(core): config, types and pitch geometry`.

### Task 3: Ball simulation

**Files:** `BallSim.cs`; test `BallSimTests.cs`.

**Interfaces:** Produces `class BallSim { Vector3 Position; Vector3 Velocity; void Step(float dt, PitchGeometry g, MatchConfig c, IReadOnlyList<CircleBody> players); void Kick(Vector3 velocity); }`, `struct CircleBody { Vector2 Pos; float Radius; int Id; }`. `Step` returns `BallStepResult { int? HitPlayerId; Team? GoalAgainst; }`.

Approach: integrate gravity on Y, bounce on ground (restitution 0.5, stop vertical motion under 0.5 m/s), rolling deceleration on XZ when y≈radius. Swept-circle collision against the 4 boards (open only within the goal mouth, where goal back/side nets at depth 1.5 m are also walls), 4 posts, and player circles; sub-step so no step moves more than `BallRadius`.

- [ ] Tests: `RollingBall_SlowsToStop` (v=10 m/s → stops, distance ≈ v²/(2·4) = 12.5 m ±0.3); `Ball_BouncesOffSideWall_WithRestitution` (vz in = 10 → out ≈ −7); `Shot_AtPost_Rebounds_NoTunnel` (30 m/s at a post → x never passes post line); `Ball_InCorner_NeverLeavesPitch` (1,000 random kicks from the corner for 5 s each → always inside bounds or goal); `LoftedBall_LandsAndBounces` (vy = 4 → lands within 1 s, bounce height < initial); `BallEntersGoal_ReportsGoalAgainst` (roll into −X mouth → `GoalAgainst == Blue`); `BallIntoNet_StopsAtBackNet`.
- [ ] Run → fail; implement; pass; commit `feat(core): ball physics with swept collision`.

### Task 4: Footballer movement and stamina

**Files:** `PlayerSim.cs`; test `PlayerSimTests.cs`.

**Interfaces:** `class PlayerSim { int Id; Team Team; Vector2 Pos; Vector2 Vel; Vector2 Facing; float Stamina; float TackleCooldown; float StunTimer; float KickLockout; void Step(in PlayerInput input, float dt, MatchConfig c, PitchGeometry g); }`

Approach: accelerate toward `Move * speed` (accel 40 m/s², so near-instant arcade feel); sprint uses `SprintSpeed` while stamina > 0, drains 1/s, refills at `SprintStamina/StaminaRefill` per s when not sprinting; stunned players can't move; clamp to pitch bounds minus radius; facing follows velocity when speed > 0.2.

- [ ] Tests: `FullStick_ReachesRunSpeed_InUnderQuarterSecond`; `Sprint_IsFaster_UntilStaminaEmpty` (after 2.5 s speed drops to RunSpeed); `Stamina_Refills_InFourSeconds`; `Player_ClampedInsidePitch`; `Stunned_PlayerCannotMove`; `PlayersDoNotOverlap` (two players driven into each other end ≥ 2·PlayerRadius apart — separation resolved in MatchSim, tested here via a `PlayerSim.Separate(a,b)` static helper).
- [ ] Red/green/commit `feat(core): footballer movement, sprint and stamina`.

### Task 5: Possession, dribbling, interception, tackles

**Files:** `PossessionRules.cs`; test `PossessionTests.cs`.

**Interfaces:** `class PossessionRules { int? OwnerId; void Update(BallSim ball, IReadOnlyList<PlayerSim> players, MatchConfig c, float dt); bool TryTackle(PlayerSim tackler, IReadOnlyList<PlayerSim> players, BallSim ball, MatchConfig c); void Release(); }`

Rules: a loose ball within `ControlRadius` of a player's feet and below 1.0 m height is taken (kicker locked out for `KickLockout`). Owner's ball is placed `DribbleOffset` ahead of facing each tick with owner's velocity (no physics). Interception = a passing/shot ball (owner null) that comes within control radius of any eligible player and is slower than 22 m/s is taken; faster balls rebound off the player body (Task 3 collision). Tackle: if tackler is within `TackleReach` of the owner and cooldown is 0 → owner loses ball, is stunned `TackleStun`, tackler gets ball; always sets tackler cooldown. Missed tackle stuns the tackler 0.3 s (risk/reward).

- [ ] Tests: `LooseBall_InRange_IsPickedUp`; `Kicker_CannotRepickup_DuringLockout`; `Dribble_KeepsBallInFront`; `TwoPlayersReachBall_ClosestGetsIt` (tie → lower Id); `SlowPass_IsIntercepted_ByOpponentInLane`; `FastBall_HitsPlayer_DoesNotPassThrough` (rebounds, not owned); `Tackle_InReach_StealsBall_AndStunsVictim`; `Tackle_OnCooldown_DoesNothing`; `MissedTackle_StunsTackler`; `HighBall_OverHead_NotPickedUp` (y = 1.5).
- [ ] Red/green/commit `feat(core): possession, dribbling, interception and tackles`.

### Task 6: Pass and shoot actions

**Files:** `Actions.cs`; test `ActionsTests.cs`.

**Interfaces:** `static class Actions { int? PickPassTarget(PlayerSim passer, IReadOnlyList<PlayerSim> players); Vector3 PassVelocity(PlayerSim passer, PlayerSim target, MatchConfig c); Vector3 ShotVelocity(PlayerSim shooter, float chargeSeconds, PitchGeometry g, MatchConfig c); }`. `PlayerSim` gains `float ShootCharge` (accumulates while `ShootHeld`, shot fires on release).

Approach: pass target = teammate (2v2 → the only teammate); aim at the teammate's position + velocity × travel time (one fixed-point iteration), speed lerps Min→Max by distance 5→25 m, flat (vy 0) unless an opponent is within 1 m of the line, then vy = 3. Shot: direction is toward the opponent goal centre, bent toward the shooter's stick direction by up to ±(GoalWidth/2 − 0.4) m on the goal line; speed lerps Min→Max by `charge/ShotChargeTime` clamped to 1; lift vy = ShotMaxLift · (0.15 + 0.5 · chargeRatio), so a full shot from 15 m stays under the bar (pinned by the penalty-spot test).

- [ ] Tests: `Pass_TargetsTeammate`; `Pass_LeadsMovingTeammate` (ball meets teammate within 1 m); `Pass_Speed_ScalesWithDistance`; `Pass_Lobs_WhenOpponentBlocksLane`; `Shot_TapVsFullCharge_SpeedMinMax`; `Shot_ChargeClampsAtMax`; `Shot_FromPenaltySpot_FullCharge_EntersGoalUnderBar` (simulate with BallSim end-to-end); `Shot_AimBiasedByStick_StaysOnFrame`.
- [ ] Red/green/commit `feat(core): passing and charged shooting`.

### Task 7: Match state machine

**Files:** `MatchSim.cs`; test `MatchSimTests.cs`.

**Interfaces:** `class MatchSim { MatchSim(MatchConfig c, int seed); MatchPhase Phase; float TimeRemaining; float PhaseTimer; int ScoreBlue, ScoreRed; IReadOnlyList<PlayerSim> Players /* 0,1 Blue; 2,3 Red */; BallSim Ball; PossessionRules Possession; int Tick; event Action<Team> GoalScored; event Action Kicked; event Action<int,int> Tackled; void Step(PlayerInput[] inputs /* length 4 */); MatchResult Result /* null until FullTime: winner Team? (null = draw), scores */; }`

Flow: Countdown (3 s, players frozen at kickoff spots, ball at centre) → Playing (clock runs) → on goal: score++, GoalScored (3 s celebration, clock paused) → Countdown with the conceding team kicking off → when TimeRemaining hits 0 in Playing: FullTime. Kickoff spots: each team at its own half, ±4 m in Z, 6 m from centre; kicking-off team's player 1 starts 1 m from the ball.

- [ ] Tests: `NewMatch_StartsInCountdown_PlayersAtKickoffSpots`; `AfterCountdown_Playing_ClockRuns`; `Goal_IncrementsScore_AndResetsToKickoff_ConcedingTeamKicks`; `Clock_Paused_DuringCelebration`; `Clock_HitsZero_FullTime_WithWinner`; `EqualScore_FullTime_IsDraw`; `Goal_OnFinalTick_Counts`; `InputsIgnored_DuringCountdown`; `SameSeedSameInputs_SameState` (determinism over 3,000 ticks); `MatchSim_IdleBall_IsReachable` (with 4 BotBrains — see Task 8 — ball gets owned within 5 s from a dead corner; add this test in Task 8).
- [ ] Red/green/commit `feat(core): match flow, score, timer and kickoffs`.

### Task 8: Control switching and Bot AI

**Files:** `ControlSwitcher.cs`, `AI/BotBrain.cs`, `AI/DifficultyProfile.cs`; tests `ControlSwitcherTests.cs`, `BotBrainTests.cs`.

**Interfaces:**
- `class ControlSwitcher { int ControlledId; void Update(MatchSim m, Team humanTeam, bool switchPressed); }` Rules from spec: our ball → controlled = carrier; else closest-to-ball teammate, with 0.4 s hysteresis so it doesn't flicker; SWITCH forces the other teammate and holds the choice for 1.5 s.
- `class DifficultyProfile { float ReactionDelay; float SpeedFactor; float AimError; float TackleChancePerSec; static DifficultyProfile For(Difficulty d); }` Easy (0.45 s, 0.8, 2.0 m, 0.5), Normal (0.25, 0.92, 1.0, 1.2), Hard (0.1, 1.0, 0.4, 2.5).
- `class BotBrain { BotBrain(int playerId, DifficultyProfile p, int seed); PlayerInput Think(MatchSim m, float dt); }` Roles each tick: carrier → shoot if within 16 m of goal and lane open, else pass if teammate more open by > 3 m, else dribble toward goal avoiding nearest opponent; teammate has ball → run to support spot (ahead and to the far side); opponent has ball → closest bot presses + tackles, other marks the free opponent goal-side; loose ball → closest bot chases, other holds shape.

- [ ] Tests: `Switch_FollowsCarrier`; `Switch_ClosestToLooseBall_WithHysteresis`; `SwitchButton_ForcesOtherTeammate`; `Bot_Carrier_ShootsInRange`; `Bot_Chases_LooseBall`; `Bot_Presses_Carrier_AndTackles`; `HardBeatsEasy_OverTenMatches` (headless sims, Hard team wins ≥ 7); `MatchSim_IdleBall_IsReachable`.
- [ ] Red/green/commit `feat(core): player switching and practice AI`.

### Task 9: Unity match runtime (TickRunner + views + camera)

**Files:** `Bootstrap/TickRunner.cs`, `Bootstrap/PracticeMatchController.cs`, `Views/*`, `Camera/MatchCamera.cs`, `Scenes/Match.unity`; PlayMode test `Tests/PlayMode/MatchScenePlayTests.cs` (asmdef `MFR.Game.Tests`).

**Interfaces:** `TickRunner : MonoBehaviour { MatchSim Sim; float Alpha /* interpolation 0..1 */; Func<PlayerInput[]> InputProvider; bool Paused; const int MaxCatchUpTicks = 5; }`; static testable `int TickRunner.TicksToRun(ref float accumulator, float frameDt, float dt, int max)`.

- Pitch built procedurally by `PitchBuilder` from `MatchConfig` (grass with mowing stripes shader/material, white lines: boundary, centre line, centre circle r = 4 m, goal areas 3 m × 10 m, corner arcs; goals with posts, crossbar and cloth-like net mesh).
- `StadiumBuilder`: boards around the pitch with fictional sponsor texts ("Zappo Cola", "Kickr", "Volt Boots"...), 2 small stands with instanced low-poly crowd, 4 floodlight towers, scoreboard object.
- `FootballerView`: phase 1 characters are stylised low-poly figures assembled in Blender (big head, team kit, shorts, boots, hair variants, 4 skin tones) exported as FBX with idle/run/sprint/kick/pass/tackle/celebrate clips via an Animator driven by sim state; if Blender export blocks progress, ship procedural capsule-based figures first and swap later.
- `MatchCamera`: angled top-down (≈ 55° pitch), frames the whole pitch width; follows the controlled player along X with smoothing, clamped so both goals' areas stay readable.

- [ ] EditMode test `TickRunner_CapsCatchUpTicks` (frameDt 1.0 → 5 ticks, accumulator retained ≤ dt).
- [ ] PlayMode tests `MatchScene_Loads_AndClockRuns` (after 5 s real time TimeRemaining < 180) and `BallView_FollowsSim` (view pos within 0.3 m of interpolated sim pos).
- [ ] Red/green; play in Editor; commit `feat(game): match scene, views and camera`.

### Task 10: Touch controls and haptics

**Files:** `Input/VirtualJoystick.cs`, `Input/ActionButton.cs`, `Input/TouchInputSource.cs`, `Input/Haptics.cs`; tests `TouchInputTests.cs` (EditMode, pure mapping functions).

**Interfaces:** `TouchInputSource : MonoBehaviour { PlayerInput Read(); }` combining joystick + buttons + keyboard/gamepad fallback (WASD, Shift, J pass, K shoot hold, L tackle, Space switch) for Editor testing. `static Vector2 VirtualJoystick.Map(Vector2 dragPixels, float radiusPixels, float deadZone = 0.12f)`.

Layout: floating joystick anywhere on the left 45% of the screen; right side buttons SHOOT (largest), PASS, TACKLE, SPRINT, plus a small SWITCH; all inside safe area, sized in physical mm via `Screen.dpi` (min 12 mm). Haptics: light on pass, medium on shot release, heavy on goal and successful tackle (Android Vibrator via `AndroidJavaObject`, iOS `Handheld.Vibrate` fallback; settings toggle).

- [ ] Tests: `Joystick_DeadZone_ReturnsZero`; `Joystick_Clamps_ToUnitLength`; `ShootButton_HoldThenRelease_ProducesShootHeldThenFalse`.
- [ ] Red/green; on-device test on an Android phone; commit `feat(game): touch controls and haptics`.

### Task 11: HUD, menus and match flow UI

**Files:** `UI/*`, `Scenes/MainMenu.unity`.

- Main menu: PRACTICE (works), QUICK MATCH / PLAY WITH FRIENDS / RANKED show a clear "Online play arrives in the next update" panel (no dead buttons), SETTINGS (sound, music, haptics, graphics quality), title art.
- Practice setup: difficulty Easy/Normal/Hard, match length 3 min (1/3/5 options), PLAY.
- HUD: scoreboard (BLUE x – y RED), clock mm:ss, 3-2-1-GO countdown, "GOAL!" banner, shot-charge meter around SHOOT button, sprint stamina bar, pause button.
- Pause: resume, restart, quit to menu; pauses `TickRunner` and on `OnApplicationPause`.
- Results: final score, winner/draw text, simple match stats (shots, passes, tackles from sim events), PLAY AGAIN / MENU.

- [ ] PlayMode test `Menu_Practice_StartsMatch` and `Pause_StopsClock`.
- [ ] Red/green; commit `feat(game): menus, HUD, pause and results`.

### Task 12: Juice, audio and Android build

**Files:** `FX/*`, `Audio/`, URP mobile asset settings, `ProjectSettings` (bundle id `com.firstoption.minifootballrivals`, product name "Mini Football Rivals").

- Goal celebration: scorer celebrate animation, confetti burst in team colour, crowd jump wave, camera punch-in, slow-mo 0.3 s.
- Ball trail on fast shots, kick dust puffs, tackle impact flash, screen shake on post hit.
- Audio: crowd ambience loop, kick/pass/post/net sounds, whistle for kickoff/full time, goal roar, UI clicks, music loop in menu (all generated or CC0, original).
- URP mobile: single directional light with soft shadows (medium), MSAA 2x, baked ambient, 60 fps target (`Application.targetFrameRate = 60`).
- [ ] Build APK in batch mode (`-buildTarget Android -executeMethod MFR.Editor.BuildScript.BuildAndroid`) → APK in `Builds/Android/`.
- [ ] Run full EditMode + PlayMode suites → all pass. Commit `feat: polish, audio and Android build`.

---

Phases 2–4 (online, ranked, cosmetics) get their own plans once phase 1 is played and the rest of the spec (section 10+) arrives.
