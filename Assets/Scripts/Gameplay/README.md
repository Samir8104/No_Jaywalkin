# No Jaywalking

Open `Assets/Scenes/LobbySample.unity` and press Play, or launch
`Builds/NoJaywalkingPrototype/No Jaywalking.exe`. Choose **Singleplayer**
for a complete game with three bots. Steam is optional for singleplayer.
Pressing Play directly in `ParkingLot` also starts a bot match automatically
when no Steam lobby or explicit local networking mode is selected.

For friends, run Steam, host a lobby, and share the numeric lobby code. Friends
can paste it into **Join Code** and choose **Join**. Everyone toggles Ready and
the game starts when all players are ready. Supports 2 to 8 players. Each friend needs their own Steam account and the
same build. Share the entire build folder, including `steam_appid.txt`, not just
the executable. The game uses Steam's development App ID 480.

## How to play

- Pedestrian: WASD to walk, mouse to look, Space to jump. Hold E at a payphone
  for three seconds (+1), or tap E in the green zone at the timing
  station (+1). Each living pedestrian earns +1 every 30 seconds.
- Driver: WASD to drive, Space for the rear-wheel handbrake, Left Shift to boost.
  Four seconds of boost are available each half. Boost reduces stability.
  Hold R for 1.5 seconds to reset the car, upright or overturned. Release R before resetting again.
  This costs one second of remaining boost.
  Steering is deliberately stiff and becomes more restricted at speed.
  Crashes produce brief sparks and debris on all players' screens.
- Hit an opposing pedestrian at speed for a ragdoll knockout and +2. Knocked
  out players follow their tumbling head in first person for two seconds, then
  spectate (Tab changes target) and respawn next half.
  Cars pass through pedestrians and ragdolls without losing speed. Hit
  detection still awards knockouts; terrain, props, and other cars remain solid.
  The ragdoll has jointed elbows, knees, and ankles. Its launch and tumble come
  from the car velocity and contact point, and preserve the walking pose.
  Jumps reach about 0.65 metres instead of the previous 1.2 metres.
- Esc opens the leave menu. The match continues while the menu is open.

There are three rounds, each with two 90-second halves. In every first half,
Red drives and Blue walks. In every second half, Blue drives and Red walks.
Roles swap after a single three-second pause. Each half uses new random spawn
points clear of props. Cars prioritize at least 28 metres of separation from
pedestrians and start facing away from nearby pedestrians.
Drivers win a half by eliminating every pedestrian. Pedestrians win at the time
limit. Winning a half adds 1 point. Scores accumulate through all six halves.
The host can start a rematch from the results screen.

The scoreboard shows each team's current role and a person icon for every
pedestrian. Filled icons are alive, outlined icons are knocked out. Points
just earned appear beneath the team's score, briefly popping, rising,
and fading in its team color. Joining an existing match or resetting scores
does not display old points. A centered timer displays a normal minutes-and-seconds
countdown (MM:SS), with a separate round/half caption. It rounds remaining time
up to the next second and clamps at zero. Half and
round results use large team-colored text.
The round result compares points earned across both halves, with Draw for a tie.
Drivers have a circular 0 to 100 mph speedometer with a smoothed needle, digital
speed and a thin boost line. The needle rotates in HUD coordinates so display
scaling keeps it centered. Host speed uses live car physics and clients use
replicated velocity. The compact top scoreboard uses Bahnschrift numbers in
each team's color. The extra team/role badge and Esc hint are removed.
Escape still opens the menu and controls.
Payphones unlock 15 seconds into each half, and flashing red beacons make the
stations easy to find. Cooldowns still run
without numerical timers on the HUD.

Normal Windows launches use the monitor's native resolution in borderless
fullscreen, overriding old low-resolution launch preferences. Rendering stays
at full resolution with SMAA. The parking lot keeps its night sky, with cool realtime moonlight, stronger
ambient fill, soft shadows, and lighter fog so the road, pedestrians, and
obstacles remain readable in a player build. The same lighting balance applies
when playing in the Editor and when regenerating the game scenes. Cars have
two warm spot headlights that illuminate the road and cast shadows; their
lenses glow, and the lights follow the car on hosts and clients.

The map is 160 by 128 metres. The north lot is 4 metres above the central lot,
the south lot is 3 metres below it, and the west terrace is 2.5 metres higher.
Broad slopes connect the areas. Parked cars, planters, containers, barriers, and
bollards create routes and cover.

## Project structure

- `GameManager`: host-authoritative inputs, roles, objectives, scoring,
  knockout checks, round state, and snapshots. Local camera and objectives live in
  the corresponding GameManager files. BotController supplies bot input.
- `PawnController`: pedestrian movement, vehicle input, boost, presentation, and
  client interpolation. Vehicles use `Vehicles/ArcadeCarController` and four
  WheelColliders with suspension and animated wheels.
- `RagdollController`: local jointed physics bodies triggered by synchronized
  knockouts. Ragdoll poses are cosmetic; knockout outcomes are authoritative.
- `MainMenuController`: the lobby scene's singleplayer button and launch options.
  The existing PurrLobby views handle Create, Browse, Join, and Ready, then load
  ParkingLot. `MatchConnectionManager` connects the lobby owner and clients using
  the existing PurrNet Steam transport.
- `GameBuilder`: **Tools > No Jaywalking > Create Game Scenes** regenerates
  the scenes, materials, and pedestrian prefab. Regeneration overwrites those
  generated assets, so preserve manual scene edits before using it.
- **Tools > No Jaywalking > Build Game** builds the two game
  scenes into `Builds/NoJaywalkingPrototype` without regenerating the arena.
  Lobby Sample is the main menu, and its matching bots button is maintained by
  **Tools > No Jaywalking > Configure Main Menu**.

The earlier lobby/sample scenes and standalone car playground remain available.
The lobby and arena are first in Build Settings.

## Development checks

Development builds accept `-practice -prototype-test` for an accelerated
three-round, six-half integration check. Use `-local-host -prototype-test` and, in a
second process, `-local-client -prototype-test` to exercise actual networking
over localhost UDP port 52741 without two Steam accounts. Look for
`PROTOTYPE_MATCH_PASS` in each process log. `-prototype-preview` also saves
gameplay/results screenshots when running with graphics enabled.
It also exports `prototype-parking-lot.png` using an offscreen camera, which
works with hidden test windows. `-prototype-lobby-test` checks standalone Steam
account recognition, lobby creation, metadata, ready state, and leaving.

Use `-practice -prototype-camera-test` to check camera stability through flips
and turns, obstacle clearance, boost FOV, terrain collision, and slope driving.
Use `-prototype-ui-preview` with graphics enabled to export menu and HUD layout
previews using the same layout, text, and fonts as the in-game UI.
Use `-prototype-menu-test` to click the lobby's bots button, verify three active
bots without Steam, return to the menu, and start again.
Use `-practice -prototype-vehicle-update-test` to sample eight-player spawns,
compare actual high-speed turning, and verify impact particles and cleanup.
The network integration check also verifies crash effects on every peer and
the five three-second transitions between halves.
Use `-practice -prototype-presentation-test` with graphics and no resolution
overrides to verify native display output, ambient lighting, icons, objective
lockout and beacons. It exports HUD and red/blue winner previews.
Use `-prototype-payphone-test` with graphics to check textured payphones,
collision meshes, flashing lights, interaction scoring, and points-indicator
animation, expiry, rapid scoring, and resets. It exports
`Temp/payphone-score-preview.png`.
Use `-prototype-night-lighting-test` with graphics to verify the night sky,
fog, readable unlit pavement, spawned car headlights, road illumination, and light activation. It
exports night and headlights-on/off previews into `Temp/`.
Use `-prototype-launch-collision-test` when launching `ParkingLot` directly to
check the offline startup fallback, knockout scoring without physical player
contacts, unchanged car speed through players/ragdolls, and solid world/car
collisions.
Use `-prototype-ragdoll-hud-test` from a direct arena launch to check timer
formatting and interpolation, actual jump height, articulated ragdoll motion
and joint stability, replicated death state, car momentum, and the two-second
first-person death view. It exports `prototype-timer-hud-preview.png` next to the executable.

This has basic online and offline modes: bot navigation is basic, remote movement uses
interpolation without client prediction, and the host leaving ends the session.
There is no host migration, matchmaking ranking, or persistence. Steam Internet
play should also be tested with friends on separate accounts and networks.
