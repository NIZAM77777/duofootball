# Goal Rush Arena — CrazyGames upload guide

Everything needed to submit the web version to CrazyGames, and how the game meets their rules.
Rules checked against the official developer docs on 4 December 2026 and again on 6 December 2026
(docs.crazygames.com, Requirements section).

**Status:** submitted on 8 December 2026 as **Game ID 202450** (Basic launch, desktop only), "Awaiting review",
portal page `developer.crazygames.com/games/f0d410d6-fc3c-4c83-b30a-29474b1b9469`. It was submitted as a new game
under the CrazyGames account that is signed in in Brave. Earlier entries: Game ID 197797 (5 December) and Game ID
199780 (6 December) were rejected on overall quality. This version adds the full stadium, the Arena Cup, the
content pack (web download about 23 MB) and the cover-art loading screen; the QA tool measured a 4.2 s first load.
Section 7 lists what the portal needs that is easy to miss.

---

## 1. What to upload

Everything is collected in **`Builds/CrazyGames-Upload/`** (with a `README.txt` that repeats the form text):

| Item | File | Notes |
|---|---|---|
| Game files | `1-game/GoalRushArena-CrazyGames.zip` | Upload as an **HTML5** game (not the "Unity" type). The zip has `index.html` at its root plus `mfrnet.js` and `Build/`. Our own page is required: it starts the CrazyGames SDK and carries the friends-play connection. |
| Cover, landscape | `2-covers/cover-1920x1080.png` (16:9) | Mandatory. Only the game title as text. No borders, no "NEW"/"PLAY" words, no store logos. Keep the title out of the top-left corner: CrazyGames draws its "New" / "Updated" labels there (the form's "Show label zone" box shows the area). |
| Cover, portrait | `2-covers/cover-800x1200.png` (2:3) | Mandatory. Same rules. |
| Cover, square | `2-covers/cover-800x800.png` (1:1) | Mandatory. Same rules. |
| Preview video, landscape | `3-videos-under-10MB/preview-landscape-1920x1080.mp4` | 18 s, 1080p 16:9, no sound, starts on the cover, real gameplay ending on a goal, no cursor, no black bars. |
| Preview video, portrait | `3-videos-under-10MB/preview-portrait-1080x1620.mp4` | 18 s, 1080 x 1620 (2:3), same rules. |

The textures and music live in a content pack of four files, `grcontent1` to `grcontent4`, next to the build
(`StreamingAssets`). They load after the game has started, so they add to the download size but not to the wait.
Each file is under 10 MB on purpose: that is the most the browser upload tool can send in one go.

`1-game/flat/` is the same build with every file in one folder, for uploading file by file through the portal's
multi-file box. Its `index.html` differs from the zip's: no `Build/` prefix, `streamingAssetsUrl: "."`, and a small
hook that turns `//grcontent` requests into `/grcontent`. Remake it after every web build.

How to remake the covers and videos after changing the game is in section 6.

Rebuild the zip at any time with:

```
.\build-web.ps1
```

Always build the web version through this script. It leaves Unity's online packages (Netcode, Transport,
Sessions, Cloud Save, Leaderboards) out of the browser build, which never uses them, and puts the package list
back afterwards. Building with `BuildScript.BuildWebGL` directly still works but the download is several
megabytes bigger.

---

## 2. Submission form — ready-to-paste text

**Title:** Goal Rush Arena

**Genre / tags:** Sports, Football, Soccer, Multiplayer, 2 Player, Arcade, 3D

**Short description:**
Fast arcade football from 1v1 up to 4v4, with a goalkeeper in every goal. Pull off rainbow flicks and double
touches, time your sliding tackles and curl it into the top corner. Play the bots, or send a link and play your
friends.

**Description:**
Goal Rush Arena is quick, colourful arcade football. Choose 1v1, 2v2, 3v3 or 4v4 — every match has an AI
goalkeeper in each goal. Beat defenders with skill moves (rainbow flick, double touch, drag-back), slide in to win
the ball, pass and shoot with power and curl. Pick Easy, Normal or Hard bots and slow, normal or fast game speed.
New players get a quick illustrated how-to-play and a guided practice match.

Arena Cup: take on eight clubs in a knockout cup — quarter-final, semi-final and final, each round tougher than
the last, with drawn games settled on penalties. Win the final to lift the trophy and earn bonus coins.

Play with friends: press PLAY WITH FRIENDS, copy the invite link and send it — your friends land straight in your
room. Empty spots are filled by bots, so the match always starts. Win matches to level up and unlock new kits,
hairstyles and boots in the Locker Room.

**Controls (keyboard):**
- WASD / Arrow keys — move
- Shift — sprint
- J or Z — pass (aim with the stick/keys)
- Space (or K / X) — shoot (hold longer for more power)
- I or V — skill move (no direction: rainbow flick · sideways: double touch · back: drag-back)
- L or C — tackle (while running: sliding tackle)
- Q or E — switch player
- P — pause

**Controls (touch):** on-screen joystick plus SHOOT, PASS, SKILL, TACKLE, SPRINT and SWITCH buttons.

**Controls (gamepad):** left stick move · A pass · B shoot · X tackle · Y switch · RB skill · RT/LB sprint.

**Orientation:** Landscape.

**Multiplayer:** yes — online with friends (private rooms via invite link).
**Lobby sizes to declare:** 2 to 8 human players per room (1v1 = 2, 2v2 = 4, 3v3 = 6, 4v4 = 8). Bots fill any
free spots, so a room can start with 1 human.

**Mobile:** not declared yet. The game has touch controls and is small enough, but the web build was never tested
on a real phone, so the submission is marked desktop only. Test with the QA tool's QR code, then tick
"The game supports mobile devices" (landscape) in an update.

---

## 3. CrazyGames plans: Basic Launch and Full Launch

| | Basic Launch | Full Launch |
|---|---|---|
| What it is | A 7–21 day test with a limited audience | The full release across CrazyGames |
| SDK | Optional | Mandatory (all integration requirements) |
| Ads / money | Off, no revenue | On: revenue share from ads served through the CrazyGames SDK |
| Decided by | — | Basic Launch results: average play time, Day-1 retention, conversion, and (for launches from 23 Nov 2026) click-through rate on the cover |

- Multiplayer games with a large audience can be moved straight to Full Launch; the QA team decides.
- In-game purchases are only possible in Full Launch, through Xsolla. **This game has none** (all unlocks come
  from playing), so nothing to set up.
- Technical support from CrazyGames starts after 50,000 plays.

The game is already built to the **Full Launch** level, so nothing needs changing between the two stages.

---

## 4. Requirements checklist — how the game meets each rule

### Technical
| Rule | Status |
|---|---|
| Initial download ≤ 50 MB (≤ 20 MB for the mobile homepage) | ✅ 7.4 MB in total (Brotli); CrazyGames' QA tool measured a 5.9 s first load and about 1.2 s on repeat loads |
| Total ≤ 250 MB, ≤ 1500 files | ✅ 6 files |
| Relative paths only | ✅ |
| Works in Chrome and Edge | ✅ (WebGL 2, tested in Chromium) |
| Mouse, keyboard **and** touch | ✅ keyboard, mouse menus, gamepad, full touch controls |
| Landscape on desktop | ✅ |
| Device type from the SDK, not from touch detection | ✅ uses `user.systemInfo.device.type` on CrazyGames |
| Text selection disabled (CSS `user-select: none`) | ✅ in `index.html` |
| No sitelock problems | ✅ no sitelock |
| No personal data collected beyond SDK events | ✅ |
| Same physics at any refresh rate | ✅ fixed 50 Hz simulation |

### SDK
| Rule | Status |
|---|---|
| `gameplayStart` when play starts/resumes, `gameplayStop` on every break | ✅ matches, tutorial, pause, results, online matches |
| `happytime` sparingly | ✅ only after a win |
| Respect the portal's **mute** setting | ✅ portal mute overrides game sound |
| Progress saved to the CrazyGames account (Data module) | ✅ profile (level, coins, unlocks) and tutorial flag |
| Use the CrazyGames username | ✅ shown in rooms when the player is logged in |
| No other login systems | ✅ none |

### Ads
| Rule | Status |
|---|---|
| Only ads through the CrazyGames SDK | ✅ |
| Midgame ads never during gameplay, never on navigation buttons | ✅ only when pressing PLAY AGAIN after a match |
| Game paused and muted during the ad, continues on error | ✅ |
| Game works with ads disabled / adblock | ✅ (Basic Launch has ads off) |
| No banners during gameplay | ✅ no banners |

### Gameplay and quality
| Rule | Status |
|---|---|
| English | ✅ |
| Readable at small iframe sizes (e.g. 800×450) | ✅ UI scales to every aspect ratio |
| No custom fullscreen button | ✅ |
| No dead buttons | ✅ QUIT appears only in the Android/Windows apps (a web page can't close its own tab) |
| No links to other sites, games or stores | ✅ |
| PEGI 12 | ✅ cartoon football, no violence |
| New players reach gameplay in ≤ 1 click | ✅ first launch: the illustrated how-to-play turns its own pages and leads straight into the guided practice match (0 clicks); afterwards PLAY → match setup |
| Skippable in-game onboarding showing controls | ✅ 7-card illustrated walkthrough (touch or keyboard art to match the device) + 6-lesson playable tutorial, both with SKIP |
| Buttons fit small phones | ✅ touch controls sized in millimetres, SMALL / MEDIUM / LARGE (Settings → BUTTON SIZE) |
| Solo play as prominent as multiplayer | ✅ PLAY is the biggest button |
| Original names and assets | ✅ all made for this game |

### Multiplayer ("Online with friends")
| Rule | Status |
|---|---|
| Share the player's room with `updateRoom` (roomId, isJoinable, inviteParams) | ✅ joinable while the room is in the lobby with a free spot |
| `leftRoom` when leaving | ✅ |
| Invite link that opens the game in the room | ✅ COPY INVITE LINK button (`inviteLink({ room })`) |
| Read `inviteParams` on start; join-room listener while playing | ✅ friends skip the menu and tutorial and land in the room |
| Instant multiplayer (`isInstantMultiplayer`) | ✅ opens a fresh room straight away |
| Keep the group together between matches | ✅ after full time the room goes back to the lobby; the host starts the next match |
| Show CrazyGames usernames | ✅ |
| Chat moderation / `disableChat` | ✅ not needed: the game has no chat |

---

## 5. How friends play in the browser

- **Host:** PLAY WITH FRIENDS → a room opens → COPY INVITE LINK → paste it to friends (any chat app).
  Friends on CrazyGames also see the room on the site and can join from there.
- **Friend:** opens the link → the game loads straight into the room (no code, no tutorial).
- The host picks 1v1 up to 4v4 and presses START MATCH. Empty spots are bots; keepers are always bots.
- How it works: the host's browser runs the match and friends connect directly to it (WebRTC peer-to-peer).
  The free public PeerJS broker (`0.peerjs.com`) is only used to introduce the browsers; no game data goes through
  it, and no server of ours is needed.
- **Limits:**
  - About 1 in 10 network pairs (strict company or mobile-carrier firewalls) cannot connect peer-to-peer without
    a relay server (TURN). Those players see "Couldn't reach your friend's room" and can play the bots instead.
  - If the host switches to another tab, the browser pauses the game, so the match pauses for everyone.
- **Scaling later:** for a large audience, run your own broker (`npx peerjs --port 9000`, any small Node host)
  and change `host`/`port` at the top of `Assets/WebGLTemplates/CrazyGames/mfrnet.js`. A TURN server (for
  example coturn) added to the `ice` list there lets the last 10% connect.

---

## 6. Remaking the covers and videos

Both are made by the game itself, so there is no mouse cursor and no recording software. Build Windows first
(`-buildTarget StandaloneWindows64 -executeMethod MFR.Editor.BuildScript.BuildWindows`), then from the project folder:

**Covers.** The covers now in the upload folder are the owner's key art (see section 7), not game screenshots.
The commands below make screenshot covers (an action shot plus the title) if they are ever wanted again:

```
Builds/Windows/GoalRushArena.exe -screen-fullscreen 0 -popupwindow -screen-width 1920 -screen-height 1080 -mfroffline -mfrcover Builds/CrazyGames-Upload/2-covers/cover-1920x1080.png
Builds/Windows/GoalRushArena.exe -screen-fullscreen 0 -popupwindow -screen-width 400 -screen-height 600 -mfrcoverscale 2 -mfroffline -mfrcover Builds/CrazyGames-Upload/2-covers/cover-800x1200.png
Builds/Windows/GoalRushArena.exe -screen-fullscreen 0 -popupwindow -screen-width 800 -screen-height 800 -mfroffline -mfrcover Builds/CrazyGames-Upload/2-covers/cover-800x800.png
```

**Videos**, step 1: record frames of a bots-only match (80 s each; `events.txt` in the folder lists the goal frames):

```
Builds/Windows/GoalRushArena.exe -screen-fullscreen 0 -popupwindow -screen-width 1920 -screen-height 1080 -mfroffline -mfrvideo C:/temp/vidL -mfrvideoseconds 80
Builds/Windows/GoalRushArena.exe -screen-fullscreen 0 -popupwindow -screen-width 540 -screen-height 810 -mfrvideoscale 2 -mfroffline -mfrvideo C:/temp/vidP -mfrvideoseconds 80
```

Step 2: turn 17 s of frames (510, from a start frame that ends just after a goal) into an MP4 with the cover first.
The cover must be the same size as the frames (make a 1080x1620 one with `-screen-width 540 -screen-height 810 -mfrcoverscale 2`):

```
unity run . --editor-version 6000.3.11f1 -- -executeMethod MFR.Editor.VideoEncoder.Encode -mfrframes C:/temp/vidL -mfrout Builds/CrazyGames-Upload/3-videos/preview-landscape-1920x1080.mp4 -mfrstart 0 -mfrcount 510 -mfrcover Builds/CrazyGames-Upload/2-covers/cover-1920x1080.png
```

---

## 7. Portal steps that are easy to miss

The portal goes Upload → QA → Details → Submit.

- **A rejected entry keeps its name.** A rejected game cannot take a new upload, and "Submit a game" refuses a
  name that is already used. Remove the rejected entry first, then submit again under the same name.
- **QA step.** Open the preview, play until the match starts, then press "Continue" in the QA tool. The checklist
  page only gets its results from that live preview tab, so never reload the checklist page (it then says
  "Failed to retrieve QA results" and the preview has to be restarted).
- **Invite link.** "InviteLink functionality used" is only detected if COPY INVITE LINK is pressed in the game
  during the QA preview.
- **Instant multiplayer.** Test it with the QA tool's "Instant Multiplayer" switch followed by "Relaunch"; the game
  must open the friends room straight away.
- **Covers.** Tick "Show label zone" on the Details step and check the title stays clear of the top-left box.
  The box is small on the landscape and portrait covers but covers about a third of the square one. The portal
  refuses a PNG that has a transparency channel ("This image has transparent areas"), even when nothing in it is
  see-through: save covers as plain 24-bit PNG. The current covers are the owner's key art, widened and
  heightened with AI outpainting; the square one is cut from the landscape cover with extra grass below so the
  title sits to the right of the label box.
- **Tags and tools.** Tags used: Soccer, Football, 2 Player, 3D, Ball (five at most). "Which tools did you use?"
  is a list of AI tools; Claude is selected.
- **Videos.** Upload 15–20 s files; CrazyGames converts them into a short, small hover clip of its own.
- **Last step.** Two boxes: the Developer Portal Terms & Conditions and the PEGI 12 statement. After
  "Submit for approval" the game page shows "Awaiting review" and My Games lists it with the same status.
