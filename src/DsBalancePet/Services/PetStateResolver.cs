using DsBalancePet.Models;

namespace DsBalancePet.Services;

public static class PetStateResolver
{
    public static BalanceInfo? FindPrimary(BalanceResponse? snapshot, string? currency)
    {
        if (snapshot == null || snapshot.BalanceInfos.Count == 0) return null;
        if (!string.IsNullOrWhiteSpace(currency))
        {
            var match = snapshot.BalanceInfos.FirstOrDefault(b =>
                string.Equals(b.Currency, currency.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match != null) return match;
        }
        return snapshot.BalanceInfos[0];
    }

    public static bool IsLow(BalanceResponse snapshot, string? currency, decimal threshold)
    {
        if (!snapshot.IsAvailable) return true;
        var primary = FindPrimary(snapshot, currency);
        return primary != null && primary.TotalBalance < threshold;
    }

    public static PetViewState Resolve(
        BalanceResponse? snapshot,
        BalanceErrorKind? lastError,
        bool isRefreshing,
        bool isManualRefresh,
        string? currency,
        decimal threshold)
    {
        // Manual refresh shows the "thinking" animation immediately; automatic polls stay silent.
        if (isRefreshing && isManualRefresh)
            return new PetViewState(ResolveStatus(snapshot, lastError, currency, threshold), PetAnimationState.Thinking);

        if (snapshot == null)
        {
            return lastError != null
                ? new PetViewState(PetStatus.Error, PetAnimationState.Error)
                : new PetViewState(PetStatus.Loading, PetAnimationState.Thinking);
        }

        if (lastError != null)
            return new PetViewState(PetStatus.Error, PetAnimationState.Error);

        return IsLow(snapshot, currency, threshold)
            ? new PetViewState(PetStatus.Low, PetAnimationState.Low)
            : new PetViewState(PetStatus.Normal, PetAnimationState.Idle);
    }

    public static PetStatus ResolveStatus(
        BalanceResponse? snapshot,
        BalanceErrorKind? lastError,
        string? currency,
        decimal threshold)
    {
        if (snapshot == null) return lastError != null ? PetStatus.Error : PetStatus.Loading;
        if (lastError != null) return PetStatus.Error;
        return IsLow(snapshot, currency, threshold) ? PetStatus.Low : PetStatus.Normal;
    }

    /// <summary>
    /// Compares the primary balance of two consecutive successful snapshots.
    /// Returns <see cref="BalanceTrend.None"/> when there is no previous snapshot, either snapshot has no
    /// usable balance, or the primary currency changed between snapshots.
    /// </summary>
    public static BalanceTrend DetectBalanceTrend(BalanceResponse? previous, BalanceResponse? current, string? currency)
    {
        if (previous == null || current == null) return BalanceTrend.None;
        var previousPrimary = FindPrimary(previous, currency);
        var currentPrimary = FindPrimary(current, currency);
        if (previousPrimary == null || currentPrimary == null) return BalanceTrend.None;
        if (!string.Equals(previousPrimary.Currency, currentPrimary.Currency, StringComparison.OrdinalIgnoreCase))
            return BalanceTrend.None;

        if (currentPrimary.TotalBalance < previousPrimary.TotalBalance) return BalanceTrend.Decreased;
        if (currentPrimary.TotalBalance > previousPrimary.TotalBalance) return BalanceTrend.Increased;
        return BalanceTrend.None;
    }

    public static string BuildTagText(BalanceResponse? snapshot, BalanceErrorKind? lastError, string? currency)
    {
        if (snapshot == null) return lastError != null ? "—" : "…";
        var primary = FindPrimary(snapshot, currency);
        if (primary == null) return "—";
        var text = CurrencyFormatter.FormatAmount(primary.Currency, primary.TotalBalance);
        return lastError != null ? "⚠ " + text : text;
    }
}
