# grc-bms-viewer (`AGENTS.md`)

**GUNVOLT RECORDS Cychronicle (GRC, Steam App ID `2585040`, Build `13530823`, LastUpdated `2025-11-13`, `AutoUpdateBehavior=0` 미고정)** 전용 독립 번들 BMS 뷰어 & 추출기(`.NET 10.0` + `Avalonia 12.2.2` + `AssetsTools.NET 3.0.2` + `Fmod5Sharp 3.0.1`).

- `aa\StandaloneWindows64\*.bundle` 및 `DataAddon\*\*.bundle`에서 `JsonMusicData`/`JsonNoteCreateDataArray` (`48000 Hz`), `ArtWork_<ID>` 커버(`_FULL` 폴백), `PCD_RHYTHM_<ID>` 오디오(`.ogg`)를 추출한다.
- `#BMSEDITER_PROFILE gunvolt` (`16, 11, 12, 14, 15, 18` 채널, 홀드 `02`/`19`, 플릭 `03`) 규격으로 `.bms`를 생성한다.

```powershell
dotnet build "H:\source\repos\grc-bms-viewer\GrcBmsViewer.csproj" -c Release
dotnet test "H:\source\repos\grc-bms-viewer\GrcBmsViewer.Tests\GrcBmsViewer.Tests.csproj" -c Release
dotnet run --project "H:\source\repos\grc-bms-viewer\GrcBmsViewer.csproj" -c Release
```

- 단위 테스트: `GrcBmsViewer.Tests` (xUnit, 60개 케이스 — 오디오 오프셋, 음수 마디 시프트, 홀드 끝 보존, SubLane 2/3·단노트+홀드 동시 노트 보존, 파일명 정제/중복 방지/서로게이트 절단 가드, 리소스 조각/512MB 상한/오버플로 가드, UTF-8 BOM/`null`/비유한 값/초기 BPM `0` 반올림 가드).

## 동시 노트 처리 (2026-12-22)

- 같은 채널·같은 순간의 노트는 실제 채보에 있다(같은 레인의 단노트+홀드, 예: `GV1_012_HARD`). 예전에는 하나로 합쳐 버렸지만, 이제 Rust판과 같이 1/768마디 옆 빈 칸에 둔다(홀드 끝은 앞, 나머지는 뒤부터). 양옆까지 차 있을 때만 합치고 경고한다.
- 같은 시각·같은 레인의 순서는 채보에 적힌 순서를 지킨다. `List.Sort`는 같은 값의 순서를 뒤섞으므로 `OrderBy`를 쓴다.
- **전곡 비교(2026-12-22):** 닷넷판과 Rust판으로 게임의 모든 채보를 뽑아 노트 단위로 비교했다. 244개 채보의 출력이 Rust판과 완전히 같다.

## 노트를 놓는 격자 (2026-12-23)

- 노트와 BPM 변경은 한 마디 **768분할**에 반올림해 놓고, 줄 길이는 최대공약수로 줄인다(`Services/BmsEventGrid.cs`의 `BasePos`). Rust판 `fine_tick`와 같은 규칙이며, 두 판을 함께 고친다.
- 예전에는 192분할에 먼저 반올림하고 칸이 겹칠 때만 768분할을 썼다. 그래서 5·7연음처럼 격자 밖에 놓인 노트가 최대 1/384마디(BPM 120에서 5.2ms) 어긋났다. **192분할로 되돌리지 말 것.**
- 전체 244개 채보를 GRC2 파서로 다시 읽은 비교: 못 찾은 노트 3 → 0개(최대 1.04ms). 달라진 것은 `Preview_*` 연습 채보뿐이라 다시 뽑지 않아도 된다.
- 두 판 비교(2026-12-23): 244개 채보의 이벤트가 두 판에서 모두 같다.
- 테스트: `BmsEventGridPlacementTests` 포함 xUnit 60개 통과.

## 화면 모양 (2026-12-23)

- 시작 화면에 목록 안내(찾는 중·검색 결과 없음·곡 없음)와 미리보기 안내가 나온다. 안내·끌어다 놓기·단축키는 모두 `MainWindow.Guide.cs`에 있고, 곡을 읽고 내보내는 흐름(`MainWindow.axaml.cs`)은 건드리지 않는다. 뷰어 7곳이 같은 파일을 쓴다(이름공간과 목록 이름만 다름).
- 단축키: Ctrl+F 검색, Ctrl+E 폴더째 추출, Ctrl+S `.bms` 내보내기, F5 다시 스캔, 경로 칸에서 Enter.
- 스캔 중인지는 상태 문구가 `중...`으로 끝나는지로 판단한다. 문구를 바꿀 때 이 끝말을 지킨다.
- `Styles/Hwa.axaml`은 도구 31곳이 함께 쓰는 공통 모양이다(버튼·탭 크기, 카드, 순서 번호, 빈 목록 안내). **이 저장소에서만 고치지 말 것.** 이 도구에만 필요한 모양은 `App.axaml`이나 화면 파일에 둔다. 강조색과 바탕색은 `App.axaml`의 `FluentTheme.Palettes`에 있다.
- 빈 목록에는 다음에 할 일을 적는다(`StackPanel Classes="empty"`). 목록 항목 수 바인딩은 `IsVisible="{Binding !#목록이름.ItemCount}"`.
- 화면 확인은 Avalonia.Headless로 실제 앱을 창 없이 띄워 그림으로 뽑아서 했다(어두운 테마). 마우스로 직접 눌러 보는 실기는 하지 않았다.

## 곡 목록과 자켓 (2026-12-23)

- 왼쪽 목록은 리듬게임 곡 목록처럼 **맨 왼쪽에 자켓**이 온다. 자켓을 빼거나 글자만 있는 목록으로 되돌리지 말 것(사용자 요청).
- 자켓 출처: `ArtWork_<곡ID>`(상세 화면의 커버와 같음, `_FULL` 폴백 포함). 시험용·튜토리얼 채보 19개는 그림이 없다.
- 음원 출처(2026-12-24): `PCD_RHYTHM_<곡ID>`. **`_FULL`은 짧은 판과 같은 음원을 쓴다**(음원 파일이 원래 전곡 길이이고 짧은 판이 앞부분만 쓴다. 게임 코드의 `getMusicIDToString(id, isFullIsSameShort)`와 같은 뜻). 예전에는 자켓만 짧은 판에서 찾아 `_FULL` 11곡에 음원이 없었다.
- 음원이 끝난 뒤에 노트가 남은 채보가 9개 있다(GV1_004, GV3_006, GV3_010, GVA1_006, GVN_001의 일부 난이도). 게임 원본이 그런 것이므로 변환 오류로 보고 지우지 말 것.
- 제목 출처: 언어 표 `MusicNameTable`. 키 목록과 언어별 글이 서로 다른 번들에 있어 `GrcTitles`가 모아서 맞추고 한국어 → 일본어 → 영어 순으로 쓴다. `_FULL`은 표에 없어 원래 제목 뒤에 `(FULL)`을 붙인다.
- 화면에 보이는 제목·아티스트는 목록과 상세 제목에만 쓴다. BMS의 `#TITLE`과 추출 폴더 이름은 전과 같다.
- `Jackets/`와 `Styles/SongList.axaml`은 BMS 뷰어 8곳이 함께 쓰는 같은 파일이다. **한 곳만 고치지 말 것.** 게임마다 다른 것은 자켓 위치(`JacketRef`)와 제목을 정하는 부분뿐이다.
- 읽는 방식: 화면에 보이는 줄만 요청하고, 방금 보인 것부터 작업자 2개가 읽는다. 한 파일은 한 작업자만 연다. 번들은 풀지 않고 필요한 조각만 읽는다(`unpackIfPacked: false`).
- 줄인 그림(짧은 변 112px)은 `%LOCALAPPDATA%\hwa-bms-viewer\jackets\grc`에 남아 다음 실행 때 바로 나온다. 게임 파일의 크기나 수정 시각이 바뀌면 새로 읽고, 4000장을 넘으면 오래된 것부터 지운다. 폴더를 통째로 지워도 된다.
- 자켓을 읽지 못하면 ♪ 칸으로 두고 목록·변환·추출은 그대로 돌아간다.
- 확인: 실제 게임 자료로 모든 곡의 자켓을 읽어 보고, 창 없이 띄운 앱에서 목록·선택·중간으로 바로 내리기를 그림으로 확인했다.


## UI/UX·생명주기 보강 (2026-12-31)

- 검색 디바운스(`DispatcherTimer` 120ms, 빈 검색어/지우기 즉시 반영) 및 한글 NFC 정규화(`FormC`) 검색 적용.
- `ScanAsync` 진입부 `_closed` 가드, `OnBrowseClicked` 중복 클릭 방지(`_browseBusy`)·창 종료 가드, 드롭 이벤트 창 종료 가드 추가.
- `OnChartSelected` 시작 시 이전 미리보기 초기화 및 `LoadChart`/`BmsExporter.Export`를 단일 `Task.Run`으로 통합.
- `OnExportPackageClicked`의 `cover.png` 디스크 쓰기를 UI 스레드에서 분리(UI 스레드 PNG 인코딩 → `Task.Run` 파일 저장).
- `Jackets/JacketLoader.cs`: `Dispose` 후 UI 스레드 `Post` 방지 및 `ToBitmap` 예외 시 해제·행 바이트 경계 보강(`pump-it-up-rise-bms-viewer`와 동기화).
- 기존 가상화(`Grid` `*` 행 + `ListBox`)·드래그 앤 드롭·`Styles/Hwa.axaml`·파서/내보내기 핵심 로직 유지.
