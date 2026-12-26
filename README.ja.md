[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> この文書は韓国語 README の翻訳です。

# grc-bms-viewer

**GUNVOLT RECORDS Cychronicle (GRC)** 専用のスタンドアロン・バンドル BMS ビューア & エクスポーターです。

## 主な機能
- 曲リスト：ゲーム画面のように左端にジャケットを表示し、曲名で表示します。曲名・IDで検索できます。
- `aa\StandaloneWindows64\*.bundle` および `DataAddon\*\*.bundle` から `JsonMusicData` / `JsonNoteCreateDataArray`（`48000 Hz`）を解析
- `ArtWork_<ID>` カバーアート（`_FULL` にフォールバック）と `PCD_RHYTHM_<ID>` オーディオ（`.ogg`）を抽出
- `#BMSEDITER_PROFILE gunvolt`（`16, 11, 12, 14, 15, 18` チャンネル、ホールド `02`/`19`、フリック `03`）形式で `.bms` を生成

## 使い方のヒント
- ゲームフォルダーは **폴더 찾기…**（参照）で選ぶか、ウィンドウにドロップします。
- ショートカット: `Ctrl+F` 検索、`Ctrl+E` フォルダーごと抽出、`Ctrl+S` `.bms` 書き出し、`F5` 再スキャン

## BMS 出力ルール
- チャンネルとキー音コードは上記の `#BMSEDITER_PROFILE` 形式に従います。
- オーディオオフセット: 0 小節目は最初の `bpmMap` 区間の開始（`StartSample`/48000 秒）で、それより前のノートは小節単位で後ろへずらし、その分をオフセットに反映します。`#BMSEDITER_OFFSET <ms>` は `#BMSEDITER_PROFILE` の直下に `0.####` 形式で書き、0 の場合は省略します（エディタの規則: 譜面時刻 = 音声時刻 + ms/1000、±60000ms 制限）。
- 衝突処理: 同じチャンネル・同じ位置（1 小節 768 分割）に重なったイベントは上書きしません。ホールド終端を優先し、直後のホールド始点/ノートは 1/768 小節後ろへずらし、丸めで重なった別時刻のイベントは時刻順に隣の位置へ置きます。同時ノートは捨てずに 1/768 小節隣の空き位置に置きます。両隣も埋まっている場合だけ 1 つにまとめられ、ステータスバーに「N個のノートが重なってまとめられました」という警告が表示されます。
- BPM テーブル: BPM 値は出力桁（小数第 3 位）で丸めて重複なく `#BPM01〜FF` に登録し、255 種類を超えると以降の変更は出力できず警告を表示します。
- ファイル名: バンドル/アセット名の Windows 禁止文字（`<>:"/\|?*`、制御文字）は `_` に置換し、末尾のドット・空白を削除、予約名（`CON`、`PRN`、`AUX`、`NUL`、`CONIN$`、`CONOUT$`、`COM1〜9`、`LPT1〜9`）には先頭に `_` を付けます。1 回のフォルダ抽出内で同名の場合は `名前 (2).bms` のように番号を付けます。

## 既知の制限
- 連続ホールド（終端と次の始点が同時刻）では、次の始点が 1/768 小節遅れて記録されます。
- `JsonMusicData` の `Offset` / `StartSample` は意味（符号・単位）が実データで未検証のため適用していません。
- SubLane 2 と 3 は同じチャンネル `12` を使う（プロファイルに予備チャンネルなし）ため、両レーンの同時ノートは 1/768 小節ずれた 2 つのノートとして出力されます。

## 技術スタック
- `.NET 10.0`
- `Avalonia 12.2.2`
- `AssetsTools.NET 3.0.2`
- `Fmod5Sharp 3.0.1`

## ビルドと実行
```powershell
dotnet build GrcBmsViewer.csproj -c Release
dotnet test GrcBmsViewer.Tests\GrcBmsViewer.Tests.csproj -c Release
dotnet run --project GrcBmsViewer.csproj -c Release
```
