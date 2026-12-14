using DsBalancePet.Models;
using DsBalancePet.Services;
using Xunit;

namespace DsBalancePet.Tests;

public class PetStateResolverTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 30, 0, TimeSpan.FromHours(8));

    private static BalanceResponse Snapshot(
        decimal total,
        bool isAvailable = true,
        string currency = "CNY",
        decimal granted = 0m,
        decimal toppedUp = 0m)
        => new(isAvailable, new[] { new BalanceInfo(currency, total, granted, toppedUp == 0m ? total : toppedUp) }, Now);

    [Fact]
    public void Resolve_NoDataAndNotRefreshing_IsLoadingThinking()
    {
        var state = PetStateResolver.Resolve(null, null, isRefreshing: false, isManualRefresh: false, "CNY", 10m);
        Assert.Equal(new PetViewState(PetStatus.Loading, PetAnimationState.Thinking), state);
    }

    [Fact]
    public void Resolve_NoDataWithError_IsError()
    {
        var state = PetStateResolver.Resolve(null, BalanceErrorKind.Network, false, false, "CNY", 10m);
        Assert.Equal(new PetViewState(PetStatus.Error, PetAnimationState.Error), state);
    }

    [Fact]
    public void Resolve_NormalBalance_IsIdle()
    {
        var state = PetStateResolver.Resolve(Snapshot(28.64m), null, false, false, "CNY", 10m);
        Assert.Equal(new PetViewState(PetStatus.Normal, PetAnimationState.Idle), state);
    }

    [Fact]
    public void Resolve_BelowThreshold_IsLow()
    {
        var state = PetStateResolver.Resolve(Snapshot(9.99m), null, false, false, "CNY", 10m);
        Assert.Equal(new PetViewState(PetStatus.Low, PetAnimationState.Low), state);
    }

    [Fact]
    public void Resolve_AtThreshold_IsNormal()
    {
        var state = PetStateResolver.Resolve(Snapshot(10m), null, false, false, "CNY", 10m);
        Assert.Equal(PetStatus.Normal, state.Status);
    }

    [Fact]
    public void Resolve_NotAvailable_IsLowRegardlessOfBalance()
    {
        var state = PetStateResolver.Resolve(Snapshot(100m, isAvailable: false), null, false, false, "CNY", 10m);
        Assert.Equal(new PetViewState(PetStatus.Low, PetAnimationState.Low), state);
    }

    [Fact]
    public void Resolve_ErrorWithExistingData_IsError()
    {
        var state = PetStateResolver.Resolve(Snapshot(28.64m), BalanceErrorKind.Timeout, false, false, "CNY", 10m);
        Assert.Equal(new PetViewState(PetStatus.Error, PetAnimationState.Error), state);
    }

    [Fact]
    public void Resolve_ManualRefreshOnNormalData_KeepsStatusButShowsThinking()
    {
        var state = PetStateResolver.Resolve(Snapshot(28.64m), null, isRefreshing: true, isManualRefresh: true, "CNY", 10m);
        Assert.Equal(PetStatus.Normal, state.Status);
        Assert.Equal(PetAnimationState.Thinking, state.Animation);
    }

    [Fact]
    public void Resolve_AutoRefreshOnNormalData_StaysIdle()
    {
        var state = PetStateResolver.Resolve(Snapshot(28.64m), null, isRefreshing: true, isManualRefresh: false, "CNY", 10m);
        Assert.Equal(new PetViewState(PetStatus.Normal, PetAnimationState.Idle), state);
    }

    [Fact]
    public void Resolve_InitialFetch_ShowsThinking()
    {
        var state = PetStateResolver.Resolve(null, null, isRefreshing: true, isManualRefresh: false, "CNY", 10m);
        Assert.Equal(new PetViewState(PetStatus.Loading, PetAnimationState.Thinking), state);
    }

    [Fact]
    public void Resolve_ManualRefreshWithNoData_IsLoadingThinking()
    {
        var state = PetStateResolver.Resolve(null, null, isRefreshing: true, isManualRefresh: true, "CNY", 10m);
        Assert.Equal(new PetViewState(PetStatus.Loading, PetAnimationState.Thinking), state);
    }

    [Fact]
    public void FindPrimary_FallsBackToFirstCurrencyWhenConfiguredIsMissing()
    {
        var snapshot = new BalanceResponse(true, new[]
        {
            new BalanceInfo("USD", 5m, 0m, 5m),
            new BalanceInfo("CNY", 30m, 0m, 30m)
        }, Now);

        Assert.Equal("USD", PetStateResolver.FindPrimary(snapshot, "EUR")!.Currency);
        Assert.Equal("CNY", PetStateResolver.FindPrimary(snapshot, "cny")!.Currency);
        Assert.Null(PetStateResolver.FindPrimary(null, "CNY"));
        Assert.Null(PetStateResolver.FindPrimary(new BalanceResponse(true, Array.Empty<BalanceInfo>(), Now), "CNY"));
    }

    [Fact]
    public void BuildTagText_CoversLoadingErrorNormalLowFormats()
    {
        Assert.Equal("…", PetStateResolver.BuildTagText(null, null, "CNY"));
        Assert.Equal("—", PetStateResolver.BuildTagText(null, BalanceErrorKind.InvalidApiKey, "CNY"));
        Assert.Equal("¥28.64", PetStateResolver.BuildTagText(Snapshot(28.64m, toppedUp: 28.64m), null, "CNY"));
        Assert.Equal("⚠ ¥28.64", PetStateResolver.BuildTagText(Snapshot(28.64m, toppedUp: 28.64m), BalanceErrorKind.Network, "CNY"));
        Assert.Equal("$5.00", PetStateResolver.BuildTagText(Snapshot(5m, currency: "USD", toppedUp: 5m), null, "USD"));
    }
}
