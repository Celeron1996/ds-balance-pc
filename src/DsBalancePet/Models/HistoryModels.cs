namespace DsBalancePet.Models;

public sealed class BalanceAmounts
{
    public string Currency { get; set; } = "CNY";
    public decimal Total { get; set; }
    public decimal Granted { get; set; }
    public decimal ToppedUp { get; set; }
}

public sealed class HistoryEntry
{
    public DateTimeOffset Timestamp { get; set; }
    public bool IsAvailable { get; set; }
    public List<BalanceAmounts> Balances { get; set; } = new();

    public static HistoryEntry From(BalanceResponse response) => new()
    {
        Timestamp = response.FetchedAt,
        IsAvailable = response.IsAvailable,
        Balances = response.BalanceInfos.Select(b => new BalanceAmounts
        {
            Currency = b.Currency,
            Total = b.TotalBalance,
            Granted = b.GrantedBalance,
            ToppedUp = b.ToppedUpBalance
        }).ToList()
    };
}
