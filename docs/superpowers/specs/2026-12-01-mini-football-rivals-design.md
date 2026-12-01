# Mini Football Rivals — Design

Date: 2026-12-01 · Owner: FIRST OPTION · Status: approved to build (owner said "develop it", handing over all technical choices)

## Intent

An original, cartoon-style, 3D arcade football game for Android and iOS. Four players, two teams of two (Blue vs Red), 3-minute matches, built for short mobile sessions. Easy to learn, hard to master. It must be a real playable game, not a UI mockup. The owner wants a polished, launch-quality result and gave full freedom over tools (Unity, Blender, anything needed).

Source spec: the owner's "Master Game Development Prompt", sections 1–9 received. Section 10 (Matchmaking) onward was cut off; this design covers what was received and leaves matchmaking details to be filled in when the rest arrives.

## Goals

- Fun, responsive 2v2 arcade football on a small pitch, with run, sprint, dribble, pass, shoot (hold to charge), tackle, intercept, block.
- Four modes: Practice (offline vs AI, 3 difficulties), Quick Match, Play with Friends (room code, team choice), Ranked (skill rating, points up/down, extra time or penalties on a draw).
- Server-authoritative online play with a swappable network backend.
- Clean, colourful, original look: small stadium, animated crowd, lights, ad boards (fictional brands), scoreboard, goal celebration.
- Comfortable touch controls on all phone sizes, with haptics.

## Non-goals (for now)

- Real clubs, players, logos, kits or likenesses. Everything is original.
- 11-a-side or realistic simulation football.
- Monetisation and store submission (cosmetics are designed for, payment comes later and only on request).

## Anti-goals (would make it a failure even if it "works")

- Ball tunnelling through players, posts or walls; ball teleporting; jittery online movement.
- Confusing player switching.
- Buttons that do nothing.
- Practice mode needing the internet.

## Constraints

- Unity 6 (LTS) + C#, URP for mobile. Owner's Windows PC already has Unity installed; builds and tests run there.
- Target 60 fps on mid-range phones; portrait-free, landscape only.
- Match length 180 s default; draw allowed in casual; ranked resolves draws.

## Approaches considered

1. **Gameplay on Unity's PhysX (Rigidbodies) + network transform sync.** Fast to start, but PhysX is not deterministic across devices, makes server authority and replay hard, and ball tunnelling/glitches need constant tuning. Rejected.
2. **Pure C# match simulation (no Unity dependency), Unity as the presentation layer. (Chosen.)** All rules — ball flight, friction, bounce, possession, pass/shoot/tackle, goals, timer, AI — live in a plain C# library ticked at a fixed 50 Hz. Unity renders it with interpolation. The same simulation runs offline, on the host/server online, and in fast EditMode unit tests (true TDD). Swept collision on a small, known world (walls, posts, players as circles) means no tunnelling.
3. **Photon Fusion.** Strong product, but adds a third-party dependency and its own simulation model. Kept as a possible backend behind the network interface, not the default.

**Networking pick:** Unity Netcode for GameObjects + Unity Multiplayer Services (Sessions for quick join and private room codes, Matchmaker for ranked, Relay for NAT, Authentication, Cloud Save / Leaderboards for rank points). Server authority: the host or a dedicated server (Multiplay Hosting, later) runs the simulation; clients send inputs only and receive snapshots. All of it sits behind an `IMatchNetwork` interface so the backend can be swapped (e.g. to Photon) without touching gameplay.

## Architecture

```
MFR.Core      (pure C#, no UnityEngine)  — simulation, rules, AI, ratings
MFR.Core.Tests (EditMode NUnit)          — TDD for all of the above
MFR.Game      (Unity)                    — views, input, camera, UI, audio, FX
MFR.Net       (Unity, phase 2)           — IMatchNetwork + NGO/UGS implementation
```

- **Fixed tick:** 50 Hz (`dt = 0.02`). Unity accumulates time and calls `MatchSim.Tick(inputs)`; views interpolate between the last two states.
- **Coordinates:** pitch on the X/Z plane, X along the length (Blue defends −X, Red defends +X), Y up for ball height.
- **Inputs:** one `PlayerInput` per footballer per tick (move vector, sprint held, pass pressed, shoot held/released, tackle pressed, switch pressed). Humans, AI and network all produce the same struct.

## Key gameplay values (tuning defaults, all in one `MatchConfig`)

| Value | Default |
|---|---|
| Pitch (inside boards) | 40 m × 26 m |
| Goal mouth width / height | 6 m / 2.2 m |
| Match length | 180 s; kickoff countdown 3 s; goal celebration 3 s |
| Run / sprint speed | 6.5 / 9.5 m/s; sprint stamina 2.5 s, refills in 4 s |
| Ball radius | 0.22 m; rolling deceleration 4 m/s²; wall restitution 0.7; gravity 9.81 |
| Pass speed | 14–20 m/s (scaled by distance), leads moving teammate |
| Shot speed | 16–30 m/s, charged over 0.8 s hold, max lift 4 m/s up |
| Control radius / dribble offset | 0.9 m / 0.6 m in front of feet |
| Re-pickup lockout after kick | 0.25 s for the kicker |
| Tackle reach / cooldown / stun | 1.6 m / 1.0 s / 0.4 s on success |

## Player switching

Each human owns one footballer online. In Practice (offline), the human owns Team Blue: control auto-moves to the Blue footballer closest to the ball when Blue doesn't have it, stays on the ball carrier when Blue has it, and a SWITCH button forces a swap. The uncontrolled teammate is AI-driven (support run when we have the ball, mark when we don't). A ring under the controlled player shows who you are.

## AI (Practice)

Utility-style per-tick decisions: chase loose ball, dribble toward goal, pass when a teammate is more open, shoot inside range, mark/press, tackle when in reach. Difficulty (Easy / Normal / Hard) scales reaction delay, speed, shot accuracy and tackle frequency.

## Ranked

Elo-style rating (start 1000, K = 32, team rating = average). Rank tiers named Bronze → Silver → Gold → Platinum → Diamond → Legend. Draws go to 60 s golden-goal extra time, then a 3-kick-each penalty shootout.

## Phases

1. **Practice vertical slice (offline):** core sim, AI, pitch/stadium, characters, camera, touch controls, HUD, menus, audio/FX, Android build. Fully playable.
2. **Online:** NGO + Sessions; Quick Match, Play with Friends (room code, team pick), server-authoritative sim, prediction for the local player, reconnection.
3. **Ranked + progression:** Matchmaker, ratings, tiers, leaderboards, extra time + penalties.
4. **Cosmetics + polish:** Blender-made characters and animations, customization (hair, skin, kits, boots, accessories), unlockables, iOS build.

## Left to the builder

Exact visual style details, sound design, UI layout specifics and tuning numbers within the ranges above.
