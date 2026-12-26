using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using AssetsTools.NET.Texture;
using Fmod5Sharp;
using Fmod5Sharp.FmodTypes;
using Hwa.Jackets;
using RhythmBmsViewer.Core.Models;
using RhythmBmsViewer.Core.Parsers;

namespace RhythmBmsViewer.Core.Services;

public static class GameBundleScanner
{
    public static string GetDefaultGamePath(GameKind game) => game switch
    {
        GameKind.Stargazer => @"H:\steam\steamapps\common\Sixtar Gate STARGAZER",
        GameKind.Startrail => @"H:\steam\steamapps\common\Sixtar Gate STARTRAIL",
        GameKind.Grc => Directory.Exists(@"H:\GUNVOLT RECORDS Cychronicle hwa")
            ? @"H:\GUNVOLT RECORDS Cychronicle hwa"
            : @"H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle",
        _ => string.Empty
    };

    public static IReadOnlyList<SongEntry> ScanSongs(GameKind game, string gameRoot)
    {
        if (string.IsNullOrWhiteSpace(gameRoot) || !Directory.Exists(gameRoot))
            return [];

        return game switch
        {
            GameKind.Stargazer => ScanStargazer(gameRoot),
            GameKind.Startrail => ScanStartrail(gameRoot),
            GameKind.Grc => ScanGrc(gameRoot),
            _ => []
        };
    }

    private static IReadOnlyList<SongEntry> ScanStargazer(string gameRoot)
    {
        var saDir = Path.Combine(gameRoot, "Sixtar Gate STARGAZER_Data", "StreamingAssets");
        var tracksDir = Path.Combine(saDir, "Tracks");
        if (!Directory.Exists(tracksDir)) return [];

        string jacketsBundle = Path.Combine(saDir, "Common", "jackets");
        string? coverBundle = File.Exists(jacketsBundle) ? jacketsBundle : null;

        var list = new List<SongEntry>();
        foreach (var file in Directory.GetFiles(tracksDir))
        {
            if (Path.HasExtension(file)) continue;
            string songId = Path.GetFileName(file);
            var charts = new List<ChartSlot>();
            string manifestPath = file + ".manifest";
            if (File.Exists(manifestPath))
            {
                foreach (var line in File.ReadLines(manifestPath))
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith("- Assets/", StringComparison.Ordinal) &&
                        trimmed.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                    {
                        string chartName = Path.GetFileNameWithoutExtension(trimmed);
                        charts.Add(new ChartSlot(chartName, file));
                    }
                }
            }
            if (charts.Count == 0)
                charts.Add(new ChartSlot("default", file));

            list.Add(new SongEntry(GameKind.Stargazer, songId, songId, file, charts, coverBundle, songId, null, file, "track"));
        }
        list.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    private static IReadOnlyList<SongEntry> ScanStartrail(string gameRoot)
    {
        var saDir = Path.Combine(gameRoot, "Sixtar Gate STARTRAIL_Data", "StreamingAssets");
        var aaDir = Path.Combine(saDir, "aa", "StandaloneWindows64");
        if (!Directory.Exists(aaDir)) return [];

        var list = new List<SongEntry>();
        foreach (var file in Directory.GetFiles(aaDir, "*_assets_all_*.bundle"))
        {
            string fname = Path.GetFileName(file);
            int idx = fname.IndexOf("_assets_all_", StringComparison.OrdinalIgnoreCase);
            if (idx <= 0) continue;
            string songId = fname[..idx];
            if (songId.StartsWith("adventure_", StringComparison.OrdinalIgnoreCase) ||
                songId.StartsWith("localization", StringComparison.OrdinalIgnoreCase) ||
                songId.StartsWith("common", StringComparison.OrdinalIgnoreCase))
                continue;

            string bankPath = Path.Combine(saDir, songId + ".bank");
            list.Add(new SongEntry(
                GameKind.Startrail,
                songId,
                songId,
                file,
                [], // 선택 시 번들에서 SXGTBIN_* 지연 로드
                file,
                songId + "_jacket",
                File.Exists(bankPath) ? bankPath : null
            ));
        }
        list.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    private static readonly string[] DifficultySuffixes = ["_EASY", "_NORMAL", "_HARD", "_EXPART", "_EXPERT"];

    private static IReadOnlyList<SongEntry> ScanGrc(string gameRoot)
    {
        var aaDir = Path.Combine(gameRoot, "GUNVOLT_RECORDS_Cychronicle_Data", "StreamingAssets", "aa", "StandaloneWindows64");
        var bundleFiles = new List<string>();
        if (Directory.Exists(aaDir))
            bundleFiles.AddRange(Directory.GetFiles(aaDir, "*.bundle"));

        var addonDir = Path.Combine(gameRoot, "DataAddon");
        if (Directory.Exists(addonDir))
            bundleFiles.AddRange(Directory.GetFiles(addonDir, "*.bundle", SearchOption.AllDirectories));

        if (bundleFiles.Count == 0) return [];

        var musicBundles = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var coverBundles = new ConcurrentDictionary<string, (string BundlePath, string AssetName)>(StringComparer.OrdinalIgnoreCase);
        var audioBundles = new ConcurrentDictionary<string, (string BundlePath, string AssetName)>(StringComparer.OrdinalIgnoreCase);
        var chartEntries = new ConcurrentBag<(string SongId, string ChartName, string BundlePath)>();
        var names = new GrcTitles();

        Parallel.ForEach(bundleFiles, file =>
        {
            var am = new AssetsManager();
            try
            {
                using var fs = File.OpenRead(file);
                var bun = am.LoadBundleFile(fs, file, unpackIfPacked: true);
                if (bun?.file == null) return;
                var afile = am.LoadAssetsFileFromBundle(bun, 0);
                if (afile?.file == null) return;
                foreach (var info in afile.file.AssetInfos)
                {
                    var typeId = (AssetClassID)info.TypeId;
                    if (typeId == AssetClassID.TextAsset)
                    {
                        var bf = am.GetBaseField(afile, info);
                        if (bf == null) continue;
                        string? name = bf["m_Name"].AsString;
                        if (string.IsNullOrEmpty(name)) continue;
                        var bytes = bf["m_Script"].AsByteArray;
                        if (bytes == null || bytes.Length < 10) continue;
                        var head = bytes.AsSpan(0, Math.Min(bytes.Length, 1024));

                        if (head.IndexOf("\"allNoteData\""u8) >= 0)
                        {
                            string songId = StripDifficultySuffix(name);
                            chartEntries.Add((songId, name, file));
                        }
                        else if (head.IndexOf("\"bpmMap\""u8) >= 0)
                        {
                            musicBundles[name] = file;
                        }
                    }
                    else if (typeId == AssetClassID.MonoBehaviour)
                    {
                        names.Collect(am, afile, info);
                    }
                    else if (typeId == AssetClassID.Texture2D)
                    {
                        var bf = am.GetBaseField(afile, info);
                        if (bf == null) continue;
                        string? name = bf["m_Name"].AsString;
                        if (string.IsNullOrEmpty(name)) continue;
                        if (name.StartsWith("ArtWork_", StringComparison.OrdinalIgnoreCase))
                        {
                            string key = name["ArtWork_".Length..];
                            if (key.EndsWith("_Local", StringComparison.OrdinalIgnoreCase))
                                key = key[..^"_Local".Length];
                            coverBundles.TryAdd(key, (file, name));
                        }
                    }
                    else if (typeId == AssetClassID.AudioClip)
                    {
                        var bf = am.GetBaseField(afile, info);
                        if (bf == null) continue;
                        string? name = bf["m_Name"].AsString;
                        if (string.IsNullOrEmpty(name)) continue;
                        if (name.StartsWith("PCD_RHYTHM_", StringComparison.OrdinalIgnoreCase))
                        {
                            string key = name["PCD_RHYTHM_".Length..];
                            audioBundles.TryAdd(key, (file, name));
                        }
                    }
                }
            }
            catch
            {
                // 비차트 번들 무시
            }
            finally
            {
                am.UnloadAll(true); // 번들 파일 핸들 해제 (게임 폴더 파일 잠금 방지)
            }
        });

        var titles = names.Build();
        var grouped = chartEntries
            .GroupBy(e => e.SongId, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                musicBundles.TryGetValue(g.Key, out var musicBundle);
                var cover = FindWithShortId(coverBundles, g.Key);
                var audio = FindWithShortId(audioBundles, g.Key);
                var slots = g.OrderBy(x => x.ChartName, StringComparer.OrdinalIgnoreCase)
                             .Select(x => new ChartSlot(x.ChartName, x.BundlePath, musicBundle))
                             .ToList();
                return new SongEntry(GameKind.Grc, g.Key, g.Key, slots[0].BundlePath, slots, cover.BundlePath, cover.AssetName, null, audio.BundlePath, audio.AssetName)
                {
                    GameTitle = GrcTitles.Find(titles, g.Key),
                    Jacket = cover.BundlePath != null ? new JacketRef(cover.BundlePath, cover.AssetName) : null,
                };
            })
            .OrderBy(s => s.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return grouped;
    }

    private static string StripDifficultySuffix(string name)
    {
        foreach (var suffix in DifficultySuffixes)
        {
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return name[..^suffix.Length];
        }
        return name;
    }

    /// <summary>긴 판(<c>_FULL</c>)은 자켓과 음원을 짧은 판과 같이 쓴다. 음원 파일이 원래 전곡 길이라 짧은 판이 앞부분만 쓴다.</summary>
    public static (string BundlePath, string AssetName) FindWithShortId(
        IReadOnlyDictionary<string, (string BundlePath, string AssetName)> assets, string songId)
    {
        if (!assets.TryGetValue(songId, out var found) && songId.EndsWith("_FULL", StringComparison.OrdinalIgnoreCase))
            assets.TryGetValue(songId[..^"_FULL".Length], out found);
        return found;
    }

    public static IReadOnlyList<ChartSlot> LoadChartSlots(SongEntry song)
    {
        if (song.Charts.Count > 0) return song.Charts;

        var slots = new List<ChartSlot>();
        var am = new AssetsManager();
        try
        {
            using var fs = File.OpenRead(song.BundlePath);
            var bun = am.LoadBundleFile(fs, song.BundlePath, unpackIfPacked: true);
            if (bun?.file == null) return slots;
            var afile = am.LoadAssetsFileFromBundle(bun, 0);
            if (afile?.file == null) return slots;
            foreach (var info in afile.file.AssetInfos)
            {
                if ((AssetClassID)info.TypeId != AssetClassID.TextAsset) continue;
                var bf = am.GetBaseField(afile, info);
                if (bf == null) continue;
                string? name = bf["m_Name"].AsString;
                if (!string.IsNullOrEmpty(name) && name.StartsWith("SXGTBIN_", StringComparison.OrdinalIgnoreCase))
                    slots.Add(new ChartSlot(name, song.BundlePath));
            }
        }
        finally
        {
            am.UnloadAll(true);
        }
        slots.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return slots;
    }

    public static ParsedChart LoadChart(SongEntry song, ChartSlot slot)
    {
        return LoadGrcChart(song, slot);
    }

    private static ParsedChart LoadStargazerChart(SongEntry song, ChartSlot slot) =>
        throw new NotSupportedException();

    private static ParsedChart LoadStartrailChart(SongEntry song, ChartSlot slot) =>
        throw new NotSupportedException();

    private static ParsedChart LoadGrcChart(SongEntry song, ChartSlot slot)
    {
        string notesJson = ReadTextAsset(slot.BundlePath, slot.Name)
            ?? throw new InvalidDataException($"GRC 차트 '{slot.Name}'를 찾을 수 없습니다.");
        string? musicJson = !string.IsNullOrEmpty(slot.MusicDataBundlePath)
            ? ReadTextAsset(slot.MusicDataBundlePath, song.Id)
            : null;
        return GrcJsonParser.Parse(song.Id, slot.Name, musicJson, notesJson);
    }

    private static string? ReadTextAsset(string bundlePath, string assetName)
    {
        var am = new AssetsManager();
        try
        {
            using var fs = File.OpenRead(bundlePath);
            var bun = am.LoadBundleFile(fs, bundlePath, unpackIfPacked: true);
            if (bun?.file == null) return null;
            var afile = am.LoadAssetsFileFromBundle(bun, 0);
            if (afile?.file == null) return null;
            foreach (var info in afile.file.AssetInfos)
            {
                if ((AssetClassID)info.TypeId != AssetClassID.TextAsset) continue;
                var bf = am.GetBaseField(afile, info);
                if (bf == null) continue;
                if (string.Equals(bf["m_Name"].AsString, assetName, StringComparison.OrdinalIgnoreCase))
                {
                    var bytes = bf["m_Script"].AsByteArray;
                    return bytes != null ? Encoding.UTF8.GetString(bytes) : null;
                }
            }
            return null;
        }
        finally
        {
            am.UnloadAll(true);
        }
    }

    public static (int Width, int Height, byte[] Bgra)? LoadCoverBgra(SongEntry song)
    {
        string? bundlePath = song.CoverBundlePath ?? song.BundlePath;
        if (string.IsNullOrWhiteSpace(bundlePath) || !File.Exists(bundlePath))
            return null;

        var am = new AssetsManager();
        try
        {
            using var fs = File.OpenRead(bundlePath);
            var bun = am.LoadBundleFile(fs, bundlePath, unpackIfPacked: true);
            if (bun?.file == null) return null;
            var afileInst = am.LoadAssetsFileFromBundle(bun, 0, loadDeps: false);
            if (afileInst?.file == null) return null;
            var textures = afileInst.file.GetAssetsOfType(AssetClassID.Texture2D).ToList();
            if (textures.Count == 0) return null;

            AssetTypeValueField? chosenBf = null;
            foreach (var info in textures)
            {
                var bf = am.GetBaseField(afileInst, info);
                if (bf == null) continue;
                string? name = bf["m_Name"].AsString;
                if (string.IsNullOrEmpty(name)) continue;
                if (!string.IsNullOrEmpty(song.CoverAssetName) &&
                    string.Equals(name, song.CoverAssetName, StringComparison.OrdinalIgnoreCase))
                {
                    chosenBf = bf;
                    break;
                }
                if (chosenBf == null && !string.IsNullOrEmpty(song.CoverBundlePath) && song.Game == GameKind.Startrail)
                {
                    chosenBf = bf;
                }
                if (name.Contains("jacket", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("cover", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains(song.Id, StringComparison.OrdinalIgnoreCase))
                {
                    chosenBf = bf;
                    if (string.IsNullOrEmpty(song.CoverAssetName))
                        break;
                }
            }

            if (chosenBf == null) return null;
            var tex = TextureFile.ReadTextureFile(chosenBf);
            if (tex.m_Width <= 0 || tex.m_Height <= 0 || tex.m_Width > 16384 || tex.m_Height > 16384)
                return null;
            if (tex.m_StreamData.offset > long.MaxValue || tex.m_StreamData.size > MaxResourceBytes)
                return null;
            int w = tex.m_Width;
            int h = tex.m_Height;
            long strideLong = (long)w * 4;
            if (strideLong <= 0 || strideLong > int.MaxValue || strideLong > MaxResourceBytes || h > MaxResourceBytes / strideLong)
                return null;

            byte[] rawTex = tex.FillPictureData(afileInst);
            if (rawTex == null || rawTex.Length == 0)
                return null;

            byte[] bgra = tex.DecodeTextureRaw(rawTex, useBgra: true);
            if (bgra == null || bgra.Length == 0 || (long)h * strideLong > bgra.Length)
                return null;

            int stride = (int)strideLong;
            byte[] rowBuf = ArrayPool<byte>.Shared.Rent(stride);
            try
            {
                for (int y = 0; y < h / 2; y++)
                {
                    int top = y * stride;
                    int bottom = (h - 1 - y) * stride;
                    Buffer.BlockCopy(bgra, top, rowBuf, 0, stride);
                    Buffer.BlockCopy(bgra, bottom, bgra, top, stride);
                    Buffer.BlockCopy(rowBuf, 0, bgra, bottom, stride);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(rowBuf);
            }
            return (w, h, bgra);
        }
        catch (Exception ex)
        {
            Trace.TraceWarning($"[GrcBmsViewer] 커버 로드 실패 ({song.Id}): {ex.Message}");
            return null;
        }
        finally
        {
            am.UnloadAll(true);
        }
    }

    public static (byte[] Bytes, string Ext)? ExtractAudioBytes(SongEntry song)
    {
        // 1. STARTRAIL: FMOD .bank 파일 내부 FSB5 추출
        if (!string.IsNullOrWhiteSpace(song.AudioBankPath) && File.Exists(song.AudioBankPath))
        {
            long bankLen = new FileInfo(song.AudioBankPath).Length;
            if (bankLen > 0 && bankLen <= MaxResourceBytes)
            {
                byte[] bankBytes = File.ReadAllBytes(song.AudioBankPath);
                int fsbIdx = bankBytes.AsSpan().IndexOf("FSB5"u8);
                if (fsbIdx >= 0 &&
                    FsbLoader.TryLoadFsbFromByteArray(bankBytes[fsbIdx..], out var bank) &&
                    bank != null &&
                    bank.Samples.Count > 0 &&
                    bank.Samples[0].RebuildAsStandardFileFormat(out byte[]? audio, out string? ext) &&
                    audio != null &&
                    !string.IsNullOrEmpty(ext))
                {
                    return (audio, ext);
                }
            }
        }

        // 2. STARGAZER / GRC: AssetBundle 내부 AudioClip(FSB5) 추출
        string? bundlePath = song.AudioBundlePath;
        if (string.IsNullOrWhiteSpace(bundlePath) || !File.Exists(bundlePath))
            return null;

        var am = new AssetsManager();
        try
        {
            using var fs = File.OpenRead(bundlePath);
            var bun = am.LoadBundleFile(fs, bundlePath, unpackIfPacked: true);
            if (bun?.file == null) return null;
            var afileInst = am.LoadAssetsFileFromBundle(bun, 0, loadDeps: false);
            if (afileInst?.file == null) return null;
            foreach (var info in afileInst.file.GetAssetsOfType(AssetClassID.AudioClip))
            {
                var bf = am.GetBaseField(afileInst, info);
                if (bf == null) continue;
                if (!string.IsNullOrEmpty(song.AudioAssetName) &&
                    !string.Equals(bf["m_Name"].AsString, song.AudioAssetName, StringComparison.OrdinalIgnoreCase))
                    continue;

                byte[]? fsbBytes = ReadAudioClipResourceBytes(bun, bf);
                if (fsbBytes == null || fsbBytes.Length == 0) continue;

                if (FsbLoader.TryLoadFsbFromByteArray(fsbBytes, out var bank) &&
                    bank != null &&
                    bank.Samples.Count > 0 &&
                    bank.Samples[0].RebuildAsStandardFileFormat(out byte[]? audio, out string? ext) &&
                    audio != null &&
                    !string.IsNullOrEmpty(ext))
                {
                    return (audio, ext);
                }
            }
        }
        catch (Exception ex)
        {
            Trace.TraceWarning($"[GrcBmsViewer] 오디오 추출 실패 ({song.Id}): {ex.Message}");
            return null;
        }
        finally
        {
            am.UnloadAll(true);
        }
        return null;
    }

    /// <summary>
    /// 오디오 클립·텍스처 같은 리소스 한 개의 최대 크기. 뷰어 7종이 같은 값을 쓴다.
    /// 정상 게임 데이터는 수십 MB 안쪽이고, 8K RGBA 텍스처(256MB)도 들어간다.
    /// </summary>
    public const long MaxResourceBytes = 512L * 1024 * 1024;

    /// <summary>
    /// 번들 안 리소스 조각(디렉터리 엔트리 기준 offset/size)이 엔트리와 스트림 범위 안에 있고
    /// 상한 이하인지 확인한다. 손상된 값으로 음수 위치를 잡거나 거대한 버퍼를 할당하지 않게 한다.
    /// <paramref name="streamLength"/>가 음수면(길이를 모르는 스트림) 스트림 범위 검사는 건너뛴다.
    /// </summary>
    public static bool IsValidResourceSlice(long dirOffset, long dirSize, long offset, long size, long streamLength)
    {
        if (dirOffset < 0 || dirSize < 0 || offset < 0 || size <= 0)
            return false;
        if (size > MaxResourceBytes || size > int.MaxValue)
            return false;
        if (offset > dirSize || size > dirSize - offset)
            return false;
        if (dirOffset > long.MaxValue - offset)
            return false;
        if (streamLength >= 0)
        {
            if (dirOffset > streamLength || offset > streamLength - dirOffset)
                return false;
            if (size > streamLength - (dirOffset + offset))
                return false;
        }
        return true;
    }

    private static byte[]? ReadAudioClipResourceBytes(BundleFileInstance bunInst, AssetTypeValueField bf)
    {
        var res = bf["m_Resource"];
        if (!res.IsDummy)
        {
            string source = res["m_Source"].AsString;
            long offset = res["m_Offset"].AsLong;
            long size = res["m_Size"].AsLong;
            if (!string.IsNullOrEmpty(source) && size > 0)
            {
                string fileName = Path.GetFileName(source);
                if (string.IsNullOrEmpty(fileName)) return null;
                foreach (var dir in bunInst.file.BlockAndDirInfo.DirectoryInfos)
                {
                    if (dir.Name.Equals(fileName, StringComparison.OrdinalIgnoreCase) ||
                        Path.GetFileName(dir.Name).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                    {
                        var reader = bunInst.file.DataReader;
                        long streamLength = reader.BaseStream.CanSeek ? reader.BaseStream.Length : -1;
                        if (!IsValidResourceSlice(dir.Offset, dir.DecompressedSize, offset, size, streamLength))
                            return null;
                        reader.Position = dir.Offset + offset;
                        byte[] data = reader.ReadBytes((int)size);
                        return data.Length == (int)size ? data : null;
                    }
                }
            }
        }

        var rawData = bf["m_AudioData"]["Array"];
        if (rawData.IsDummy) return null;
        byte[]? bytes = rawData.AsByteArray;
        return bytes != null && bytes.Length > 0 && bytes.Length <= MaxResourceBytes ? bytes : null;
    }
}
