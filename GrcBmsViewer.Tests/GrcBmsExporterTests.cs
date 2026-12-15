using RhythmBmsViewer.Core.Models;
using RhythmBmsViewer.Core.Services;
using Xunit;

namespace GrcBmsViewer.Tests;

public sealed class GrcBmsExporterTests
{
    [Fact]
    public void ParsedChart_CountsTapAndHoldAndExportsBms()
    {
        var notes = new List<ParsedNote>
        {
            new(0.0, 0.0, 0.0, 0.0, 0, "Lane1", NoteKind.Tap),
            new(0.5, 1.5, 0.25, 0.75, 1, "Lane2", NoteKind.Hold)
        };
        var bpms = new List<BpmEvent> { new(0.0, 0.0, 140.0) };
        var chart = new ParsedChart(
            GameKind.Grc,
            "grc_001",
            "Hard",
            140.0,
            2.0,
            ["Lane1", "Lane2"],
            notes,
            bpms,
            "raw");

        Assert.Equal(1, chart.TapCount);
        Assert.Equal(1, chart.HoldCount);

        var bms = BmsExporter.ToBms(chart, "GRC Test Song");
        Assert.Contains("#TITLE GRC Test Song", bms);
        Assert.Contains("#BPM 140", bms);
    }
}
