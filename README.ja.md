[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> この文書は韓国語 README の翻訳です。

# grc-bms-viewer

**GUNVOLT RECORDS Cychronicle (GRC)** 専用のスタンドアロン・バンドル BMS ビューア & エクスポーターです。

## 主な機能
- `aa\StandaloneWindows64\*.bundle` および `DataAddon\*\*.bundle` から `JsonMusicData` / `JsonNoteCreateDataArray`（`48000 Hz`）を解析
- `ArtWork_<ID>` カバーアート（`_FULL` にフォールバック）と `PCD_RHYTHM_<ID>` オーディオ（`.ogg`）を抽出
- `#BMSEDITER_PROFILE gunvolt`（`16, 11, 12, 14, 15, 18` チャンネル、ホールド `02`/`19`、フリック `03`）形式で `.bms` を生成

## 技術スタック
- `.NET 10.0`
- `Avalonia 12.2.1`
- `AssetsTools.NET 3.0.2`
- `Fmod5Sharp 3.0.1`

## ビルドと実行
```powershell
dotnet build GrcBmsViewer.csproj -c Release
dotnet run --project GrcBmsViewer.csproj -c Release
```
