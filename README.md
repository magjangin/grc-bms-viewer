[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

# grc-bms-viewer

**GUNVOLT RECORDS Cychronicle (GRC)** 전용 독립 번들 BMS 뷰어 & 추출기입니다.

## 주요 기능
- `aa\StandaloneWindows64\*.bundle` 및 `DataAddon\*\*.bundle`에서 `JsonMusicData` / `JsonNoteCreateDataArray` (`48000 Hz`) 파싱
- `ArtWork_<ID>` 커버(`_FULL` 폴백) 및 `PCD_RHYTHM_<ID>` 오디오(`.ogg`) 추출
- `#BMSEDITER_PROFILE gunvolt` (`16, 11, 12, 14, 15, 18` 채널, 홀드 `02`/`19`, 플릭 `03`) 규격으로 `.bms` 생성

## 기술 스택
- `.NET 10.0`
- `Avalonia 12.2.1`
- `AssetsTools.NET 3.0.2`
- `Fmod5Sharp 3.0.1`

## 빌드 및 실행
```powershell
dotnet build GrcBmsViewer.csproj -c Release
dotnet run --project GrcBmsViewer.csproj -c Release
```
