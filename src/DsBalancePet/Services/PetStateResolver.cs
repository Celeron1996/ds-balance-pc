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

    public static string BuildTagText(BalanceResponse? snapshot, BalanceErrorKind? lastError, string? currency)
    {
        if (snapshot == null) return lastError != null ? "—" : "…";
        var primary = FindPrimary(snapshot, currency);
        if (primary == null) return "—";
        var text = CurrencyFormatter.FormatAmount(primary.Currency, primary.TotalBalance);
        return lastError != null ? "⚠ " + text : text;
    }
}
