# grc-bms-viewer (`AGENTS.md`)

**GUNVOLT RECORDS Cychronicle (GRC, Steam App ID `2585040`, Build `13530823`, LastUpdated `2025-11-13`, `AutoUpdateBehavior=0` 미고정)** 전용 독립 번들 BMS 뷰어 & 추출기(`.NET 10.0` + `Avalonia 12.2.2` + `AssetsTools.NET 3.0.2` + `Fmod5Sharp 3.0.1`).

- `aa\StandaloneWindows64\*.bundle` 및 `DataAddon\*\*.bundle`에서 `JsonMusicData`/`JsonNoteCreateDataArray` (`48000 Hz`), `ArtWork_<ID>` 커버(`_FULL` 폴백), `PCD_RHYTHM_<ID>` 오디오(`.ogg`)를 추출한다.
- `#BMSEDITER_PROFILE gunvolt` (`16, 11, 12, 14, 15, 18` 채널, 홀드 `02`/`19`, 플릭 `03`) 규격으로 `.bms`를 생성한다.

```powershell
dotnet build "H:\source\repos\grc-bms-viewer\GrcBmsViewer.csproj" -c Release
dotnet test "H:\source\repos\grc-bms-viewer\GrcBmsViewer.Tests\GrcBmsViewer.Tests.csproj" -c Release
dotnet run --project "H:\source\repos\grc-bms-viewer\GrcBmsViewer.csproj" -c Release
```

- 단위 테스트: `GrcBmsViewer.Tests` (xUnit, 33개 케이스 — 오디오 오프셋, 음수 마디 시프트, 홀드 끝 보존, SubLane 2/3·단노트+홀드 동시 노트 보존, 파일명 정제/중복 방지/서로게이트 절단 가드, 리소스 조각/512MB 상한/오버플로 가드, UTF-8 BOM/`null`/비유한 값/초기 BPM `0` 반올림 가드).

## 동시 노트 처리 (2026-12-22)

- 같은 채널·같은 순간의 노트는 실제 채보에 있다(같은 레인의 단노트+홀드, 예: `GV1_012_HARD`). 예전에는 하나로 합쳐 버렸지만, 이제 Rust판과 같이 1/768마디 옆 빈 칸에 둔다(홀드 끝은 앞, 나머지는 뒤부터). 양옆까지 차 있을 때만 합치고 경고한다.
- 같은 시각·같은 레인의 순서는 채보에 적힌 순서를 지킨다. `List.Sort`는 같은 값의 순서를 뒤섞으므로 `OrderBy`를 쓴다.
- **전곡 비교(2026-12-22):** 닷넷판과 Rust판으로 게임의 모든 채보를 뽑아 노트 단위로 비교했다. 244개 채보의 출력이 Rust판과 완전히 같다.

## 화면 모양 (2026-12-23)

- 시작 화면에 목록 안내(찾는 중·검색 결과 없음·곡 없음)와 미리보기 안내가 나온다. 안내·끌어다 놓기·단축키는 모두 `MainWindow.Guide.cs`에 있고, 곡을 읽고 내보내는 흐름(`MainWindow.axaml.cs`)은 건드리지 않는다. 뷰어 7곳이 같은 파일을 쓴다(이름공간과 목록 이름만 다름).
- 단축키: Ctrl+F 검색, Ctrl+E 폴더째 추출, Ctrl+S `.bms` 내보내기, F5 다시 스캔, 경로 칸에서 Enter.
- 스캔 중인지는 상태 문구가 `중...`으로 끝나는지로 판단한다. 문구를 바꿀 때 이 끝말을 지킨다.
- `Styles/Hwa.axaml`은 도구 31곳이 함께 쓰는 공통 모양이다(버튼·탭 크기, 카드, 순서 번호, 빈 목록 안내). **이 저장소에서만 고치지 말 것.** 이 도구에만 필요한 모양은 `App.axaml`이나 화면 파일에 둔다. 강조색과 바탕색은 `App.axaml`의 `FluentTheme.Palettes`에 있다.
- 빈 목록에는 다음에 할 일을 적는다(`StackPanel Classes="empty"`). 목록 항목 수 바인딩은 `IsVisible="{Binding !#목록이름.ItemCount}"`.
- 화면 확인은 Avalonia.Headless로 실제 앱을 창 없이 띄워 그림으로 뽑아서 했다(어두운 테마). 마우스로 직접 눌러 보는 실기는 하지 않았다.
