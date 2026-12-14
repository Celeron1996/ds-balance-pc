namespace DsBalancePet.Models;

public sealed record BalanceInfo(
    string Currency,
    decimal TotalBalance,
    decimal GrantedBalance,
    decimal ToppedUpBalance);

public sealed record BalanceResponse(
    bool IsAvailable,
    IReadOnlyList<BalanceInfo> BalanceInfos,
    DateTimeOffset FetchedAt);

public enum BalanceErrorKind
{
    None,
    InvalidApiKey,
    RateLimited,
    Network,
    Timeout,
    Server,
    InvalidResponse,
    Unknown
}

public sealed record BalanceFetchResult(
    bool Success,
    BalanceResponse? Data,
    BalanceErrorKind ErrorKind,
    string? ErrorMessage,
    DateTimeOffset CompletedAt)
{
    public static BalanceFetchResult Ok(BalanceResponse data) =>
        new(true, data, BalanceErrorKind.None, null, data.FetchedAt);

    public static BalanceFetchResult Fail(BalanceErrorKind kind, string message, DateTimeOffset completedAt) =>
        new(false, null, kind, message, completedAt);
}
