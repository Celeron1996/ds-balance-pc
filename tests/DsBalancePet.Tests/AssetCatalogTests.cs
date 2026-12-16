using System.IO;
using DsBalancePet.Models;
using DsBalancePet.Services;
using Xunit;

namespace DsBalancePet.Tests;

public class AssetCatalogTests
{
    private static string TestAsset(string name) => Path.Combine(AppContext.BaseDirectory, "assets", name);

    [Theory]
    [InlineData(PetAnimationState.Idle, "idle.gif")]
    [InlineData(PetAnimationState.Thinking, "thinking.gif")]
    [InlineData(PetAnimationState.Low, "low.gif")]
    [InlineData(PetAnimationState.Error, "error.gif")]
    [InlineData(PetAnimationState.Success, "success.gif")]
    [InlineData(PetAnimationState.Click, "click.gif")]
    [InlineData(PetAnimationState.BalanceDown, "balance_down.gif")]
    [InlineData(PetAnimationState.BalanceUp, "balance_up.gif")]
    public void GifFileName_MapsEveryAnimationState(PetAnimationState state, string expected)
    {
        Assert.Equal(expected, AssetCatalog.GifFileName(state));
    }

    [Fact]
    public void GifFileNames_AreUniqueAcrossStates()
    {
        var names = Enum.GetValues<PetAnimationState>().Select(AssetCatalog.GifFileName).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void TransientDurations_ArePositive()
    {
        Assert.True(AssetCatalog.ClickDurationMs > 0);
        Assert.True(AssetCatalog.SuccessDurationMs > 0);
        Assert.True(AssetCatalog.BalanceDownDurationMs > 0);
        Assert.True(AssetCatalog.BalanceUpDurationMs > 0);
    }

    [Fact]
    public void ResolveGifSource_NoCustomConfigured_UsesEmbeddedDefault()
    {
        var config = new AppConfig();

        var source = AssetCatalog.ResolveGifSource(config, PetAnimationState.BalanceDown);

        Assert.False(source.IsCustom);
        Assert.Equal("pack:balance_down.gif", source.Key);
        Assert.Equal("balance_down.gif", source.Location);
        Assert.Null(AssetCatalog.GetConfiguredCustomGif(config, PetAnimationState.BalanceDown));
        Assert.Equal(AssetCatalog.BalanceDownDurationMs, AssetCatalog.GetTransientDurationMs(config, PetAnimationState.BalanceDown));
        Assert.Equal(AssetCatalog.ClickDurationMs, AssetCatalog.GetTransientDurationMs(config, PetAnimationState.Click));
    }

    [Fact]
    public void ResolveGifSource_CustomFileExists_UsesCustomFile()
    {
        var customPath = TestAsset("click.gif");
        var config = new AppConfig();
        config.CustomGifs["Success"] = customPath;

        Assert.Equal(customPath, AssetCatalog.GetConfiguredCustomGif(config, PetAnimationState.Success));
        Assert.Equal(customPath, AssetCatalog.GetUsableCustomGifPath(config, PetAnimationState.Success));

        var source = AssetCatalog.ResolveGifSource(config, PetAnimationState.Success);
        Assert.True(source.IsCustom);
        Assert.Equal("file:" + customPath, source.Key);
        Assert.Equal(customPath, source.Location);
        // A custom GIF for one state does not leak into other states.
        Assert.False(AssetCatalog.ResolveGifSource(config, PetAnimationState.Idle).IsCustom);
    }

    [Fact]
    public void ResolveGifSource_CustomKeyLookup_IsCaseInsensitive()
    {
        var customPath = TestAsset("click.gif");
        var config = new AppConfig();
        config.CustomGifs["balanceup"] = customPath;

        var source = AssetCatalog.ResolveGifSource(config, PetAnimationState.BalanceUp);
        Assert.True(source.IsCustom);
        Assert.Equal(customPath, source.Location);
    }

    [Fact]
    public void ResolveGifSource_MissingOrNonGifCustomFile_FallsBackToDefault()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".gif");
        var textFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".gif");
        File.WriteAllText(textFile, "this is not a gif");
        try
        {
            var config = new AppConfig();
            config.CustomGifs["Idle"] = missingPath;
            config.CustomGifs["Error"] = textFile;

            Assert.Equal(missingPath, AssetCatalog.GetConfiguredCustomGif(config, PetAnimationState.Idle));
            Assert.Null(AssetCatalog.GetUsableCustomGifPath(config, PetAnimationState.Idle));
            Assert.Null(AssetCatalog.GetUsableCustomGifPath(config, PetAnimationState.Error));

            Assert.False(AssetCatalog.ResolveGifSource(config, PetAnimationState.Idle).IsCustom);
            Assert.Equal("pack:idle.gif", AssetCatalog.ResolveGifSource(config, PetAnimationState.Idle).Key);
            Assert.Equal("pack:error.gif", AssetCatalog.ResolveGifSource(config, PetAnimationState.Error).Key);
            Assert.Equal(AssetCatalog.ClickDurationMs, AssetCatalog.GetTransientDurationMs(config, PetAnimationState.Click));
        }
        finally
        {
            if (File.Exists(textFile)) File.Delete(textFile);
        }
    }

    [Fact]
    public void IsValidGifFile_AcceptsGifAndRejectsOtherFiles()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".gif");
        var missingFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".gif");
        File.WriteAllText(tempFile, "not a gif");
        try
        {
            Assert.True(AssetCatalog.IsValidGifFile(TestAsset("click.gif")));
            Assert.False(AssetCatalog.IsValidGifFile(tempFile));
            Assert.False(AssetCatalog.IsValidGifFile(missingFile));
            Assert.False(AssetCatalog.IsValidGifFile(""));
            Assert.False(AssetCatalog.IsValidGifFile(null));
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void TryGetGifDurationMs_ReadsFrameDelays()
    {
        Assert.True(AssetCatalog.TryGetGifDurationMs(TestAsset("click.gif"), out var clickMs));
        Assert.Equal(630, clickMs);

        Assert.True(AssetCatalog.TryGetGifDurationMs(TestAsset("balance_down.gif"), out var downMs));
        Assert.Equal(1140, downMs);

        Assert.False(AssetCatalog.TryGetGifDurationMs(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".gif"), out _));
    }

    [Fact]
    public void GetTransientDurationMs_CustomGifUsesItsOwnLength()
    {
        var config = new AppConfig();

        config.CustomGifs["Click"] = TestAsset("click.gif"); // 630 ms + 120 ms buffer
        Assert.Equal(750, AssetCatalog.GetTransientDurationMs(config, PetAnimationState.Click));

        config.CustomGifs["Click"] = TestAsset("balance_down.gif"); // 1140 ms + 120 ms buffer
        Assert.Equal(1260, AssetCatalog.GetTransientDurationMs(config, PetAnimationState.Click));

        config.CustomGifs["BalanceDown"] = TestAsset("click.gif"); // 630 ms + 120 ms buffer
        Assert.Equal(750, AssetCatalog.GetTransientDurationMs(config, PetAnimationState.BalanceDown));
    }
}
