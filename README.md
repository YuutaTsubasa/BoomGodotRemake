# Boom Godot Remake

A single-screen Godot C# project for Rise of Lyric, Shattered Crystal and Fire & Ice.
This repository contains source and asset references only.

## Start the prototype

Use Windows PowerShell 5.1 or PowerShell 7 with .NET 11 and Godot 4.8 .NET.
On Windows, place
`Godot_v4.8-stable_mono_win64.zip` at the repository root or pass the path
to a Godot .NET executable with `-Godot`.

```powershell
./Start.ps1
./Start.ps1 -Editor
./Start.ps1 -Smoke
./Start.ps1 -NoMedia
./Start.ps1 -Mute
```

The launcher downloads Barlow Semi Condensed in SemiBold, ExtraBold and
ExtraBold Italic from a pinned Google Fonts revision, including the SIL Open
Font License. It verifies each SHA-256 in `Assets/Fonts/` before use.
Without a network connection the launcher can use installed fonts.

The script prepares local assets before launching Godot. Smoke mode runs
the three menu paths headlessly with disposable save slots. NoMedia skips
conversion and shows animated landscapes without game audio. Use `-Mute`
to run with dummy audio. Smoke mode always uses this driver.

All three previews keep moving while you browse the library. Only the
highlighted title's music plays. It continues through the start and file
screens and stops when you leave the menu. The control bar disappears
during movies. Enter or a click still skips them, and Esc still saves and exits.

Use Left/Right to choose a game, Enter to open its start screen and Enter
again to select a slot. Confirm to start or resume. Click a panel or slot to open it
directly. Esc or right-click goes back. During play it saves to the active
slot and returns to the library. Closing the window while playing saves too.
Open the same game and slot to resume. Saves live in `user://slots`.
Esc at the library exits the game. On the file screen, Y requests deletion
of the selected save. Confirm with Enter or cancel with Esc. Each slot
retains its last deleted snapshot as a local `.deleted` backup.

## In-game display

The upper left uses upright ExtraBold for elapsed time, held rings and other stats.
Shattered Crystal also counts collected shards. Fire & Ice shows broken crates
and the active element. Totals come from objects on the playable route.

The upper-right minimap follows the blue player arrow. Gold dots are
rings, white flags are checkpoints and the gold flag is the goal.
Purple diamonds mark shards and orange diamonds mark crates. Collected
items disappear from the map. The handheld games show a side view.
Rise of Lyric uses an overhead view with the road ahead pointing up.

## First stages

Shattered Crystal (SC) starts in Coast/Beach01 (SC-1). The teleporter
ends the current route. You can also turn left at spawn and jump onto
the platform with four rings. Ring collection uses the level's pickup
bounds. New ring entries follow the old save indices.
On the main plane, footsteps follow the collision segments and walking
stops at vertical faces. Jump to reach the first stone platform. Holding
Shift against a wall assists the climb with an upward launch. Crumbling
platforms support the player but stay in place. The side camera holds its height on
ordinary jumps and follows longer climbs and drops within a vertical window.
It updates at the physics rate and interpolates the player and camera together.
Brief direction changes keep the view ahead steady. Some pots
and foliage sit behind the walking lane to keep the feet visible.

On the main plane, anchors pulse and fans rotate. Their motion follows
the gameplay clock and resumes with the save. They are visual details
only and do not add grapple or lift mechanics. See the optional device
models below to replace the procedural parts.

New saves retain the player's vertical position, including mid-jump.
Older saves use the nearest surface to the former guided route. The
guide also preserves the map overview and collectible indices.

Fire & Ice follows Kodiak01 Zone A to the crater. It still uses a guided
2.5D path with smoothed ledges. Alternate planes and the Zone B challenge
are outside this run. Scenery can obscure the character on some bends.

Use Left/Right to run, Space to jump or double jump, and hold Shift to
dash through enemies, boxes and crystals. In Fire & Ice press X to
melt ice or freeze mist when prompted. Gamepad A jumps, X dashes and
Y toggles elements. Spikes consume rings or send you back to the last
post. SC crystal boxes are moved onto the main path. Enemy encounters
use simplified contact rules.

SC uses its own character model, skin, eye texture and animation clips.
Movement selects idle, run, sprint, jump, double jump, fall and three
landing variants. Landing plays once and can be interrupted by player input.
Physics and save data remain independent of the displayed pose. Other games
and installations missing the SC character GLB use the existing Wii U model
with its eye shader, or a blue ball if that model is absent as well.

Rise of Lyric uses a third-person chase camera. Hold Up to advance,
Down to reverse and Left/Right to steer. Shift dashes through guards.
Space jumps and a second press double jumps. The two opening roads use
the original curve handles, boost locations and mid-run film triggers.
The remainder of Lyric's Tomb connects ordered savepoints and acceleration
rings to the level exit with an assisted bridge. Steer toward bonus ring
chains and jump, dodge or dash past guards. This adaptation omits free
exploration, party switching, full combat encounters and puzzle scripting.
The camera cuts away nearby scenery. Some turns and transitions still
show gaps or overlapping geometry. DDS materials use the top mip level.
The first visit builds a local Godot model cache and can pause briefly.

The stage reader falls back to a short practice course without stage data.
-NoMedia uses isolated saves
in `user://practice`. Existing v1 test-track files are backed up as .v1 on
read and start at the intro. v2 saves include phase, checkpoint, motion,
element, collected objects, timer, best time and clear status. Use --trial
when running Godot directly to test with disposable slots.

Smoke tests use the same movement reducer as live play and verify the
clear marker after reopening each slot. Import-dependent MSTest cases
are skipped when the corresponding local stage is missing.

A new file starts the opening movie and enters the first stage directly.
Press Enter to skip a film. Missing intro or mid-stage footage is skipped
automatically. Leaving during a movie restarts the same clip on resume.
The map becomes available after the results screen for replay.

## Optional SC device models

Each `Assets/Devices/*.asset.json` maps a Beach01 archive path and geometry
name to a local static glTF 2.0 model. The pipeline treats `source` as a
directory relative to `private/devices/`, dropping the leading slash.
The directory name includes the archive suffix. Place your models in
`private/devices/Levels/Coast/Beach01/All_Combined.asan.cooked/`.

| Local model | GLB node | Output | Motion |
| --- | --- | --- | --- |
| `STATIC_BungeeAnchor.glb` | `Pulse` | `Anchor.glb` | Pulses around the local origin |
| `STATIC_TailsFanA.glb` | `Rotor` | `Fan.glb` | Spins around local +Z |

The scene origin stays at the existing level marker. Use Y up and face
the camera along +Z. Keep the stationary housing outside the moving node.
Each moving node must appear once in the active scene. To bind another
name, change `motionNode` in the matching recipe.

Use one embedded geometry buffer. Images can be embedded or loaded from
PNG files next to the GLB. The `textures` map translates image names in
the GLB to texture identifiers. For example, a fan referencing `main.png`
uses `TailsFanAMain1_C.png` next to the model. The `.tga` suffix in the
recipe identifies the original texture. Supply a PNG with the same stem.
Unmapped PNG names are read as written. Only referenced images are needed.
External image names must be local filenames without subdirectories or URLs.

If a named model is absent, the pipeline also checks `private/devices/Anchor.glb`
or `private/devices/Fan.glb` with the original PNG filenames. If the selected
model lacks a linked PNG, only that device returns to the procedural model.

`Prepare-Stages.ps1` extracts the device geometry and textures from the local
Shattered Crystal ROM into `private/devices/Levels/Coast/Beach01/All_Combined.asan.cooked/`
and runs `dotnet run --project Pipeline -- --devices` to pack them into
`Game/Generated/Stages/Devices/`. `Start.ps1` runs both steps before Godot
starts. To repack local overrides without re-extracting from the ROM, run
`dotnet run --project Pipeline -- --devices`. The output under
`Game/Generated/Stages/Devices/` is disposable. Missing inputs clear the
affected cached output. Only the JSON references belong in Git.

## Stage conversion

On the first media build, Prepare-Stages.ps1 downloads a pinned, SHA-256
checked [AssetLinks source archive](https://github.com/YuutaTsubasa/BoomTrilogyRemake/tree/0fa163acf285b5c6aa0953dbce94a1befc1ad2a2)
and builds the converter under .tools. This requires tar and network
access. Entries in Assets/Stages name a title, a link in that revision or
an internal cartridge path, the conversion command and the local output.
The image filename comes from the matching title's video reference.
The converter runs locally. Only recipes go in Git. Use -NoMedia to skip
both download and conversion.

## Local media

Use .NET 11 and FFmpeg with MOFLEX, MobiClip, libtheora and PNG support.
Run these commands from the repository root.

```powershell
dotnet run --project Tests
./Tests/StageExport.Tests.ps1
dotnet run --project Pipeline
./Prepare-Stages.ps1
```

The SC hero recipe selects the player geometry, two diffuse maps and nine
animation clips in the Beach01 archive. During stage preparation the importer
resolves each submesh's local joint palette, reconstructs the bind frames from
the stored X and Z axes, and exports a skinned GLB with embedded PNGs. The
intermediate archive and texture recipes stay under `private/stages`. Run
`dotnet run --project Tests` after stage preparation to exercise the local rig
checks. Without the archive those checks are skipped.

Place your own decrypted US 3DS images in `__ROMs__/` using the filenames in
`Assets/*.asset.json`. Missing sources are skipped. Existing outputs remain
available if you later move a source. A mismatched byte range stops the build.
When the source is present it is verified on every run. The pipeline skips
transcoding if the recipe and output both match a local digest in `private/`.
Delete the corresponding `.digest` file to force a fresh conversion.

Each 3DS video reference describes a MOFLEX stream by byte offset, length and SHA-256.
The output filename is the reference name without `.asset.json`. The converter
seeks in seconds, scales video by an integer factor (1–4) using `lanczos` or
`neighbor`, and writes one PNG frame or a silent OGV clip. MP3 selects the
first audio stream and ignores spatial settings. The 3DS references include
short previews and the full opening movies.

### Rise of Lyric

For the US Wii U image, place the WUX and its matching `.disckey` with the
same base name in `__ROMs__/`, along with your own `wiiu-common.key`.
Both key files are 16 bytes. Keep them local. For Bink 2 video, put
`ffmpeg.exe` from [mobipeg v4.7 for Windows x64](https://github.com/quatric/mobipeg/releases/tag/v4.7)
in `.tools/mobipeg/`. The ZIP SHA-256 is
`54c432fae980c6ad58efb8ce642a9d1cafd5837e60b7bf49d2fc9a7e40ca674f`.
Use the normal FFmpeg on PATH for TGA and MOFLEX.

The WUX references select two sections of the title background movie,
TV boot art, logo parts, save cards and the intro, chase, encounter and
exit films for the first stage. Sector numbers refer to the logical disc, and byte offsets refer to
the cluster payload excluding hash headers. The reader supports the
specified edition's sector-aligned ticket and hashed content layout only.
It checks the requested payload against the reference SHA-256 before
conversion. See [Cemu's FST implementation](https://github.com/cemu-project/Cemu/blob/main/src/Cafe/Filesystem/FST/FST.cpp)
for background on disc partition layout.

### Handheld title scenes

The library and Press Start screens share a live Godot camera per 3DS game.
The six Shattered Crystal shots fly over Seaside, and the four Fire & Ice
shots tour Kodiak Island. Godot renders the title and subtitle meshes on a
separate transparent layer so they fit both a narrow panel and the full screen.
If a local scene is missing, the menu falls back to the short preview clip.

The `title-island`, `title-camera` and `title-overlay` recipes under
`Assets/Stages/` select the local scene archives, ordered animation names and
menu objects. `Prepare-Stages.ps1` produces two GLBs and one camera track
file per game under `Game/Generated/Stages/`. Fire & Ice also uses its
frontend dragon ring and glow meshes on the file screen. A Godot shader
animates the blizzard and fire textures around them.

### Menu music and sound effects

`Prepare-Stages.ps1` builds audio from each available local image using
`Assets/Audio/` and the same pinned AssetLinks tools as the stage importer.
The title references select the Wii U title theme and the two handheld
title music events. The sound importer reads named samples from handheld
FSB banks and decodes the first embedded wave of each selected Wii U
cue with FFmpeg. Generated WAV files stay in `Game/Generated/Stages/Audio/`.
Missing clips are silent. Menu music loops while menu and action effects
play once, including jumps, dashes, pickups, damage and element changes.
Movie and preview files remain silent.

### Menu textures

An optional `crop` selects a PNG region in a 512×256 RGBA8 CTPK texture
on 3DS or a 1024×1024 BGRA8 compressed DDS atlas on Wii U. Coordinates
use pixels from the upper left. The clockwise rotation runs after cropping
and before scaling. All atlas inputs use the same slice hash checks as video.

Only reference JSON belongs in `Assets/`. Keep ROMs, keys, temporary data
(`private/`) and converted media (`Game/Generated/`) local and out of CI.
Unit tests use synthetic bytes. Integration tests use local conversions when available.

### Numeric constants

`Directory.Build.props` applies Boom.Analyzers to Core, Game, Pipeline and Tests.
Name a constant for the value it controls. For example, `DOUBLE_JUMP_VELOCITY`
and `DAMAGE_KNOCKBACK_VELOCITY` can be tuned independently even when equal.

- `YTS0001` requires names for gameplay values and format details. Ordinary
  integer expressions can use `items[0]`, `items[^1]`, `index + 1`, `index - 1`,
  comparisons and patterns against zero, and zero as a parameter default.
  The first positional argument to `Enumerable.Range` can be `0` or `1`.
- `YTS0024` rejects names that only spell out a number, such as `ZERO`,
  `NEGATIVE_ONE` or `FORTY_TWO`, on built-in numeric `const` fields, local
  constants and `static readonly` fields. Names like `PLAYER_ONE` are valid.
  Reviewers still check that each name explains the value's purpose.

Run `dotnet run --project Tests` to exercise the rules against C# snippets.
