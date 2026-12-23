using RhythmBmsViewer.Core.Services;
using Xunit;

namespace GrcBmsViewer.Tests;

public sealed class GrcTitlesTests
{
    private static readonly Dictionary<string, string> Titles = new(StringComparer.OrdinalIgnoreCase) { ["GV1_001"] = "푸른 경계" };

    [Theory]
    [InlineData("GV1_001", "푸른 경계")]
    [InlineData("GV1_001_FULL", "푸른 경계 (FULL)")]
    [InlineData("DEBUG_00", null)]
    [InlineData("DEBUG_00_FULL", null)]
    public void Find_MarksFullVersion(string songId, string? expected) => Assert.Equal(expected, GrcTitles.Find(Titles, songId));
}
