using System.Globalization;
using RhythmBmsViewer.Core.Models;
using RhythmBmsViewer.Core.Parsers;
using RhythmBmsViewer.Core.Services;
using Xunit;

namespace GrcBmsViewer.Tests;

public sealed class BmsExportRulesTests
{
    // 첫 BPM 구간이 오디오 1초(48000샘플)에서 시작, 중간에 150 BPM으로 변경
    private const string MusicJson = """
        { "Id": 1, "bpmMap": [ { "StartSample": 48000, "SetBPM": 120 }, { "StartSample": 144000, "SetBPM": 150 } ] }
        """;

    [Fact]
    public void Export_WritesFirstBpmStartAsNegativeEditorOffset_AndOffsetIsConstantForEveryNote()
    {
        const string notesJson = """
            { "allNoteData": [
                { "PerfectSample": 48000, "LaneLeftRightID": 0, "SubLaneID": 0 },
                { "PerfectSample": 72000, "LaneLeftRightID": 1, "SubLaneID": 1 },
                { "PerfectSample": 192000, "LaneLeftRightID": 0, "SubLaneID": 1 }
            ] }
            """;
        var chart = GrcJsonParser.Parse("song", "song_HARD", MusicJson, notesJson);
        var result = BmsExporter.Export(chart);

        Assert.Contains("#BMSEDITER_OFFSET -1000" + Environment.NewLine, result.Text);
        AssertOffsetConstant(chart, result, beatShift: 0);
    }

    [Fact]
    public void Export_ShiftsNotesBeforeFirstBpmIntoWholeMeasuresAndAdjustsOffset()
    {
        const string notesJson = """
            { "allNoteData": [
                { "PerfectSample": 24000, "LaneLeftRightID": 0, "SubLaneID": 0 },
                { "PerfectSample": 96000, "LaneLeftRightID": 0, "SubLaneID": 0 }
            ] }
            """;
        var chart = GrcJsonParser.Parse("song", "song_HARD", MusicJson, notesJson);
        Assert.True(chart.Notes[0].MeasureBeat < 0); // 첫 BPM 이전 노트도 시각 보존

        var result = BmsExporter.Export(chart);
        // 1마디(120 BPM = 2초) 밀었으므로 0마디는 오디오 -1초 → 오프셋 +1000ms
        Assert.Contains("#BMSEDITER_OFFSET 1000" + Environment.NewLine, result.Text);
        AssertOffsetConstant(chart, result, beatShift: 1);
        Assert.Equal(2, BmsTestReader.Events(result.Text, "16").Count);
    }

    [Fact]
    public void Export_KeepsHoldEndWhenNextHoldStartsOnSameTick()
    {
        var notes = new List<ParsedNote>
        {
            new(0.0, 1.0, 0.0, 0.5, 0, "L0", NoteKind.Hold),
            new(1.0, 2.0, 0.5, 1.0, 0, "L0", NoteKind.Hold)
        };
        var result = BmsExporter.Export(Chart(notes));
        var events = BmsTestReader.Events(result.Text, "16");

        Assert.Equal(0, result.MergedNotes);
        Assert.Equal(["02", "19", "02", "19"], events.Select(e => e.Code).ToArray());
        Assert.Equal(0.5, events[1].Beat, 6);
        Assert.InRange(events[2].Beat - 0.5, 1e-9, 1.0 / 768 + 1e-9);
    }

    [Fact]
    public void Export_KeepsBothSimultaneousSubLanes2And3MappedToChannel12()
    {
        const string notesJson = """
            { "allNoteData": [
                { "PerfectSample": 96000, "LaneLeftRightID": 0, "SubLaneID": 2 },
                { "PerfectSample": 96000, "LaneLeftRightID": 0, "SubLaneID": 3 }
            ] }
            """;
        var result = BmsExporter.Export(GrcJsonParser.Parse("song", "song_HARD", MusicJson, notesJson));

        Assert.Equal(0, result.MergedNotes);
        var events = BmsTestReader.Events(result.Text, "12");
        Assert.Equal(["01", "01"], events.Select(e => e.Code).ToArray());
        Assert.Equal(1.0 / 768, events[1].Beat - events[0].Beat, 9);
    }

    [Fact]
    public void Export_KeepsHoldThatStartsTogetherWithTapOnSameLane()
    {
        // 실제 채보(GV1_012_HARD 등)에는 같은 레인·같은 순간에 단노트와 홀드가 함께 있다
        const string notesJson = """
            { "allNoteData": [
                { "PerfectSample": 96000, "LaneLeftRightID": 1, "SubLaneID": 0 },
                { "PerfectSample": 96000, "LaneLeftRightID": 1, "SubLaneID": 0, "ConnectNodeDataArray": [ { "PerfectSample": 192000 } ] }
            ] }
            """;
        var result = BmsExporter.Export(GrcJsonParser.Parse("song", "song_HARD", MusicJson, notesJson));

        Assert.Equal(0, result.MergedNotes);
        Assert.Equal(["01", "02", "19"], BmsTestReader.Events(result.Text, "14").Select(e => e.Code).ToArray());
    }

    [Fact]
    public void EventGrid_ReportsNotesThatDoNotFitEvenInNeighborSlots()
    {
        var grid = new BmsEventGrid();
        for (int i = 0; i < 3; i++)
            Assert.True(grid.PlaceTap(0.25, "11", "01"));
        Assert.False(grid.PlaceTap(0.25, "11", "01"));
        Assert.Equal(1, grid.MergedCount);
    }

    [Theory]
    [InlineData("a<b>c:d\"e/f\\g|h?i*j", "a_b_c_d_e_f_g_h_i_j")]
    [InlineData("name. . ", "name")]
    [InlineData("CON", "_CON")]
    [InlineData("CONIN$", "_CONIN$")]
    [InlineData("conout$.bms", "_conout$.bms")]
    [InlineData("bad\u007fname", "bad_name")]
    [InlineData("aux.bms", "_aux.bms")]
    [InlineData("", "fallback")]
    public void Sanitize_ProducesWindowsSafeNames(string? input, string expected)
    {
        Assert.Equal(expected, FileNameSanitizer.Sanitize(input, "fallback"));
    }

    [Fact]
    public void MakeUniqueFileName_AppendsCounter()
    {
        var used = FileNameSanitizer.CreateNameSet();
        Assert.Equal("A_B.bms", FileNameSanitizer.MakeUniqueFileName("A/B", ".bms", used));
        Assert.Equal("A_B (2).bms", FileNameSanitizer.MakeUniqueFileName("A:B", ".bms", used));
    }

    [Fact]
    public void Parse_HandlesUtf8BomNullEntriesAndDeterministicSubLaneOrder()
    {
        const string musicJson = "\uFEFF" + """
            { "Id": 1, "bpmMap": [ null, { "StartSample": 0, "SetBPM": 120 }, { "StartSample": 48000, "SetBPM": 0 } ] }
            """;
        const string notesJson = "\uFEFF" + """
            { "allNoteData": [
                null,
                { "PerfectSample": 48000, "LaneLeftRightID": 0, "SubLaneID": 3 },
                { "PerfectSample": 48000, "LaneLeftRightID": 0, "SubLaneID": 2, "ConnectNodeDataArray": [ null, { "PerfectSample": 96000 } ] }
            ] }
            """;

        var chart = GrcJsonParser.Parse("song", "song_HARD", musicJson, notesJson);
        Assert.Single(chart.BpmEvents);
        Assert.Equal(2, chart.Notes.Count);
        Assert.Equal(2, chart.Notes[0].LaneIndex);
        Assert.True(chart.Notes[0].IsHold);
        Assert.Equal(3, chart.Notes[1].LaneIndex);
    }

    [Fact]
    public void Export_SkipsZeroOrNonFiniteBpmChangesAndUsesFallbackInitialBpm()
    {
        var chart = new ParsedChart(
            GameKind.Grc,
            "song",
            "HARD",
            double.NaN,
            2.0,
            ["L0"],
            [new ParsedNote(0.0, 0.0, 0.0, 0.0, 0, "L0", NoteKind.Tap)],
            [
                new BpmEvent(0.0, 0.0, double.NaN),
                new BpmEvent(0.5, 0.25, 0.0),
                new BpmEvent(1.0, 0.5, 0.0001),
                new BpmEvent(1.5, 0.75, 150.0)
            ],
            "raw");

        var result = BmsExporter.Export(chart);
        Assert.Contains("#BPM 120" + Environment.NewLine, result.Text);
        Assert.Contains("#BPM01 150" + Environment.NewLine, result.Text);
        Assert.DoesNotContain("#BPM02", result.Text);
        Assert.DoesNotContain("#BPM01 0", result.Text);
    }

    [Fact]
    public void EventGrid_RejectsNonFiniteAndOverflowBeats()
    {
        var grid = new BmsEventGrid();
        Assert.False(grid.PlaceTap(double.NaN, "16", "01"));
        Assert.False(grid.PlaceTap(double.PositiveInfinity, "16", "01"));
        Assert.False(grid.PlaceHold(0.0, double.NaN, "16", "02", "19"));
        Assert.False(grid.PlaceTap((double)int.MaxValue + 10.0, "16", "01"));
        Assert.Equal(4, grid.MergedCount);
    }

    [Fact]
    public void Export_FallsBackTo120WhenInitialBpmRoundsToZero()
    {
        var chart = new ParsedChart(
            GameKind.Grc,
            "song",
            "HARD",
            0.0001,
            2.0,
            ["L0"],
            [new ParsedNote(1.0, 1.0, 0.5, 0.5, 0, "L0", NoteKind.Tap)],
            [new BpmEvent(1.0, 0.5, 0.0001)],
            "raw");

        var result = BmsExporter.Export(chart);
        Assert.Contains("#BPM 120" + Environment.NewLine, result.Text);
        Assert.DoesNotContain("#BPM 0" + Environment.NewLine, result.Text);
        Assert.Equal(0.0, result.OffsetMs, 6);
    }

    [Fact]
    public void Export_IgnoresNonFiniteMeasureBeatsWhenComputingShiftAndBpmChanges()
    {
        var chart = new ParsedChart(
            GameKind.Grc,
            "song",
            "HARD",
            120.0,
            2.0,
            ["L0"],
            [
                new ParsedNote(0.0, 0.0, double.NegativeInfinity, double.NegativeInfinity, 0, "L0", NoteKind.Tap),
                new ParsedNote(0.0, 0.0, 0.0, 0.0, 0, "L0", NoteKind.Tap)
            ],
            [
                new BpmEvent(0.0, 0.0, 120.0),
                new BpmEvent(1.0, double.NaN, 150.0)
            ],
            "raw");

        var result = BmsExporter.Export(chart);
        Assert.DoesNotContain("#BPM01", result.Text);
        Assert.Single(BmsTestReader.Events(result.Text, "16"));
        Assert.Equal(1, result.MergedNotes);
    }

    [Fact]
    public void Sanitize_DoesNotSplitSurrogatePairAtMaxLength()
    {
        string input = new string('a', 119) + "🎵tail";
        string sanitized = FileNameSanitizer.Sanitize(input);
        Assert.Equal(119, sanitized.Length);
        Assert.DoesNotContain(sanitized, char.IsHighSurrogate);
    }

    private static void AssertOffsetConstant(ParsedChart chart, BmsExportResult result, double beatShift)
    {
        var changes = chart.BpmEvents.Skip(1).Select(b => (b.MeasureBeat, b.Bpm)).ToList();
        foreach (var note in chart.Notes)
        {
            double chartSec = BmsExporter.ChartSecondsAt(chart.InitialBpm, changes, note.MeasureBeat + beatShift, beatShift);
            Assert.Equal(result.OffsetMs / 1000.0, chartSec - note.TimeSec, 6);
        }
    }

    private static ParsedChart Chart(IReadOnlyList<ParsedNote> notes) => new(
        GameKind.Grc, "grc", "HARD", 120.0, 2.0, ["L0"], notes,
        [new BpmEvent(0.0, 0.0, 120.0)], "raw");
}

internal static class BmsTestReader
{
    public static List<(double Beat, string Code)> Events(string bms, string channel)
    {
        var list = new List<(double Beat, string Code)>();
        foreach (var raw in bms.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length < 8 || line[0] != '#' || line[6] != ':' || line.Substring(4, 2) != channel) continue;
            if (!int.TryParse(line.AsSpan(1, 3), NumberStyles.None, CultureInfo.InvariantCulture, out int measure)) continue;
            string data = line[7..];
            int count = data.Length / 2;
            for (int i = 0; i < count; i++)
            {
                string code = data.Substring(i * 2, 2);
                if (code != "00")
                    list.Add((measure + (double)i / count, code));
            }
        }
        return list.OrderBy(e => e.Beat).ToList();
    }
}
