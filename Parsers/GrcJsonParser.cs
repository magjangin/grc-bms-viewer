using System.Text.Json;
using RhythmBmsViewer.Core.Models;

namespace RhythmBmsViewer.Core.Parsers;

/// <summary>
/// GUNVOLT RECORDS Cychronicle (GRC) FairyNoteData JSON 파서 (48000 Hz 샘플 시계).
/// </summary>
public static class GrcJsonParser
{
    public const double SampleRate = 48000.0;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private sealed class JsonMusicData
    {
        public int Id { get; set; }
        public List<JsonBpmEntry>? BpmMap { get; set; }
        // StartSample/Offset의 의미(부호·단위)는 실제 게임 데이터로 아직 검증되지 않아 적용하지 않는다.
        // 노트(PerfectSample)와 BPM(bpmMap.StartSample)이 같은 오디오 샘플 시계라고 보고,
        // 0마디(첫 BPM 시작점)의 오디오 시각은 BmsExporter가 #BMSEDITER_OFFSET으로 기록한다.
        public int StartSample { get; set; }
        public int Offset { get; set; }
    }

    private sealed class JsonBpmEntry
    {
        public int StartSample { get; set; }
        public double SetBPM { get; set; }
    }

    private sealed class JsonNoteArray
    {
        public List<JsonNote>? AllNoteData { get; set; }
    }

    private sealed class JsonNote
    {
        public int PerfectSample { get; set; }
        public int LaneLeftRightID { get; set; }
        public int SubLaneID { get; set; }
        public int NoteTypeID { get; set; }
        public int SlideEndFlickDirection { get; set; } = 9;
        public List<JsonNote>? ConnectNodeDataArray { get; set; }
    }

    public static ParsedChart Parse(string songId, string chartName, string? musicJson, string notesJson)
    {
        string? cleanMusicJson = musicJson?.TrimStart('\uFEFF');
        string cleanNotesJson = notesJson.TrimStart('\uFEFF');

        var music = !string.IsNullOrWhiteSpace(cleanMusicJson)
            ? JsonSerializer.Deserialize<JsonMusicData>(cleanMusicJson, JsonOpts)
            : null;
        var noteWrap = JsonSerializer.Deserialize<JsonNoteArray>(cleanNotesJson, JsonOpts);

        var rawBpms = (music?.BpmMap ?? [])
            .Where(b => b != null && double.IsFinite(b.SetBPM) && b.SetBPM > 0)
            .OrderBy(b => b.StartSample)
            .ToList();

        if (rawBpms.Count == 0)
            rawBpms.Add(new JsonBpmEntry { StartSample = 0, SetBPM = 120.0 });

        double initialBpm = rawBpms[0].SetBPM;
        var bpmEvents = new List<BpmEvent>();
        double accBeat = 0.0;
        for (int i = 0; i < rawBpms.Count; i++)
        {
            double t = rawBpms[i].StartSample / SampleRate;
            if (i > 0)
            {
                double dt = ((double)rawBpms[i].StartSample - rawBpms[i - 1].StartSample) / SampleRate;
                accBeat += dt * (rawBpms[i - 1].SetBPM / 240.0);
            }
            bpmEvents.Add(new BpmEvent(t, accBeat, rawBpms[i].SetBPM));
        }

        double TimeToMeasureBeat(double sec)
        {
            int idx = 0;
            for (int i = 1; i < bpmEvents.Count; i++)
            {
                if (bpmEvents[i].TimeSec <= sec) idx = i;
                else break;
            }
            var ev = bpmEvents[idx];
            // 첫 BPM 시작점보다 앞선 노트는 첫 BPM으로 역산(음수 마디)해 시각을 보존한다. 출력 시 마디 단위로 밀어 담는다.
            return ev.MeasureBeat + (sec - ev.TimeSec) * (ev.Bpm / 240.0);
        }

        var laneNames = new[] { "L0", "L1", "L2", "L3", "R0", "R1", "R2", "R3" };
        var notes = new List<ParsedNote>();

        foreach (var n in noteWrap?.AllNoteData ?? [])
        {
            if (n == null) continue;
            double startSec = n.PerfectSample / SampleRate;
            double endSec = startSec;
            if (n.ConnectNodeDataArray is { Count: > 0 } conn)
            {
                int maxSample = n.PerfectSample;
                foreach (var c in conn)
                {
                    if (c != null && c.PerfectSample > maxSample)
                        maxSample = c.PerfectSample;
                }
                if (maxSample > n.PerfectSample)
                    endSec = maxSample / SampleRate;
            }

            int sub = Math.Clamp(n.SubLaneID, 0, 3);
            int laneIdx = (n.LaneLeftRightID == 0 ? 0 : 4) + sub;
            var kind = endSec > startSec + 0.001
                ? NoteKind.Hold
                : (n.SlideEndFlickDirection != 9 ? NoteKind.Flick : NoteKind.Tap);

            notes.Add(new ParsedNote(
                startSec,
                endSec,
                TimeToMeasureBeat(startSec),
                TimeToMeasureBeat(endSec),
                laneIdx,
                laneNames[laneIdx],
                kind
            ));
        }

        notes.Sort((a, b) =>
        {
            int c = a.TimeSec.CompareTo(b.TimeSec);
            return c != 0 ? c : a.LaneIndex.CompareTo(b.LaneIndex);
        });
        double duration = notes.Count > 0 ? notes.Max(n => n.EndTimeSec) : 0;
        var preview = cleanNotesJson.Length <= 12000 ? cleanNotesJson : cleanNotesJson[..12000] + "\n... (생략됨)";

        return new ParsedChart(
            GameKind.Grc,
            songId,
            chartName,
            initialBpm,
            duration,
            laneNames,
            notes,
            bpmEvents,
            preview
        );
    }
}
