using System.Runtime.InteropServices;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Hwa.Jackets;
using RhythmBmsViewer.Core.Models;
using RhythmBmsViewer.Core.Services;

namespace RhythmBmsViewer;

public partial class MainWindow : Window
{
    private sealed record CachedSongItem(SongEntry Song, SongRow Row, string SearchKey);

    private List<CachedSongItem> _allSongs = [];
    private List<SongEntry> _filteredSongs = [];
    private List<ChartSlot> _currentSlots = [];
    private SongEntry? _currentSong;
    private ParsedChart? _currentChart;
    private WriteableBitmap? _currentCoverBitmap;
    private WriteableBitmap? _exportingCoverBitmap;
    private string _currentBms = string.Empty;
    private string _currentWarning = string.Empty;
    private readonly GameKind? _fixedGame;
    private bool _suppressGameChanged = true;
    // 늦게 끝난 이전 로드 결과가 현재 선택을 덮어쓰지 않도록 요청 세대 번호로 구분
    private int _scanGeneration;
    private int _songLoadGeneration;
    private int _chartLoadGeneration;
    private static readonly System.Text.UTF8Encoding Utf8NoBom = new(false);
    private bool _exportBusy;
    private bool _closed;
    private readonly DispatcherTimer _searchTimer;

    public MainWindow() : this(null)
    {
    }

    public MainWindow(GameKind? fixedGame)
    {
        _fixedGame = fixedGame;
        InitializeComponent();
        _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _searchTimer.Tick += (_, _) =>
        {
            _searchTimer.Stop();
            if (!_closed) ApplyFilter();
        };
        var jackets = new JacketLoader("grc"); // 곡 목록의 자켓을 읽는다.
        Closed += (_, _) => jackets.Dispose();
        InitGuide();
        if (fixedGame is { } g)
        {
            GameCombo.IsVisible = false;
            GameCombo.SelectedIndex = g switch
            {
                GameKind.Startrail => 1,
                GameKind.Grc => 2,
                _ => 0
            };
            Title = g switch
            {
                GameKind.Stargazer => "Sixtar Gate: STARGAZER BMS Viewer",
                GameKind.Startrail => "Sixtar Gate: STARTRAIL BMS Viewer",
                GameKind.Grc => "GUNVOLT RECORDS Cychronicle BMS Viewer",
                _ => Title
            };
        }
        else
        {
            GameCombo.SelectedIndex = 0;
        }
        _suppressGameChanged = false;
        ApplyGameDefaultPath();
        _ = ScanAsync();
    }

    private GameKind SelectedGame => _fixedGame ?? GameCombo.SelectedIndex switch
    {
        1 => GameKind.Startrail,
        2 => GameKind.Grc,
        _ => GameKind.Stargazer
    };

    private void ApplyGameDefaultPath()
    {
        PathBox.Text = GameBundleScanner.GetDefaultGamePath(SelectedGame);
        CoverBorder.Width = SelectedGame == GameKind.Startrail ? 256 : 144;
    }

    private void OnGameChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressGameChanged || _closed) return;
        ApplyGameDefaultPath();
        _ = ScanAsync();
    }

    private void OnScanClicked(object? sender, RoutedEventArgs e) => _ = ScanAsync();

    private async Task ScanAsync()
    {
        if (_closed) return;
        _searchTimer.Stop();
        var game = SelectedGame;
        var root = PathBox.Text ?? string.Empty;
        int scanGeneration = ++_scanGeneration;
        StatusText.Text = "스캔 중...";
        _songLoadGeneration++;
        _chartLoadGeneration++;
        SongList.ItemsSource = null;
        ChartCombo.ItemsSource = null;
        _currentSong = null;
        _currentChart = null;
        _currentSlots = [];
        _currentBms = string.Empty;
        _currentWarning = string.Empty;
        ReplaceCoverBitmap(null);
        NoCoverText.IsVisible = true;
        SongTitleText.Text = "곡을 선택하세요";
        ChartInfoText.Text = "곡과 차트를 선택하면 커버와 BMS가 표시됩니다.";
        BmsPreviewBox.Text = string.Empty;
        RawPreviewBox.Text = string.Empty;
        UpdateExportButtons();

        try
        {
            var songs = await Task.Run(() => GameBundleScanner.ScanSongs(game, root));
            if (_closed || scanGeneration != _scanGeneration) return;
            _allSongs = songs.Select(s => new CachedSongItem(
                s,
                ToRow(s),
                BuildSearchKey(s.Title, s.GameTitle, s.Artist))).ToList();
            ApplyFilter();
            StatusText.Text = $"{_allSongs.Count}곡 발견";
        }
        catch (Exception ex)
        {
            if (!_closed && scanGeneration == _scanGeneration)
                StatusText.Text = $"스캔 실패: {ex.Message}";
        }
    }

    private void OnSearchChanged(object? sender, TextChangedEventArgs e)
    {
        if (_closed) return;
        if (string.IsNullOrWhiteSpace(SearchBox.Text))
        {
            _searchTimer.Stop();
            ApplyFilter();
        }
        else
        {
            _searchTimer.Stop();
            _searchTimer.Start();
        }
    }

    private void ApplyFilter()
    {
        string q = NormalizeSearchKey(SearchBox.Text);
        var matched = string.IsNullOrEmpty(q)
            ? _allSongs
            : _allSongs.Where(item => item.SearchKey.Contains(q, StringComparison.Ordinal)).ToList();
        _filteredSongs = matched.Select(item => item.Song).ToList();
        SongList.ItemsSource = matched.Select(item => item.Row).ToList();
    }

    private static string NormalizeSearchKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        string trimmed = value.Trim();
        string nfc = trimmed.IsNormalized(NormalizationForm.FormC) ? trimmed : trimmed.Normalize(NormalizationForm.FormC);
        return nfc.ToLowerInvariant();
    }

    private static string BuildSearchKey(params string?[] fields) =>
        string.Join('\n', fields.Where(f => !string.IsNullOrEmpty(f)).Select(f =>
            (f!.IsNormalized(NormalizationForm.FormC) ? f : f.Normalize(NormalizationForm.FormC)).ToLowerInvariant()));

    private static SongRow ToRow(SongEntry song)
    {
        var info = new List<string>();
        if (!string.IsNullOrWhiteSpace(song.Level)) info.Add($"Lv {song.Level}");
        else if (song.Charts.Count > 0) info.Add($"채보 {song.Charts.Count}개");
        if (song.ListTitle != song.Id) info.Add(song.Id);
        return new SongRow(song.ListTitle, song.Artist, string.Join("  ·  ", info), song.Jacket);
    }

    private async void OnSongSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_closed) return;
        int idx = SongList.SelectedIndex;
        if (idx < 0 || idx >= _filteredSongs.Count) return;

        var song = _filteredSongs[idx];
        int generation = ++_songLoadGeneration;
        _chartLoadGeneration++;
        _currentSong = song;
        _currentChart = null;
        _currentBms = string.Empty;
        _currentWarning = string.Empty;
        _currentSlots = [];
        ReplaceCoverBitmap(null);
        SongTitleText.Text = string.IsNullOrWhiteSpace(song.Artist) ? song.ListTitle : $"{song.ListTitle} - {song.Artist}";
        ChartInfoText.Text = "차트를 불러오는 중...";
        BmsPreviewBox.Text = string.Empty;
        RawPreviewBox.Text = string.Empty;
        ChartCombo.ItemsSource = null;
        NoCoverText.IsVisible = true;
        UpdateExportButtons();

        try
        {
            var coverTask = Task.Run(() => GameBundleScanner.LoadCoverBgra(song));
            var slotsTask = Task.Run(() => GameBundleScanner.LoadChartSlots(song));
            await Task.WhenAll(coverTask, slotsTask);
            if (_closed || generation != _songLoadGeneration) return; // 그 사이 다른 곡이 선택되거나 창이 닫힘

            var cover = coverTask.Result;
            if (cover is { } c)
            {
                var wb = new WriteableBitmap(
                    new PixelSize(c.Width, c.Height),
                    new Vector(96, 96),
                    PixelFormat.Bgra8888,
                    AlphaFormat.Unpremul);
                try
                {
                    using (var fb = wb.Lock())
                    {
                        int srcStride = c.Width * 4;
                        if (fb.RowBytes == srcStride)
                        {
                            Marshal.Copy(c.Bgra, 0, fb.Address, Math.Min(c.Bgra.Length, fb.RowBytes * c.Height));
                        }
                        else
                        {
                            int copyBytes = Math.Min(srcStride, fb.RowBytes);
                            for (int y = 0; y < c.Height; y++)
                            {
                                int srcOffset = y * srcStride;
                                if (srcOffset + copyBytes > c.Bgra.Length) break;
                                Marshal.Copy(c.Bgra, srcOffset, fb.Address + y * fb.RowBytes, copyBytes);
                            }
                        }
                    }
                }
                catch
                {
                    wb.Dispose();
                    throw;
                }
                ReplaceCoverBitmap(wb);
                NoCoverText.IsVisible = false;
            }

            _currentSlots = slotsTask.Result.ToList();
            ChartCombo.ItemsSource = _currentSlots.Select(c2 => c2.Name).ToList();
            if (_currentSlots.Count > 0)
                ChartCombo.SelectedIndex = 0;
            else
                ChartInfoText.Text = "표시할 차트가 없습니다.";
        }
        catch (Exception ex)
        {
            if (!_closed && generation == _songLoadGeneration)
                StatusText.Text = $"로드 실패: {ex.Message}";
        }
    }

    private async void OnChartSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_closed) return;
        var song = _currentSong;
        int chartIdx = ChartCombo.SelectedIndex;
        if (song == null || chartIdx < 0 || chartIdx >= _currentSlots.Count) return;

        var slot = _currentSlots[chartIdx];
        int generation = ++_chartLoadGeneration;
        _currentChart = null;
        _currentBms = string.Empty;
        _currentWarning = string.Empty;
        ChartInfoText.Text = "차트를 불러오는 중...";
        BmsPreviewBox.Text = string.Empty;
        RawPreviewBox.Text = string.Empty;
        UpdateExportButtons();
        StatusText.Text = $"{song.Title} / {slot.Name} 읽는 중...";

        try
        {
            var (chart, export) = await Task.Run(() =>
            {
                var loaded = GameBundleScanner.LoadChart(song, slot);
                return (loaded, BmsExporter.Export(loaded, song.Title));
            });
            if (_closed || generation != _chartLoadGeneration) return; // 그 사이 다른 곡/차트가 선택되거나 창이 닫힘
            string bms = export.Text;
            _currentChart = chart;
            _currentBms = bms;
            _currentWarning = export.WarningText;

            ChartInfoText.Text =
                $"BPM {chart.InitialBpm:0.##}  |  노트 {chart.Notes.Count} (탭 {chart.TapCount}, 롱 {chart.HoldCount})  |  길이 {chart.DurationSec:0.0}초  |  레인 {chart.LaneNames.Count}";
            BmsPreviewBox.Text = bms;
            RawPreviewBox.Text = chart.RawPreviewText;
            UpdateExportButtons();
            StatusText.Text = WithWarning("로드 완료", _currentWarning);
        }
        catch (Exception ex)
        {
            if (!_closed && generation == _chartLoadGeneration)
                StatusText.Text = $"차트 파싱 실패: {ex.Message}";
        }
    }

    private async void OnExportBmsClicked(object? sender, RoutedEventArgs e)
    {
        if (_currentChart == null || string.IsNullOrEmpty(_currentBms) || _exportBusy) return;
        var chart = _currentChart;
        string bms = _currentBms;
        string warning = _currentWarning;
        BeginExport();
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "BMS 파일 저장",
                SuggestedFileName = FileNameSanitizer.Sanitize($"{chart.SongId}_{chart.ChartName}", "chart") + ".bms",
                DefaultExtension = "bms",
            });
            if (file == null || _closed) return;
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek)
                stream.SetLength(0);
            await using var writer = new StreamWriter(stream, Utf8NoBom);
            await writer.WriteAsync(bms);
            if (!_closed)
                StatusText.Text = WithWarning($"저장됨: {file.Name}", warning);
        }
        catch (Exception ex)
        {
            if (!_closed)
                StatusText.Text = $"저장 실패: {ex.Message}";
        }
        finally
        {
            EndExport();
        }
    }

    private async void OnCopyBmsClicked(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_currentBms) || Clipboard == null || _exportBusy) return;
        string bms = _currentBms;
        BeginExport();
        try
        {
            await Clipboard.SetTextAsync(bms);
            if (!_closed)
                StatusText.Text = "BMS 텍스트를 클립보드에 복사했습니다.";
        }
        catch (Exception ex)
        {
            if (!_closed)
                StatusText.Text = $"복사 실패: {ex.Message}";
        }
        finally
        {
            EndExport();
        }
    }

    private async void OnExportPackageClicked(object? sender, RoutedEventArgs e)
    {
        if (_currentSong == null || _currentSlots.Count == 0 || _exportBusy) return;

        var song = _currentSong;
        var slots = _currentSlots.ToList();
        var coverBmp = _currentCoverBitmap;
        _exportingCoverBitmap = coverBmp;
        BeginExport();
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "추출할 상위 폴더 선택",
                AllowMultiple = false
            });
            if (folders.Count == 0 || _closed) return;
            string? parentDir = folders[0].TryGetLocalPath();
            if (string.IsNullOrEmpty(parentDir)) return;

            StatusText.Text = $"{song.Title} 추출 중 (ogg + 커버 + BMS)...";

            string outDir = Path.Combine(parentDir, FileNameSanitizer.Sanitize(song.Id, "song"));

            int bmsSaved = 0;
            int mergedNotes = 0;
            var warnings = new List<string>();
            bool audioSaved = false;
            bool coverSaved = false;
            await Task.Run(() =>
            {
                Directory.CreateDirectory(outDir);
                var audio = GameBundleScanner.ExtractAudioBytes(song);
                if (audio is { } a)
                {
                    string ext = FileNameSanitizer.Sanitize(a.Ext.TrimStart('.'), "ogg");
                    File.WriteAllBytes(Path.Combine(outDir, $"music.{ext}"), a.Bytes);
                    audioSaved = true;
                }

                if (coverBmp != null)
                {
                    using var ms = new MemoryStream();
                    coverBmp.Save(ms, new PngBitmapEncoderOptions());
                    File.WriteAllBytes(Path.Combine(outDir, "cover.png"), ms.ToArray());
                    coverSaved = true;
                }

                var usedNames = FileNameSanitizer.CreateNameSet();
                foreach (var slot in slots)
                {
                    var chart = GameBundleScanner.LoadChart(song, slot);
                    var export = BmsExporter.Export(chart, song.Title);
                    string fileName = FileNameSanitizer.MakeUniqueFileName(slot.Name, ".bms", usedNames, "chart");
                    File.WriteAllText(Path.Combine(outDir, fileName), export.Text, Utf8NoBom);
                    bmsSaved++;
                    mergedNotes += export.MergedNotes;
                    warnings.AddRange(export.Warnings);
                }
            });

            if (!_closed)
            {
                StatusText.Text = WithWarning(
                    $"추출 완료: {outDir} (BMS {bmsSaved}개, 오디오 {(audioSaved ? "O" : "X")}, 커버 {(coverSaved ? "O" : "X")})",
                    BmsExportResult.FormatWarnings(mergedNotes, warnings));
            }
        }
        catch (Exception ex)
        {
            if (!_closed)
                StatusText.Text = $"추출 실패: {ex.Message}";
        }
        finally
        {
            var doneCover = _exportingCoverBitmap;
            _exportingCoverBitmap = null;
            if (doneCover != null && !ReferenceEquals(doneCover, _currentCoverBitmap))
                doneCover.Dispose();
            EndExport();
        }
    }

    private void ReplaceCoverBitmap(WriteableBitmap? next)
    {
        var prev = _currentCoverBitmap;
        _currentCoverBitmap = next;
        CoverImage.Source = next;
        if (prev != null && !ReferenceEquals(prev, _exportingCoverBitmap))
            prev.Dispose();
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _searchTimer.Stop();
        _scanGeneration++;
        _songLoadGeneration++;
        _chartLoadGeneration++;
        ReplaceCoverBitmap(null);
        base.OnClosed(e);
    }

    private void BeginExport()
    {
        _exportBusy = true;
        UpdateExportButtons();
    }

    private void EndExport()
    {
        _exportBusy = false;
        UpdateExportButtons();
    }

    /// <summary>내보내기 중에는 버튼을 잠그고, 끝나면 현재 로드 상태에 맞춰 다시 켠다.</summary>
    private void UpdateExportButtons()
    {
        bool chartReady = !_exportBusy && _currentChart != null && !string.IsNullOrEmpty(_currentBms);
        ExportBmsBtn.IsEnabled = chartReady;
        CopyBmsBtn.IsEnabled = chartReady;
        ExportPkgBtn.IsEnabled = chartReady && _currentSong != null && _currentSlots.Count > 0;
    }

    private static string WithWarning(string message, string warning) =>
        string.IsNullOrEmpty(warning) ? message : $"{message} — 경고: {warning}";
}
