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
    public void DetectBalanceTrend_NoPreviousOrNoCurrent_IsNone()
    {
        var current = Snapshot(28.64m, toppedUp: 28.64m);
        Assert.Equal(BalanceTrend.None, PetStateResolver.DetectBalanceTrend(null, current, "CNY"));
        Assert.Equal(BalanceTrend.None, PetStateResolver.DetectBalanceTrend(current, null, "CNY"));
    }

    [Fact]
    public void DetectBalanceTrend_DecreaseIncreaseAndEqual_AreClassified()
    {
        var previous = Snapshot(28.64m, toppedUp: 28.64m);
        var lower = Snapshot(26.98m, toppedUp: 26.98m);
        var higher = Snapshot(50.00m, toppedUp: 50.00m);
        var equal = Snapshot(28.64m, toppedUp: 28.64m);

        Assert.Equal(BalanceTrend.Decreased, PetStateResolver.DetectBalanceTrend(previous, lower, "CNY"));
        Assert.Equal(BalanceTrend.Increased, PetStateResolver.DetectBalanceTrend(previous, higher, "CNY"));
        Assert.Equal(BalanceTrend.None, PetStateResolver.DetectBalanceTrend(previous, equal, "CNY"));
    }

    [Fact]
    public void DetectBalanceTrend_ComparesTheConfiguredCurrency()
    {
        var previous = new BalanceResponse(true, new[]
        {
            new BalanceInfo("USD", 10m, 0m, 10m),
            new BalanceInfo("CNY", 30m, 0m, 30m)
        }, Now);
        var current = new BalanceResponse(true, new[]
        {
            new BalanceInfo("USD", 10m, 0m, 10m),
            new BalanceInfo("CNY", 29m, 0m, 29m)
        }, Now);

        Assert.Equal(BalanceTrend.Decreased, PetStateResolver.DetectBalanceTrend(previous, current, "CNY"));
        Assert.Equal(BalanceTrend.None, PetStateResolver.DetectBalanceTrend(previous, current, "USD"));
        // Unknown currency falls back to the first entry (USD), which did not change.
        Assert.Equal(BalanceTrend.None, PetStateResolver.DetectBalanceTrend(previous, current, "EUR"));
    }

    [Fact]
    public void DetectBalanceTrend_CurrencyMismatchOrMissingData_IsNone()
    {
        var usd = new BalanceResponse(true, new[] { new BalanceInfo("USD", 10m, 0m, 10m) }, Now);
        var cny = new BalanceResponse(true, new[] { new BalanceInfo("CNY", 5m, 0m, 5m) }, Now);
        var empty = new BalanceResponse(true, Array.Empty<BalanceInfo>(), Now);

        Assert.Equal(BalanceTrend.None, PetStateResolver.DetectBalanceTrend(usd, cny, "CNY"));
        Assert.Equal(BalanceTrend.None, PetStateResolver.DetectBalanceTrend(usd, empty, "CNY"));
        Assert.Equal(BalanceTrend.None, PetStateResolver.DetectBalanceTrend(empty, usd, "CNY"));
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
