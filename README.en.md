[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean README.

# grc-bms-viewer

A standalone bundle BMS viewer & exporter for **GUNVOLT RECORDS Cychronicle (GRC)**.

## Features
- Parses `JsonMusicData` / `JsonNoteCreateDataArray` (`48000 Hz`) from `aa\StandaloneWindows64\*.bundle` and `DataAddon\*\*.bundle`
- Extracts `ArtWork_<ID>` cover art (falls back to `_FULL`) and `PCD_RHYTHM_<ID>` audio (`.ogg`)
- Generates `.bms` in the `#BMSEDITER_PROFILE gunvolt` format (channels `16, 11, 12, 14, 15, 18`, hold `02`/`19`, flick `03`)

## Tech Stack
- `.NET 10.0`
- `Avalonia 12.2.1`
- `AssetsTools.NET 3.0.2`
- `Fmod5Sharp 3.0.1`

## Build & Run
```powershell
dotnet build GrcBmsViewer.csproj -c Release
dotnet run --project GrcBmsViewer.csproj -c Release
```
