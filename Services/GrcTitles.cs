using System.Collections.Concurrent;
using System.Text;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace RhythmBmsViewer.Core.Services;

/// <summary>
/// 게임의 언어 표 <c>MusicNameTable</c>에서 곡 제목을 읽는다. 키 목록(<c>GV1_001_NAME</c> → 번호)과 언어마다의 글(번호 → 제목)이
/// 서로 다른 번들에 나뉘어 있어, 번들을 훑는 동안 모아 두었다가 끝나고 맞춘다.
/// </summary>
public sealed class GrcTitles
{
    /// <summary>앞에 있는 언어의 제목부터 쓴다.</summary>
    private static readonly string[] Languages = ["ko", "ja", "en"];

    private readonly ConcurrentDictionary<long, string> _keys = new();
    private readonly ConcurrentDictionary<string, Dictionary<long, string>> _texts = new(StringComparer.OrdinalIgnoreCase);

    public void Collect(AssetsManager am, AssetsFileInstance file, AssetFileInfo info)
    {
        // MonoBehaviour는 수가 많아 이름만 먼저 본다(머리말 28바이트 뒤가 이름).
        var r = file.file.Reader;
        if (info.ByteSize < 32) return;
        r.Position = info.GetAbsoluteByteOffset(file.file) + 28;
        int length = r.ReadInt32();
        if (length is < 14 or > 64 || info.ByteSize < 32L + length ||
            !Encoding.UTF8.GetString(r.ReadBytes(length)).StartsWith("MusicNameTable", StringComparison.Ordinal)) return;

        var table = am.GetBaseField(file, info);
        if (table == null) return;
        if (table["m_Entries"] is { IsDummy: false } entries)
        {
            foreach (var entry in entries["Array"])
            {
                string? key = entry["m_Key"].AsString;
                if (!string.IsNullOrEmpty(key))
                    _keys[entry["m_Id"].AsLong] = key;
            }
        }
        else if (table["m_TableData"] is { IsDummy: false } data)
        {
            string? code = table["m_LocaleId"]["m_Code"].AsString;
            if (string.IsNullOrEmpty(code)) return;
            var dict = new Dictionary<long, string>();
            foreach (var x in data["Array"])
            {
                if (x["m_Localized"].AsString is { } loc)
                    dict[x["m_Id"].AsLong] = loc;
            }
            _texts[code] = dict;
        }
    }

    public IReadOnlyDictionary<string, string> Build()
    {
        var titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, key) in _keys)
        {
            if (!key.EndsWith("_NAME", StringComparison.Ordinal)) continue;
            string? title = Languages.Select(l => _texts.GetValueOrDefault(l)?.GetValueOrDefault(id)).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
            if (title != null) titles[key[..^"_NAME".Length]] = title.Trim();
        }
        return titles;
    }

    /// <summary>긴 판(<c>_FULL</c>)은 표에 없으므로 원래 곡 제목에 표시를 붙인다.</summary>
    public static string? Find(IReadOnlyDictionary<string, string> titles, string songId)
    {
        if (titles.TryGetValue(songId, out var title)) return title;
        return songId.EndsWith("_FULL", StringComparison.OrdinalIgnoreCase) && titles.TryGetValue(songId[..^"_FULL".Length], out title)
            ? $"{title} (FULL)"
            : null;
    }
}
