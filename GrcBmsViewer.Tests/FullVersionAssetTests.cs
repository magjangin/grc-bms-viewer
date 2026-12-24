using RhythmBmsViewer.Core.Services;
using Xunit;

namespace GrcBmsViewer.Tests;

public sealed class FullVersionAssetTests
{
    [Theory]
    [InlineData("GV3_004_FULL", "short")]
    [InlineData("gv3_004_full", "short")]
    [InlineData("GV3_004", "short")]
    [InlineData("GV3_009_FULL", "own")] // 제 것이 있으면 그것부터
    [InlineData("GV9_999_FULL", null)]
    public void FindWithShortId_FallsBackToShortVersion(string id, string? expected)
    {
        var assets = new Dictionary<string, (string BundlePath, string AssetName)>(StringComparer.OrdinalIgnoreCase)
        {
            ["GV3_004"] = ("a.bundle", "short"),
            ["GV3_009"] = ("b.bundle", "short"),
            ["GV3_009_FULL"] = ("c.bundle", "own"),
        };
        Assert.Equal(expected, GameBundleScanner.FindWithShortId(assets, id).AssetName);
    }
}
