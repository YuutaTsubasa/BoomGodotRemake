# Boom Godot Remake

A single-screen Godot C# project for Rise of Lyric, Shattered Crystal and Fire & Ice.
This repository contains source and asset references only.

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
