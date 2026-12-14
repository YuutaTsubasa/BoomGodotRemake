# Boom Godot Remake

A single-screen Godot C# project for Rise of Lyric, Shattered Crystal and Fire & Ice.
This repository contains source and asset references only.

## Start the prototype

Use PowerShell 7, .NET 11 and Godot 4.8 .NET. On Windows, place
`Godot_v4.8-stable_mono_win64.zip` at the repository root or pass the path
to a Godot .NET executable with `-Godot`.

```powershell
./Start.ps1
./Start.ps1 -Editor
./Start.ps1 -Smoke
./Start.ps1 -NoMedia
```

The script prepares local assets before launching Godot. Smoke mode runs
the three menu paths headlessly with disposable save slots. NoMedia skips
conversion and shows animated landscapes in the game. All modes use dummy
audio for now. Previews loop independently, including when off screen.

Use Left/Right to choose a game, Enter to open its start screen and Enter
again to select a slot. Confirm to play. Click a panel or slot to open it
directly. Esc or right-click goes back. During play it saves to the active
slot and returns to the library. Closing the window while playing saves too.
Open the same game and slot to resume. Saves live in `user://slots`.

Each title currently leads to a shared 16:9 movement test with a different
background. Move with Left/Right and jump with Space. Progress records
horizontal position, jump height, vertical velocity and rings. Original
stages, characters and title-specific mechanics are still pending.

## Local media

Use .NET 11 and FFmpeg with MOFLEX, MobiClip, libtheora and PNG support.
Run these commands from the repository root.

```powershell
dotnet run --project Tests
dotnet run --project Pipeline
```

Place your own decrypted US 3DS images in `__ROMs__/` using the filenames in
`Assets/*.asset.json`. Missing sources are skipped. Existing outputs remain
available if you later move a source. A mismatched byte range stops the build.

Each reference describes a MOFLEX stream by byte offset, length and SHA-256.
The output filename is the reference name without `.asset.json`. The converter
seeks in seconds, scales video by an integer factor (1–4) using `lanczos` or
`neighbor`, and writes one PNG frame or a silent OGV loop. MP3 selects the
first audio stream and ignores spatial settings. The four included references
sample the two 3DS intros. Wii U disc media is not supported yet.

Only reference JSON belongs in `Assets/`. Keep ROMs, keys, temporary data
(`private/`) and converted media (`Game/Generated/`) local and out of CI.
The tests use synthetic bytes and validate the checked-in recipes without ROMs.
All C# projects consume the supplied Boom.Analyzers via Directory.Build.props.
