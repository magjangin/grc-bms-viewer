# grc-bms-viewer (`AGENTS.md`)

**GUNVOLT RECORDS Cychronicle (GRC)** 전용 독립 번들 BMS 뷰어 & 추출기(`.NET 10.0` + `Avalonia 12.2.1` + `AssetsTools.NET 3.0.2` + `Fmod5Sharp 3.0.1`).

- `aa\StandaloneWindows64\*.bundle` 및 `DataAddon\*\*.bundle`에서 `JsonMusicData`/`JsonNoteCreateDataArray` (`48000 Hz`), `ArtWork_<ID>` 커버(`_FULL` 폴백), `PCD_RHYTHM_<ID>` 오디오(`.ogg`)를 추출한다.
- `#BMSEDITER_PROFILE gunvolt` (`16, 11, 12, 14, 15, 18` 채널, 홀드 `02`/`19`, 플릭 `03`) 규격으로 `.bms`를 생성한다.

```powershell
dotnet build "H:\source\repos\grc-bms-viewer\GrcBmsViewer.csproj" -c Release
dotnet run --project "H:\source\repos\grc-bms-viewer\GrcBmsViewer.csproj" -c Release
```
