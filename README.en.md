[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean README.

# grc-bms-viewer

A standalone bundle BMS viewer & exporter for **GUNVOLT RECORDS Cychronicle (GRC)**.

## Features
- Song list: jackets on the left like the in-game list, with song titles; search by title or ID
- Parses `JsonMusicData` / `JsonNoteCreateDataArray` (`48000 Hz`) from `aa\StandaloneWindows64\*.bundle` and `DataAddon\*\*.bundle`
- Extracts `ArtWork_<ID>` cover art (falls back to `_FULL`) and `PCD_RHYTHM_<ID>` audio (`.ogg`)
- Generates `.bms` in the `#BMSEDITER_PROFILE gunvolt` format (channels `16, 11, 12, 14, 15, 18`, hold `02`/`19`, flick `03`)

## Tips
- Pick the game folder with **폴더 찾기…** (Browse) or drop it onto the window.
- Shortcuts: `Ctrl+F` search, `Ctrl+E` extract to a folder, `Ctrl+S` export `.bms`, `F5` rescan

## BMS Output Rules
- Channels and keysound codes follow the `#BMSEDITER_PROFILE` format above.
- Audio offset: measure 0 is the start of the first `bpmMap` section (`StartSample`/48000 s); earlier notes are shifted by whole measures and the offset accounts for it. `#BMSEDITER_OFFSET <ms>` is written right below `#BMSEDITER_PROFILE` in `0.####` format and omitted when 0 (editor rule: chart time = audio time + ms/1000, limited to ±60000 ms).
- Collisions: events that land on the same channel and slot (768 per measure) are never overwritten. A hold end wins and the following hold start/note is moved 1/768 measure later; distinct times that round to the same slot go to neighboring slots in time order. Simultaneous notes are kept by moving one to a free slot 1/768 measure away. Only when the neighboring slots are also taken are they merged, and the status bar shows a "N notes overlapped and were merged" warning.
- BPM table: BPM values are rounded to the printed precision (3 decimals) and registered once in `#BPM01-FF`; beyond 255 distinct values the remaining changes cannot be written and a warning is shown.
- File names: Windows-invalid characters in bundle/asset names (`<>:"/\|?*`, control characters) become `_`, trailing dots/spaces are removed, reserved names (`CON`, `PRN`, `AUX`, `NUL`, `CONIN$`, `CONOUT$`, `COM1-9`, `LPT1-9`) get a `_` prefix, and duplicates within one folder export become `name (2).bms`.

## Known Limitations
- In chained holds (end and next start at the same instant) the next start is written 1/768 measure late.
- The `Offset` / `StartSample` fields of `JsonMusicData` are not applied because their meaning (sign/unit) is not verified against real data.
- SubLanes 2 and 3 share channel `12` (the profile has no spare channel), so simultaneous notes on both are written as two notes 1/768 measure apart.

## Tech Stack
- `.NET 10.0`
- `Avalonia 12.2.2`
- `AssetsTools.NET 3.0.2`
- `Fmod5Sharp 3.0.1`

## Build & Run
```powershell
dotnet build GrcBmsViewer.csproj -c Release
dotnet test GrcBmsViewer.Tests\GrcBmsViewer.Tests.csproj -c Release
dotnet run --project GrcBmsViewer.csproj -c Release
```
