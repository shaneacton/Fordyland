# Fordyland in Squench

Fordyland is a Unity **2019.2.0f1** project (see `ProjectSettings/ProjectVersion.txt`). Build it only with that
editor (`C:\Program Files\Unity\Hub\Editor\2019.2.0f1`). A newer Unity upgrades the project for good. The editor
uses the legacy licence file `C:\ProgramData\Unity\Unity_lic.ulf` (Unity Personal, activated once by the owner).

## What the game is

You are a 4D cube. The window is split in two by the cameras of `Assets/Resources/Prefabs/Scenerenderer.prefab`
(their viewport rects are overridden in `Assets/Scenes/SampleScene.unity`):

- left, about 60%: the **3D view**, the 3D slice of the 4D world at your Q, seen from behind you (`camera3D`, layer `3D`);
- right, about 40%: the **side view**, the slice at your X and Z, with Q across and height Y up (`camera2D`, layer `2D`);
- a thin gap between them.

There is no HUD, menu or other screen. Controls (`Assets/Resources/Scripts/Player/PlayerController.cs`): W/S and
A/D move, Z/X move along the 4th dimension Q, Space jumps (only when standing on something: `isGrounded`, a ray
down in the 3D slice, or not moving up or down; it sets the vertical velocity of both slices' bodies), and the
mouse looks around. PC only, no mobile version.

Each `Entity` (`Assets/Resources/Scripts/Entities/Entity.cs`) has a 4D shape from a `Shape4DGenerator`
(`Assets/Resources/Scripts/Primatives/Generators/`). Its `Shape4DRenderer` keeps two 3D meshes: `shape3Rend` for
the 3D view and `shape2Rend` for the side view. In the scene, only `Player Variant` (you, a `HyperCube`) and
`Path` (a `Path4`) are active.

## Known state of the game (December 2026)

The face tracing in `Walks` (`getAWalkFrom`, `expandWalkCycle`) fails on some faces of the path's slices
(`DeadEndException`, "stray line"). That exception used to escape from `Entity.Start`, so the path never got its
collider and you fell through it forever. Now `Triangulator.findFaces` catches it, as its own commented-out code
had planned: it logs "could not trace a face, leaving it out" and skips that face. You now land on the path
in the 3D view. Most of the path's **side-view** slice still fails to trace, so the side view shows only you.
That is the next thing to fix in `Walks`.

## The link

- `Assets/Squench/SquenchLink.cs`: everything at run time. It does nothing unless `SQUENCH_LINK` is set. Then it
  creates itself (`RuntimeInitializeOnLoadMethod`), hides the window (Win32 `ShowWindow`, kept hidden until the
  greeting), connects after the first frame, reads on a thread, and answers once per frame at end of frame.
  - **pause**: `Time.timeScale = 0` (physics and falling stop), `AudioListener.pause`, and `PlayerController`
    (plus `Visualiser`, if one is ever placed) is disabled, because its mouse look does not use scaled time and
    its keys must do nothing. **If you add anything that moves, takes input or uses unscaled time, gate it in
    `SquenchLink.KeepPaused`.**
  - **picture**: `ScreenCapture.CaptureScreenshotAsTexture` at end of frame, alpha forced opaque.
  - **things / pick** (`SquenchThings`): for each view, every active `Shape4DRenderer`'s mesh for that view, as
    the box of its renderers' bounds projected through that view's camera, clipped to the near plane and the
    view. You come first, then the rest nearest first, then the gap, then each view's background. `pick` casts a
    ray from the view's camera against enabled colliders on that camera's layers. Things without a working
    collider fall back to their box. Names come from `NiceName`/`KindOf`; **add a case there for a new generator
    type**. Ids: `player-3d`, `player-side`, `<kind>-<instanceId>-3d|-side`.
  - **screens**: none (`[]`). If you add a menu or other screen, list it in `screens`, put it up in `screen`, and
    list each of its buttons and texts as things.
- `Assets/Squench/Editor/SquenchBuild.cs`: `SquenchBuild.Build`, a release Windows 64-bit player in
  `SquenchBuild/`. Not a development build, so no "Development Build" mark or error console is drawn over the
  game. It sets windowed and resizable only for this build and puts the player settings back afterwards. It also
  gives the player the `Fordyland_Data/Debug/Errors` folder that `DebugImage.saveTexture` writes into
  (`Application.dataPath + "/Debug/Errors"`, which is `Assets/Debug/Errors` in the editor). Without it, every
  debug write throws in a player.
- `squench-build.ps1`: runs that in batch mode (`-batchmode -nographics`), passes Unity's log along, and writes
  `Logs/squench-build.log`. It takes about 1–2 minutes when little has changed.
- `squench.json`: build, files (`SquenchBuild`), run (windowed).

## Side effects of building

`Library/`, `obj/`, the `.csproj`/`.sln` files and `Build/` are in version control in this project, so every
editor run, including Squench's builds, changes files in `Library/`. On its first open, Unity 2019.2 also turned
nine old binary files in `ProjectSettings/` into text (same settings), and removed the `.meta` files of the
empty folders `Assets/Resources/Scripts/Levels` and `Maps`. Opening the project in the editor does the same.
