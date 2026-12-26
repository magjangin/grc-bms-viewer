[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文是韩文 README 的翻译。

# grc-bms-viewer

**GUNVOLT RECORDS Cychronicle (GRC)** 专用的独立资源包 BMS 查看器与导出工具。

## 主要功能
- 曲目列表：像游戏里一样在最左侧显示封面，并显示曲名；可按曲名或 ID 搜索。
- 从 `aa\StandaloneWindows64\*.bundle` 和 `DataAddon\*\*.bundle` 解析 `JsonMusicData` / `JsonNoteCreateDataArray`（`48000 Hz`）
- 提取 `ArtWork_<ID>` 封面图（回退到 `_FULL`）和 `PCD_RHYTHM_<ID>` 音频（`.ogg`）
- 按 `#BMSEDITER_PROFILE gunvolt`（`16, 11, 12, 14, 15, 18` 通道，长按 `02`/`19`，滑动 `03`）格式生成 `.bms`

## 使用提示
- 用 **폴더 찾기…**（浏览）选择游戏文件夹，或直接把文件夹拖到窗口上。
- 快捷键：`Ctrl+F` 搜索，`Ctrl+E` 整个文件夹导出，`Ctrl+S` 导出 `.bms`，`F5` 重新扫描

## BMS 输出规则
- 通道和键音代码遵循上述 `#BMSEDITER_PROFILE` 格式。
- 音频偏移: 第 0 小节为第一个 `bpmMap` 区间的开始（`StartSample`/48000 秒），更早的音符按整小节后移，并相应计入偏移。`#BMSEDITER_OFFSET <ms>` 以 `0.####` 格式写在 `#BMSEDITER_PROFILE` 正下方，为 0 时省略（编辑器规则: 谱面时间 = 音频时间 + ms/1000，限制 ±60000ms）。
- 冲突处理: 落在同一通道同一位置（每小节 768 分）的事件不会被覆盖。长按结尾优先，紧随其后的长按开头/音符后移 1/768 小节；因取整而重叠的不同时刻按时间顺序放到相邻位置。同时音符不会丢弃，而是放到相邻 1/768 小节的空位。只有相邻位置也被占用时才会合并，状态栏显示“N 个音符重叠已合并”警告。
- BPM 表: BPM 值按输出精度（小数点后 3 位）取整后不重复地登记到 `#BPM01~FF`，超过 255 种时之后的变化无法输出并显示警告。
- 文件名: 资源包/资源名中的 Windows 非法字符（`<>:"/\|?*`、控制字符）替换为 `_`，去除末尾的点和空格，保留名（`CON`、`PRN`、`AUX`、`NUL`、`CONIN$`、`CONOUT$`、`COM1~9`、`LPT1~9`）前加 `_`；同一次文件夹导出中重名的文件保存为 `名称 (2).bms`。

## 已知限制
- 连续长按（结尾与下一个开头同一时刻）中，下一个开头会延后 1/768 小节记录。
- `JsonMusicData` 的 `Offset` / `StartSample` 字段含义（符号、单位）尚未用实际数据验证，因此未应用。
- SubLane 2 和 3 共用通道 `12`（配置中没有备用通道），两条轨道的同时音符会输出为相差 1/768 小节的两个音符。

## 技术栈
- `.NET 10.0`
- `Avalonia 12.2.2`
- `AssetsTools.NET 3.0.2`
- `Fmod5Sharp 3.0.1`

## 构建与运行
```powershell
dotnet build GrcBmsViewer.csproj -c Release
dotnet test GrcBmsViewer.Tests\GrcBmsViewer.Tests.csproj -c Release
dotnet run --project GrcBmsViewer.csproj -c Release
```
