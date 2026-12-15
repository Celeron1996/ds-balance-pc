using DsBalancePet.Models;
using DsBalancePet.Services;
using Xunit;

namespace DsBalancePet.Tests;

public class AssetCatalogTests
{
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
}
