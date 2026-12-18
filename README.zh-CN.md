[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文是韩文 README 的翻译。

# grc-bms-viewer

**GUNVOLT RECORDS Cychronicle (GRC)** 专用的独立资源包 BMS 查看器与导出工具。

## 主要功能
- 从 `aa\StandaloneWindows64\*.bundle` 和 `DataAddon\*\*.bundle` 解析 `JsonMusicData` / `JsonNoteCreateDataArray`（`48000 Hz`）
- 提取 `ArtWork_<ID>` 封面图（回退到 `_FULL`）和 `PCD_RHYTHM_<ID>` 音频（`.ogg`）
- 按 `#BMSEDITER_PROFILE gunvolt`（`16, 11, 12, 14, 15, 18` 通道，长按 `02`/`19`，滑动 `03`）格式生成 `.bms`

## 技术栈
- `.NET 10.0`
- `Avalonia 12.2.1`
- `AssetsTools.NET 3.0.2`
- `Fmod5Sharp 3.0.1`

## 构建与运行
```powershell
dotnet build GrcBmsViewer.csproj -c Release
dotnet run --project GrcBmsViewer.csproj -c Release
```
