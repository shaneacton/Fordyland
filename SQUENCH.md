# Fordyland in Squench

Fordyland is a Unity **2019.2.0f1** project (see `ProjectSettings/ProjectVersion.txt`). Build it only with that
editor (`C:\Program Files\Unity\Hub\Editor\2019.2.0f1`). A newer Unity upgrades the project for good. The editor
uses the legacy licence file `C:\ProgramData\Unity\Unity_lic.ulf` (Unity Personal, activated once by the owner).

## What the game is

You are a 4D cube. The window is split in two by the cameras of `Assets/Resources/Prefabs/Scenerenderer.prefab`
(their viewport rects are overridden in `Assets/Scenes/SampleScene.unity`):

- left, about 60%: the **3D view**, the 3D slice of the 4D world at your Q, seen from behind you (`camera3D`, layer `3D`);
- right, about 40%: the **side view**, the slice at your X and Z, with Q across and height Y up (`camera2D`, layer `2D`).
  It shows 4.2 of Q to each side of you **whatever the shape of the window** (`SceneRenderer.camera2Sees`): the narrower its part of the
  window, the further back its camera stands. The levels are laid out for that width, so never fix its distance.
  Its camera keeps you centred along Q (`SceneRenderer.updateCameras`), plus a small lead in the direction you move
  along Q (smoothed Q speed / 6, clamped to ±1, times 0.22 of the half-width, eased with SmoothDamp over 0.3 s). On the left,
  Z/X never moves you in 3D: what slides there are the platforms, which are a different 3D shape at every Q. On a respawn or level change
  more than half a view's width away, the side camera jumps straight to you. Its height follows you softly (`camera2Y`);
- a thin gap between them.

Controls (`Assets/Resources/Scripts/Player/PlayerController.cs`, all tuning numbers are constants at its top):
W/S/A/D move relative to the camera, Z/X move along the 4th dimension Q (P does the same as X, L as Z), Space jumps, E whips the tail. The mouse does nothing in play:
the player cannot aim the camera.
Tab (or the Levels button) opens the level picker. PC only, no mobile version.

Xbox controller (`Assets/Resources/Scripts/Player/Pad.cs`, the eight `Pad ...` axes at the end of
`ProjectSettings/InputManager.asset`, Windows XInput layout): left stick = W/A/S/D (analog: a light push
walks), D-pad left/right, right stick across or LB/RB = Z/X (D-pad up/down does nothing in play, at the owner's word), A = Space, X = E (the tail whip), Start or View = Tab. In the picker, stick/D-pad up and down move
a gold frame (`PadPick`, `PickFrame` in LevelManager), A plays the framed level, B closes it. Keyboard and pad add up.
**New input goes through both: read `Pad` wherever a key is read.**

- Movement is **velocity-driven in `FixedUpdate`**: x/z on `shape3.body`, q on `shape2.body.velocity.x`, with
  acceleration/braking (less in the air). Never move the player with `Entity.movePosition`/`MovePosition` again.
- Height is shared: each step the controller picks one y for both bodies (falling or resting, the body that is held
  up wins; rising, the one under a ceiling wins), applies its own gravity (bodies have `useGravity` off, no drag,
  interpolation on, a frictionless material) and gives both the same vertical velocity.
- Jump: grounded is a sphere cast down in either view; coyote time, a jump buffer, shorter hop when Space is let
  go early, faster fall. One double jump in mid-air (`airJumps`,
  `airJumpHeight`), given back on landing; it also works after walking off an edge.
- Wall jump (`wallJump*` constants, `WallContact`): in the air, Space while the input pushes into a wall (W/A/S/D
  against a 3D wall in the 3D view, Z/X against a wall in the side view) kicks you up and away from it, keeps your
  speed along it, gives back the double jump, and weakens steering for `wallJumpLock` so the kick sticks. It is
  checked before the double jump, so pressing into a wall never spends it.
- One wall never takes you up for ever: a kick off the same piece again, without standing on anything or kicking off another piece
  in between, is weak (`wallAgainHeight`) and does not give the double jump back (`kickedWall`, by the island's name, and in the side view also which way the wall faces: name two walls that face each other in the 3D view differently).
- Hang: near the top of any jump (`apexSpeed`) gravity drops to `apexGravityScale` while Space is held.
- Corner nudges (`LedgeLift`, `CeilingShift`, both with `Blocked`, an `OverlapBox` at the body's physics position in
  its own view): in the air, a cube whose bottom would run into a ledge it misses by up to `ledgeNudge` of its height
  is lifted onto it (3D along its motion, side view along q); rising into a ceiling corner it clips by up to
  `ceilingNudge` of its width slides sideways past it.
- `PlayerFeel.cs` (added to the player at run time, looks only, scaled time): each view's cube is drawn by a child
  `Look` copy of its mesh that squashes and stretches from its bottom on jumps and landings (the real
  `meshRenderer` is switched off; the collider never scales); a soft plum blob shadow on whatever is below in each
  view (root objects, so they are not part of the player's Squench outline); pooled dust puffs on landing, ground
  jumps, double jumps and wall kicks. The controller calls `Jumped`, `WallKick` and `Landed`.
- The player's 4D position is recorded each frame from the (interpolated) body transforms with
  `Entity.recordPosition`; the player no longer uses `checkIfMovedPhysically`.
- Camera: a flow field per level, `Assets/Resources/Scripts/Levels/CameraRoutes.cs`. Each level has a route (waypoints
  in x, z, q, each with a pitch and distance, keyed by level name; a level without one gets start -> middle of its
  finish). At the player's position the nearest place on the route (x, z and q count, height not) gives pitch and
  distance, and the camera looks from the player towards the route 7 units further on in x/z, so it shows the way to
  the finish. The controller eases towards that (`cameraTurnTime`, `cameraShapeTime`), snaps on a teleport, follows
  smoothly and dips a little on hard landings. It never comes closer for a wall (the owner found that ugly: the level
  must stay in view): a solid piece between it and the cube turns see-through in the 3D view (`Levels/SeeThrough.cs`,
  `_Fade` in `Isle.shader`). It writes `cameraAnchor` (unparented from the
  cube at start), which `SceneRenderer.updateCameras` copies. **When you add or move a level, design its route there.**

## Levels

`Assets/Resources/Scripts/Levels/`: `Levels.cs` lists every level (name, hint, start, `fallLimit`, pieces built from
`Shapes4` in world coordinates). The order: 1 Bounce meadow (`Meadow.cs`, below), 2 Ridge run (`Ridge.cs`, below), 3 Switchback isles (`Switchback.cs`),
then The shuttle (two fixed islands, a shuttle between them that moves in z
as you move in q), Drifting islands, the puzzle levels of `Puzzles.cs` (below), The spire (`Spire.cs`, below), and last The 4D garden (`Garden.cs`, below). (The old test levels, the sliding path and stepping stones, were deleted at
the owner's word.) `LevelManager` creates itself after the scene loads and loads the first level at once: the `Path` placed
in `SampleScene` is only where material and physics settings come from (and the offset of any level piece of kind
`path`, none now). Loading a level destroys the current pieces
(and unregisters them from `SceneRenderer`) and spawns the new ones as `Entity` + `LevelPiece`. A piece with a
`drift` (x, y, z per unit of q, set by `Levels.Island`) carries you: while you stand on it in the 3D slice,
`PlayerController.FixedUpdate` adds `LevelManager.DriftOf(collider)` times your q speed to your x/z velocity (your
own movement is relative to it), so you ride it instead of it sliding out from under you. Its y drift lifts you:
standing on it in either view (`DriftOf` matches both views' colliders), your vertical velocity is drift.y times
your q speed, and that rise still counts as grounded (`lastLift`). When you fall
below `fallLimit` you are put back at the level's start (`Entity.teleport`). **No invisible barriers** (the owner's word):
nothing stops you in q. Slide past where a piece ends in the 4th dimension and it is gone, so you fall, as off any
edge. The shuttle's islands reach from q -10 to 10, where the shuttle docks. Each level has a `Finish`
on its last platform, where the balloon is moored (see "The balloon"). Coming within its radius (`Finish.Reached`, plain 4D position,
no physics) shows "Level N complete!" for the 3 s of the ride, then loads the next level; after the last one it loads that level
afresh behind the open picker. It counts once per load.
It draws with IMGUI: the Levels button,
a banner (level name and hint for 7 s, "Fell off!" after a respawn, the finish message) and the picker. While the picker is open,
`Time.timeScale` is 0 and `PlayerController.Update` does nothing. Its input is ignored while Squench pauses
(`SquenchLink.IsPaused`). Every part it draws comes from `LevelManager.Parts()`, which the link lists as things.
The picker's rows get shorter when there are many levels, so it always fits the window.

### No long flat stretches along q (`Beds.cs`), in every level

**The owner's word: the side view always has a gap or something to jump over.** It shows 8.4 of q, so no ground may lie
flat along q for more than `Beds.longest` (6.6), in any level, also where the way runs through 3D. Ground is laid in beds (from q,
to q, top) with gaps of 1.2 to 2, steps of 0.8-1 or low walls of about 1 between them (rock, `Beds.Wall` on round islands,
`Puzzles.Low` on square ground), each a single jump, and what is over a gap is a little different in 3D.
**And something to jump is in sight from every spot you can stand on**, at any q, not only along the way, without moving first: 4.2 of q shows to each side of you in any window, so
a wall or step stands within 4.1 of every q there is ground at (the levels were laid out for 3.6; the rest is margin), or a gap with its far side within that. A bed between two gaps is therefore at most about 4.5 long, or has a wall of its own. A slab with both edges showing and nothing beyond is the very picture the owner disliked. Decorations go
through `Beds.Cut` (with `Decor4.Within`), so nothing hangs over a gap: not a crown, a post or a beam (`Assets/Squench/Editor/HangingOverGaps.cs` lists what does, in any level). `Assets/Squench/Editor/FlatStretches.cs` measures every level
(`-executeMethod FlatStretches.Check`), and `SightAlongTheWay.cs` (logged by the same) what is in sight from all over the ground, right up to the rims (all but thin lips at the sides of the two moving rides, the shuttle and the drifting islands): run it when you add or change ground.
**A squashed walker never bounces you into a gap.** With the direction held, the bounce carries you about 3 (up to 3.5) from where you hit it, which is up to 1 past its middle: along q
(with Space held too it is about 5.7, and there it lands on ground as well) a step up stands right behind the walker. **In 3D** you come down 1.6 to 4.1 past the waddler's
middle with W held, and 5.7 to 7.3 past it with Space held too. So either its island goes on for all of that (where nothing follows straight ahead), or the next gap lies between
the two: the island ends at least 3.9 past the waddler and the next one begins at most 5.5 past it, across all of its walk (which is why each walks only 1.3 to either side).
`Tools/squash-bot.mjs` squashes each one at the front, middle and back of its head, with and without Space: run it when you move a waddler or an island.
Where a ride ends (the shuttle, the drifting islands) a low wall stands at the last bit of q.
On ground that drifts (the shuttle), a jump keeps you riding: `PlayerController.ridingDrift` goes on carrying you until you
stand on something else, and a wall that holds you up in q stops the carrying (`heldUp`).

### The balloon (`Balloon.cs`, `Shaders/Balloon.shader`, every level's finish)

A pink and cream striped hot-air balloon, about 5.2 tall (`headroom` lifts the envelope so that the lemur and his tail, 1.5 tall, fit under it; the cube is only 0.2), made of twelve non-solid
pieces of kind `finish`, each to be pointed at: envelope, rigging, burner glow, basket, rim, cushion, mooring ropes, pegs. **Bright pink with
cream is the goal's own colour, nothing else uses it.** Shapes: `Decor4.Revolve` (round in x, z and q alike, so both views show the same
outline through the middle), `Decor4.Walls`, `Decor4.Ropes` (four ropes for the 3D view, two along q for the side view, each hidden where the finish's ground does not reach its peg).
`Finish.Mooring` says where it stands: at the finish's x and z and at your q (within the finish's q range, its basket never over the end of the ground), so the side view shows it
only once you are at it; with `Finish.alongQ` (Ridge run) at one q (`mooring` past the start of its range) and at your x and z, so the side view shows it all the way.
The stripes are painted by angle; the side view's flat slice gets its own material (`_Side`) that paints it as though it were round.

Reaching it: `Balloon.Begin`, then `Ride` every frame on game time: a hop into the basket (0.5 s), the mooring ropes drop, it lifts off (0.85 s). Meanwhile
`PlayerController.BeginRide` keeps your bodies kinematic and your input off, until `EndRide` (`LevelManager.Load`, so also when a level is picked
in mid-ride). The camera rises 0.8 of the way with it. `Finish.viewPitch`, `viewDistance` and `rideDistance` frame it: `CameraRoutes.At` blends to
them within 9 units of the finish. Keep a few units in front of it free of tall things. Moments can start in front of it: `m.play('Ghost doors', { goal: 4 })`
(`LevelManager.StartAtGoal`). `Materials/flat.mat` is used by nothing, and only keeps the `Unlit/Color` shader in the build (way arrows, burner glow): don't delete it.

### Gems (`Gems.cs`, `GemPlaces.cs`, `Shaders/Gem.shader`, every level)

**Deep blue, cut, with a plum edge and a white glint: the gems' own look, nothing else may use it.** (The pale glowing crystals are scenery.) `GemPlaces` lists each level's gems by
the level's name: over gaps and walls, behind you, past the way, on tops, in falls; the owner pointed at the sky over Ridge run's taller wall, and one hangs exactly there. `slide` lets one keep to your x and z (Ridge run and
the side stretches, as the walkers do), `slideQ` to your q within a range, `drift` moves it with ground that drifts. Heights to reach: see the top of that file; none may need a perfect double jump (the owner took one that did for out of reach). **After moving ground
or gems run `Tools/gem-bot.mjs`**: it fetches every one with the real keys and says from where.

- **Touch one in either view and it is taken, however far off it is in the other one** (the owner's word; `Touches`, by the sizes both are drawn at). So a view only draws one within `seenAlong` of you: what you see is what you can touch. It floats over your head; it is yours once you stand on something (`State.Coming`, then `Taken`). Fall or bump
  before that and it is back in its place (`GoBack`, from `Respawn`), so a jump to your death gives nothing. What is yours stays yours when you die; loading a level puts all back.
- `Levels.Walker.gem` (`.Wearing()`): that waddler wears one on its head, and drops it when beaten (`LevelManager.Fell` calls `Gems.Drop`): it pops up and comes to you by itself. A waddler that comes back after you
  died wears it again only if you had not landed with it.
- Each gem is a non-solid piece of kind `gem`, but never sliced: `PLAYER_RELATIVE`, its two slices swapped for one cut stone, scaled by how far off you are in q (3D view) or in x and z (side view). One between the camera and you shrinks away.
- On the screen (`LevelManager`): the counter at the top right of the 3D view, and at the balloon the card (`DrawCard`), where the gems you got land one by one while you rise. `finishPause` is the ride's length; Space or A skips the counting, then the ride.
  The most you ever brought to a level's balloon is kept in `PlayerPrefs` (`gems/<level name>`; never with `SQUENCH_CHECK` set) and shown in the picker, with the total.
- A banner says what they are for at the first one, to whoever has not finished a level yet; the first waddler's tip says that it drops one.

### Bounce meadow (`Meadow.cs`, level 1)

An easy 3D run straight ahead (+z) over seven round dusk islands (gaps 0.6-2.2, one low wall a normal jump clears).
Each island lies in beds along q (`Meadow.beds`) with low walls across it (`Meadow.walls`; the way's lanes are q 0, 8 and 15.7), and the way goes along q twice, with an arrow
and a `Levels.Tip`: from the wall island over a gap to where the stepping stone is (q 5 on), and over the green's low wall to where the
little stone and the finish are (q 13 on). Scenery changes along q too (flowers bloom in a wave, sky islands rise with trees
that grow, shards circle behind the balloon). Three `Levels.Level` fields, run by `LevelManager` for any level:

- `walkers` (`Levels.Walker`): waddlers, each three non-solid entities (body, eyes, pupils, `WaddlerShapes`) that walk
  back and forth, rock and bob (`MoveWaddlers`, `levelTime`, so they stand still while paused), and always sit at
  the player's q (they are round in q, and moving through q never leaves them behind). `TouchWaddlers` is plain
  geometry, no physics (keep each to a bed at its height with `qMin`/`qMax`): falling onto the head squashes it (flattens, then hidden until you next respawn) and calls
  `PlayerController.Bounce()` (`bounceHeight`, `bounceHeightHeld` while Space is held; the double jump comes back);
  any other touch sends you to the last checkpoint ("Bumped!"). Any respawn (fall, bump, hazard) brings every squashed one back (`ReviveWaddlers`).
- `checkpoints` (`Levels.Checkpoint`): a band across the way; passing it lights its lantern (violet to gold) and
  shows its tip; the lantern stands from `q0` to `q1`. Falls, bumps and hazards all go to `RespawnPoint()`: the last checkpoint, or the start.
- `tips` (`Levels.Tip`): a banner the first time you come within its radius, once per visit.

### Ridge run (`Ridge.cs`, level 2)

A side-view platformer: the way runs along q (Z / X) from q 0 to the finish at q 84-87.8, so it is played in the side
view. Every stretch is a `Decor4.Block` 8 wide in x and z (no falling off sideways in 3D), look `farisle` (grass by
slope, so any top height works): gaps of 2-3 in q, steps of 0.9-1.2, low walls, and two walls 1.9 and 2.05 tall (double jump, which rises 2 to 2.5, or a
wall jump). Its waddlers and checkpoints are the q kind: `Walker.alongQ` walks from `q0` to `q1` at `from.y` and keeps
to your x and z (touches count only q and height); each also gets a side eye at the front in q (`SideEyeShapes`), and
the side view's copy is mirrored to face the way it walks. `Checkpoint.alongQ` is a band across q; its lantern stands
at q `at.q - 1` and keeps to your x and z (`MoveLanterns`). Camera route: always looking +z, high and back.

### Switchback isles (`Switchback.cs`, level 3)

The way swaps between 3D stretches (straight ahead in +z, W A S D, at one q: islands reach 2 to 3 of q round it, with a step or a stone over a gap in sight beside them) and side-view
stretches (along +q at one x, z, Z/X: platforms 4.5 wide round it, gaps and steps up in the side view). Layout: 3D at q 0
(z 0..30), side at z 30 (q 0..37), 3D at q 37 (z 30..70), side at z 70 (q 37..86), 3D at q 86 to the finish (z 100).
Each hand-over is a `Levels.Checkpoint` with `ring`: a gold disc with a grass disc in it on the ground (both round in q,
so the side view shows a strip gold at each end; look `gold`, brighter once passed), reached within `ringRadius` in x, z
and q. 3D stretches have waddlers, side stretches The long ridge's walkers (`Walker.alongQ`); `Walker.qMin/qMax/zMin/zMax`
hide each stretch's enemies while you are elsewhere, so the two kinds never share a stretch. On a side stretch a step up
stands right behind every walker, no gap between: the bounce off its head carries you onto it. Moments start at a ring with
`m.play('Switchback isles', { checkpoint: n })` (the link's `play` takes `checkpoint`, `LevelManager.StartAtCheckpoint`).

### Arrows that point the way (`WayArrows.cs`, `Levels.Level.arrows`)

Cream arrows with a plum edge in the side view, in Ridge run and in the side stretches of Switchback isles. **Only in the
side view, at the owner's word: none in the 3D view.** Bounce meadow has them at its two spots along q. They hang behind
you and keep to your x and z. `LevelManager` spawns and moves them (`SpawnArrows`, `MoveArrows`). When you move a platform in
those levels, move its arrow. The shuttle and later levels have none on purpose: there, finding the way is the puzzle.

### The puzzle levels (`Puzzles.cs`)

Each teaches one more use of q (Phantom bridge, the first, was deleted at the owner's word):
Ghost doors (walls too tall and wide to pass, each open over a slice of q; low walls and gaps between them), Rising pillars (`SweptPlatform` whose y
changes with q, `drift.y` lifts you, each with a gap and two low walls on the way up), Squeeze chimney (two walls sheared in x along q: wide apart at q -6, close
enough to wall-jump between at q 6), Blind leap (ledges below, at q the cliff does not reach: only the side view shows
them; beside each ledge a higher one over a gap, starting too far on to be seen from the cliff). (The tower, 24 look-alike
steps, was deleted at the owner's word: "This level is terrible"; The spire took its place.) Looks keep one meaning: `isle`/`farisle` ground stays put,
`rune` (violet moss and violet rock, `LevelManager.LookMaterial`) is what is different at another q, hot fire (looks `flame`, `ember`)
is only ever a hazard. A piece's `sweep` (q amplitude, seconds per swing, phase) makes `LevelManager` move it along q in
game time (`levelTime`, so it stands still while paused). A `hazard`
piece (not solid) puts you back at the start when your 4D box overlaps its own (`TouchingHazard`, plain 4D bounds,
"Burnt!"). No level uses `sweep`, `hazard` or the fire looks now: The sweeper (sliding fire) was removed at the
owner's word, because its flames read as flicker. Every level has its own camera route in `CameraRoutes.cs`.

### The spire (`Spire.cs`, level 10): the climb

A vertical climb round and up a giant pillar of rock at x 0, z 0, from y 4 to 62.4. Places are given as an angle `a` (degrees, growing the way D
takes you, past 360 after once round), a distance from the middle, a height and a q. The file's own summary says what each
of the six stretches is (round steps, side climb, carrying stone, cleft, bounce caps, loose stones) and which heights a jump makes.
`Levels.Climb` (`Level.climb`) makes a level a climb, and does this:

- **Steering**: A and D go round the axis, W towards it (`PlayerController.steer`), so holding D follows the ledges. The camera looks at the axis from outside,
  a few degrees ahead (`CameraRoutes.Round`; pitch, distance and lead by height in `Climb.views`). Within 3.6 of the axis both stay as they were.
- **Falling**: `catchBelow` (5) under the last checkpoint's ground you are put back on it, and its tip is shown again. Before the first one, standing on the meadow
  (`fellTo`) after you have stood higher up (`fellFrom`) is a fall too: the foot has stretches of q where no way up begins.
- **The height line** at the right of the 3D view (`LevelManager.HeightLine`): you, the lanterns, the balloon.
- **The sky and the rock**: `_Climbed` (0 to 1) brings the night and round stars in `Sky.shader`; the look `isle@<height of the top>` has grass at any height,
  the look `spire` has none at all (`_Bare`: the summit's ground stands right on that rock), and rock turns from sandstone to slate on the way up (`_High`).

New kinds of piece, for any level: `Piece.spring` (a bounce cap: standing on it throws you that high; teal, the only teal thing;
shape round the origin, at `position`), `Piece.loose` (a loose stone: pale and sandy; shakes 1 s under you, drops, is back 2.6 s later or when you respawn).
`Checkpoint.ledge` is a lantern reached by standing on its ledge, `Tip.y/tall` a tip at one height only, `Tip.stays` one that is shown for as long as you are there (the wall kicks; it must end below the next lantern, or it talks over it),
`WayArrow.yMin/yMax/qMin/qMax/left/up` an arrow at some heights and q, or pointing left or up.
From every spot on every ledge there is something to jump in the side view, which shows 4.2 of q to each side. So a ledge is about 4 long in q, with a stone
over a gap of about 1 past both ends (`Beside`), or a raised end where such a stone would look like the way on (`RaisedEnd`). The carrying
stone turns away along q, so it has a low wall every 4. `SightAlongTheWay` (in `FlatStretches.Check`) looks from the middle and the edges of each. No tree
stands on the meadow between angle 0 and 180: it would hide the first steps.
A carrying stone (kind `carrying-stone`) both rises and goes round with q: `LevelManager.DriftAlong` keeps you with it in a jump.
A bot that climbs all of it, stretch by stretch with the real keys: `Tools/climb-bot.mjs` (run it with Squench's `film.mjs`, `BOT="2 5"` for some
stretches, `TRACE=1` to see where it was, `TAP=1` for short taps on Space). It plays on the game's own clock (the link's question `clock`, `fps`), so a busy
computer changes nothing. Run it after moving anything here, or changing how the player moves. Ledges need upright sides: a jump that
brushes a side leaning out is pushed down again.

### Decorations (level 3, the 4D garden)

`Garden.cs` lays out a lawn in beds along q (the one furthest right a terrace), with a hedge across the middle and left ones that you go round over the right one, a paved path and a showcase of 4D decorations from `Cells/Decor4.cs`: crystals,
pine and round trees, mushrooms, rocks, a gateway, a picnic table and chairs, people (one with a party hat) and a giant
you walk between, plus a few things only found further along q. Every decoration is a real 4D solid, so it shows in
both views. Two ways of making them:

- `Decor4.Loft`: rings stacked up y, given at stations along q (`Decor4.Round` spaces them so the shape is round in q,
  and can twist it); lean in x, z or q. Crystals, rocks, trunks, crowns, balls, caps.
- Built things (`Table`, `Chair`, `Arch`, `MakePerson`): a 3D object spanning a little q range, combined
  (`Mesh4.Combine`) with its flat twin: the same object drawn in q and y on the object's own x, z. The 3D view shows
  the object; standing inside it, the side view shows the twin. A person has four legs and four arms, like a plus sign.

Decorations are solid (the owner asked for it): crystals, trees, mushrooms, furniture, people, the gateway, rocks,
and in the shuttle level the crystals, trees and the lantern post. Not solid: paths, grass, flowers, tufts, shards and the moon.
**All rock is solid** (the owner asked for it: he passed through some he wanted to kick off): `Levels.Piece.Rock()` makes the roots under the islands
and the sky islands so, with a collider of exactly the drawn shape (`asDrawn`: not convex, which needs a kinematic body), so give new rock
that too. A root and its island are one wall for wall kicks and fade together (`SeeThrough.Whole`); in the side view the two sides of a gap are two walls. Every piece made by `Dusk.Decor`/`Garden.Decor` has `Levels.Piece.decoration`. A solid decoration is
split by `Mesh4.Parts` into its separate pieces, one entity each (`LevelManager.Load`), because colliders are convex:
one round a whole chair or crystal cluster would fill its gaps (the giant's legs, the gateway). Decorations
never turn see-through (`SeeThrough.Look`). The side view is
the slice at the player's exact x and z, so with solid decorations it shows a flat twin only where you can stand
inside the thing: under the giant and the gateway. A piece with a
`Levels.Piece.color` is drawn with `Assets/Resources/Shaders/Decor.shader` (one material per colour,
`LevelManager.DecorMaterial`) instead of the platforms' normal-colour look. A collider that is switched off is never
given a slice (`Shape3DRenderer.updateMesh`, cooking every step would be slow); `Entity.configurePhysics` hands a
solid piece its first one (`refreshCollider`). The link's `pick` finds things with no collider on their drawn
triangles (`SquenchThings.RayHitsMesh`). New decoration shapes go in `SlicerTests.DecorationSlicesAreClosed`.

### The shuttle's dusk look (`Levels/Dusk.cs`)

The shuttle level is styled as floating islands at sunset; the other levels keep the plain look. `Dusk.Dress` gives the
level's islands (in beds: `startBeds`, `shuttleBeds`, `farBeds`; the finish is on the far island's middle bed) a `Levels.Piece.look` and adds 4D dressing (crystals, trees and the lantern post solid, the rest not, see Decorations): a thin, flat grass carpet with a ragged edge on
each island (the same height at every q: the owner wants the side view's floor flat), a lumpy rocky root under each (deeper at some q
than others), crystals that grow and sink with q (`Decor4.Round`, or `Decor4.Grow` to peak at the level's end),
a tree, glowing flowers, a lantern riding the shuttle, and out in the sky shards that bloom in and out along q, small
sky islands that rise or sink as you move in q (`Decor4.Along` with `dy`), and a moon that waxes and wanes. **Keep all
of it inside q -10..10**, where the islands are (no `leanQ` on pieces that span the whole range).

A piece with a `look` gets `LevelManager.LookMaterial(look, color)`: `isle`/`moss`/`farisle` (Shaders/Isle: grass on
top and on a ragged lip found by height `_TopY`, so the side view shows it too; strata below; `moss` adds the
shuttle's pulsing runes), `foliage`/`bark` (Shaders/Foliage, foliage sways), `glow`/`shard`/`moon` (Shaders/Glow,
shards bob). Vertex motion in those shaders is a smooth function of world position, so every copy of a slice corner
moves alike and slices stay closed. `Levels.Level.sky = "dusk"` makes `LevelManager.ApplySky` set the skybox to
Shaders/Sky and the looks' own haze (`_HazeRange`, `_HazeColor`; not Unity's fog, whose variants the build strips);
other levels get the scene's sky back and no haze. `LevelManager.Update` sets `_PlayerQ` every frame: the sky's sun
sets as q goes from -10 to 10. Isle also paints streaky grass blades with gold tips, small white flowers on tops and cracked, sun-streaked rock; Sky adds far mountain ridges, a sun glow and cirrus streaks. Foliage rumples its normals with noise and adds leaf flecks (and bark grain where `_Sway` is 0), so the faceted trees read as painted; level 1's trees are built from several leaf clumps / three pine tiers. Glow (crystals) shares the same paint as the ground and leaves: rumpled normals, cloudy swirls, flecks, a cooler foot and sunset on far faces. Keep the three shaders' texture scale and contrast alike. Isle's grass tops are six layers of blades seen along the view ray (parallax), so they have depth; crystals (`glow`, `_Glass` 1) draw in the Transparent queue in two passes (back faces, then front) with an alpha that varies smoothly with world x/z, so each crystal is clearer or denser than its neighbour. The side view's thin grass strip uses the same six layers drawn flat (along q and up the blade), so both views match. Grass and leaves share one brush scale (about 5-6 cells per unit): keep it so. Shared shader code is in `Shaders/Dusk.cginc`. All shader time is `_Time`, which stops
while Squench pauses.

Lettering on dusk levels (`LevelManager.DuskGUI`, `Dusky`): when the current level has `sky = "dusk"`, the Levels button, the
banner and the picker are drawn as cream serif (OS Georgia) on rounded plum panels with thin gold edges (textures made in code);
other levels keep the plain IMGUI look. The pointable parts are the same rects either way.

Each `Entity` (`Assets/Resources/Scripts/Entities/Entity.cs`) has a 4D shape from a `Shape4DGenerator`
(`Assets/Resources/Scripts/Primatives/Generators/`). Its `Shape4DRenderer` keeps two 3D meshes: `shape3Rend` for
the 3D view and `shape2Rend` for the side view. In the scene, only `Player Variant` (you, a `HyperCube`) and
`Path` (a `Path4`) are active.

## How the slices are cut

`Assets/Resources/Scripts/Cells/` (its own assembly, `Fordyland.Cells`) holds all the 4D geometry:

- `Mesh4`: a solid shape as its closed boundary, tetrahedra that share vertices **by index**. `Mesh4.Builder` makes one
  from convex cells, and refuses a shape that is not closed.
- `Shapes4`: the solids (`Box`, `SweptPlatform`). The `Shape4DGenerator` components only pass their settings to it.
- Between two neighbouring q's where a shape has vertices (a band, `Mesh4.BandAt`) a slice always has the same triangles, only its corners move. So each band's
  slice is put together once and afterwards only its points are worked out (`Mesh4.BandCut`), and where nothing leans in q (`BandIsStill`: most ground) the mesh and its
  collider are left alone (`Shape4DRenderer.update3DMesh`). That is what keeps moving in q smooth: a shape changed in place needs a new `Mesh4`.
- `Slicer`: `SliceQ` cuts the 3D view's slice and `SliceXZ` the side view's. Which side of the cut each 4D vertex is
  on, and the indices of the 4D edge or triangle a slice point lies on, decide how the slice joins up. Computed
  points are never compared, rounded or looked up, so rounding can shift a point but not open a hole.
  **Keep it that way: no tolerances, no welding, no positions as dictionary keys.**

To add a shape, add its cells to `Shapes4`, a generator that returns it, and a line in `SlicerTests`. A side-view slice
with a hole in it (a 4D ring, say) is not supported yet. Colliders are convex (`ObjectRenderer.prefab`), so a
shape with a dent looks right but collides as if it were filled in.

Tests: `Assets/Tests/SlicerTests.cs`, in the editor's Test Runner (EditMode) or with no window:

```powershell
& "C:\Program Files\Unity\Hub\Editor\2019.2.0f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -runTests -testPlatform editmode -testResults Logs\tests.xml -logFile Logs\tests.log
```

## The link

- `Assets/Squench/SquenchLink.cs`: everything at run time. It does nothing unless `SQUENCH_LINK` is set. Then it
  creates itself (`RuntimeInitializeOnLoadMethod`), hides the window (Win32 `ShowWindow`, kept hidden until the
  greeting), connects after the first frame, reads on a thread, and answers once per frame at end of frame.
  - **pause**: `Time.timeScale = 0` (physics and falling stop), `AudioListener.pause`, and `PlayerController`
    is disabled, because its keys must do nothing. **If you add anything that moves, takes input or uses unscaled time, gate it in
    `SquenchLink.KeepPaused`.**
  - **picture**: `ScreenCapture.CaptureScreenshotAsTexture` at end of frame, alpha forced opaque.
  - **things / pick** (`SquenchThings`): for each view, every active `Shape4DRenderer`'s mesh for that view, as
    the box of its renderers' bounds projected through that view's camera, clipped to the near plane and the
    view. The HUD and picker (`LevelManager.Parts()`) come first, and while the picker is open nothing else. Then
    you, then the rest nearest first, then the gap, then each view's background. `pick` tries the HUD first, then casts a
    ray from the view's camera against enabled colliders on that camera's layers. Things without a working
    collider fall back to their box. Names come from `NiceName`/`KindOf`; **add a case there for a new generator
    type**. Ids: `player-3d`, `player-side`, `<kind>-<instanceId>-3d|-side`.
  - **screens**: `Level select` (the picker; `screen` opens it) and `Level complete` (the card at the end of the level you are in, with some of its gems found, held up in the air; `LevelManager.ShowComplete`). If you add another, list it in `screens`, put it
    up in `screen`, and list each of its buttons and texts as things. Resume keeps `timeScale` 0 while the picker is open.
  - **play** / **places**: `play` loads a level by its name or number (`PlayAt`), `places` lists the names in their order.
    "Play it" on finished work opens the game at the level its agent named, the check looks at one with
    `check.mjs . --at "The 4D garden"`, and film scripts use `f.play("The 4D garden")`. New levels in `Levels.all` are found by
    themselves. With `x`, `y`, `z` and `q` as well (`m.play('The spire', { x: 5.7, y: 7.6, z: 2.3, q: 1 })`) you start right at that spot.
  - **where**: for scripts that play (moments, films): `m.ask('where')` gives x, y, z, q, grounded, level, checkpoint, finished, respawns, and `waddlers`: [x, y, z, q] of each one about you that is still up; `gems`, `gemsTotal` and `gemsLeft`: [x, y, z, q, name]; `yaw`, the 3D camera's. **put** (x, y, z, q) takes you there at once with every gem and waddler back, without building the level anew.
- `Assets/Squench/Editor/SquenchBuild.cs`: `SquenchBuild.Build`, a release Windows 64-bit player in
  `SquenchBuild/`. Not a development build, so no "Development Build" mark or error console is drawn over the
  game. It sets windowed and resizable only for this build and puts the player settings back afterwards.
- `squench-build.ps1`: runs that in batch mode (`-batchmode -nographics`), passes Unity's log along, and writes
  `Logs/squench-build.log`. It takes about 1–2 minutes when little has changed.
- `squench.json`: build, files (`SquenchBuild`), run (windowed).

## Building it for Squench

Squench plays the build in this project's own `SquenchBuild/` and offers a restart when a new one is there. Windows does
not let a program's files be replaced while it runs, so `squench-build.ps1` fails while the game is open in Squench. Either
close the game there first, or leave the build to Squench: it notices changed code by itself, builds and checks it to the
side, and puts the new build here when the game is restarted.

## Side effects of building

`Library/`, `obj/`, the `.csproj`/`.sln` files and `Build/` are in version control in this project, so every
editor run, including Squench's builds, changes files in `Library/`. On its first open, Unity 2019.2 also turned
nine old binary files in `ProjectSettings/` into text (same settings), and removed the `.meta` files of the
empty folders `Assets/Resources/Scripts/Levels` and `Maps`. Opening the project in the editor does the same.




Dusk look everywhere: every level has `sky = "dusk"`; the lettering (`DuskGUI`) is on for all of them. `LevelManager.AutoLook` gives levels written before the looks (Drifting islands, the garden) the isle look for plain ground and stones, foliage/bark for trees and glow for crystals; everything else with a colour uses `Shaders/Decor`, now painted in the same hand (rumpled normals, flecks, banded light, rim, haze). Only the shuttle (`Dusk.Dress`) and Bounce meadow (`Meadow.cs`) have hand-placed dressing.

The player is drawn as a lemur (`Player/Lemur.cs` moves him, `Player/LemurModel.cs` has his shapes, made after the painting the owner picked; shader `Fordyland/Lemur`), built in code and owned by `PlayerFeel` (one `LemurRig` per view, children of each view's part). The cube's collider, size and rules are unchanged; the cube's mesh is hidden. It is drawn 5.1x the cube's height, feet on the cube's bottom. Tail whips are triggered from `PlayerFeel.Jumped/WallKick/Landed`. **Both views always show the same tail** (the owner's word): one `LemurTail` holds its swing, driven by the whole 4D speed, and both rigs draw it; only the way he faces differs per view. Poses are places for hands and feet in `LemurRig.Pose` (rest: a low lunge; run; air; whip); elbows and knees follow. The tail is one bending mesh and curls out to his right, so that it doesn't cover his back in the 3D view; next to a wall of either view it leans another way, in both (`LemurTail.KeepClear`), and he is drawn a little away from the wall (`LemurRig.StandClear`), as he is wider than the cube.

**The tail whip** (E, controller X; `PlayerController.Whipping`, 0.42 s, on the ground or in the air, changes nothing about how you move): one turn, `LemurTail.whirl`. In the 3D view
all of him spins round once; in the side view he keeps facing his way and only the tail goes round, which seen from there lashes forward and then back (the owner's words). While it lasts
`LevelManager.TailWhip` fells every waddler within `whipReach` (all round in x and z, or along q for walkers there) as the tail comes round to it (`TailPast`), and no bump counts; it flies off tumbling. No bounce from it: landing on a head
gives that. Squashed or whipped, a waddler is beaten in one place, `LevelManager.Fell`. Taught by the first waddler's tip in Bounce meadow and by the "Bumped!" message.
