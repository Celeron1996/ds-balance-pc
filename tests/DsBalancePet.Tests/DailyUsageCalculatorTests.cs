using DsBalancePet.Models;
using DsBalancePet.Services;
using Xunit;

namespace DsBalancePet.Tests;

public class DailyUsageCalculatorTests
{
    private static readonly TimeSpan Cst = TimeSpan.FromHours(8);
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, Cst);

    private static HistoryEntry Entry(DateTimeOffset time, decimal total, string currency = "CNY") => new()
    {
        Timestamp = time,
        IsAvailable = true,
        Balances = new List<BalanceAmounts> { new() { Currency = currency, Total = total } }
    };

    [Fact]
    public void Estimate_UsesLastPreDaySnapshotAsBaseline()
    {
        var entries = new[]
        {
            Entry(new DateTimeOffset(2026, 12, 14, 22, 0, 0, Cst), 30.00m),
            Entry(new DateTimeOffset(2026, 12, 14, 23, 59, 0, Cst), 30.00m),
            Entry(new DateTimeOffset(2026, 12, 15, 9, 0, 0, Cst), 29.20m)
        };

        Assert.Equal(0.80m, DailyUsageCalculator.EstimateTodaySpend(entries, "CNY", Now));
    }

    [Fact]
    public void Estimate_SumsDropsAndIgnoresTopUps()
    {
        var entries = new[]
        {
            Entry(new DateTimeOffset(2026, 12, 14, 23, 0, 0, Cst), 30.00m),
            Entry(new DateTimeOffset(2026, 12, 15, 8, 0, 0, Cst), 29.00m),   // -1.00
            Entry(new DateTimeOffset(2026, 12, 15, 8, 30, 0, Cst), 59.00m),  // +30.00 top-up, ignored
            Entry(new DateTimeOffset(2026, 12, 15, 9, 0, 0, Cst), 58.50m)    // -0.50
        };

        Assert.Equal(1.50m, DailyUsageCalculator.EstimateTodaySpend(entries, "CNY", Now));
    }

    [Fact]
    public void Estimate_WithoutBaseline_StartsCountingFromSecondSampleOfToday()
    {
        var entries = new[]
        {
            Entry(new DateTimeOffset(2026, 12, 15, 9, 0, 0, Cst), 30.00m),
            Entry(new DateTimeOffset(2026, 12, 15, 9, 30, 0, Cst), 29.50m),
            Entry(new DateTimeOffset(2026, 12, 15, 10, 0, 0, Cst), 29.00m)
        };

        Assert.Equal(1.00m, DailyUsageCalculator.EstimateTodaySpend(entries, "CNY", Now));
    }

    [Fact]
    public void Estimate_SingleSampleOfToday_IsZero()
    {
        var entries = new[] { Entry(new DateTimeOffset(2026, 12, 15, 9, 0, 0, Cst), 30.00m) };
        Assert.Equal(0m, DailyUsageCalculator.EstimateTodaySpend(entries, "CNY", Now));
    }

    [Fact]
    public void Estimate_NoEntries_IsZero()
    {
        Assert.Equal(0m, DailyUsageCalculator.EstimateTodaySpend(null, "CNY", Now));
        Assert.Equal(0m, DailyUsageCalculator.EstimateTodaySpend(Array.Empty<HistoryEntry>(), "CNY", Now));
        Assert.Equal(0m, DailyUsageCalculator.EstimateTodaySpend(Array.Empty<HistoryEntry>(), "", Now));
    }

    [Fact]
    public void Estimate_IgnoresOtherCurrencies()
    {
        var entries = new[]
        {
            Entry(new DateTimeOffset(2026, 12, 14, 23, 0, 0, Cst), 30.00m, "CNY"),
            Entry(new DateTimeOffset(2026, 12, 15, 8, 0, 0, Cst), 100.00m, "USD"),
            Entry(new DateTimeOffset(2026, 12, 15, 9, 0, 0, Cst), 29.25m, "CNY")
        };

        Assert.Equal(0.75m, DailyUsageCalculator.EstimateTodaySpend(entries, "CNY", Now));
    }

    [Fact]
    public void Estimate_OnlyPreDayDrops_NotCounted()
    {
        var entries = new[]
        {
            Entry(new DateTimeOffset(2026, 12, 14, 20, 0, 0, Cst), 35.00m),
            Entry(new DateTimeOffset(2026, 12, 14, 21, 0, 0, Cst), 30.00m),
            Entry(new DateTimeOffset(2026, 12, 15, 9, 0, 0, Cst), 29.50m)
        };

        Assert.Equal(0.50m, DailyUsageCalculator.EstimateTodaySpend(entries, "CNY", Now));
    }

    [Fact]
    public void Estimate_BalanceOnlyIncreases_IsZero()
    {
        var entries = new[]
        {
            Entry(new DateTimeOffset(2026, 12, 15, 9, 0, 0, Cst), 10.00m),
            Entry(new DateTimeOffset(2026, 12, 15, 9, 30, 0, Cst), 60.00m)
        };

        Assert.Equal(0m, DailyUsageCalculator.EstimateTodaySpend(entries, "CNY", Now));
    }

    [Fact]
    public void Estimate_ConvertedToNowOffset_HandlesDifferentStoredOffsets()
    {
        // Stored in UTC: 2026-12-14 16:00 UTC == 2026-12-15 00:00 +08:00 (today), and 15:00 UTC == 23:00 yesterday.
        var entries = new[]
        {
            Entry(new DateTimeOffset(2026, 12, 14, 15, 0, 0, TimeSpan.Zero), 30.00m),
            Entry(new DateTimeOffset(2026, 12, 14, 16, 0, 0, TimeSpan.Zero), 29.00m)
        };

        Assert.Equal(1.00m, DailyUsageCalculator.EstimateTodaySpend(entries, "CNY", Now));
    }
}
