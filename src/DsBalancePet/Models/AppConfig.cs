namespace DsBalancePet.Models;

public sealed class AppConfig
{
    public string? ApiKeyProtected { get; set; }
    public int PollIntervalSeconds { get; set; } = 60;
    public decimal LowBalanceThreshold { get; set; } = 10m;
    public string Currency { get; set; } = "CNY";
    public int PetSize { get; set; } = 200;
    public int OpacityPercent { get; set; } = 100;
    public bool ShowBalanceTag { get; set; } = true;
    public bool AlwaysOnTop { get; set; } = true;
    public bool AutoStart { get; set; } = false;
    public double? PetLeft { get; set; }
    public double? PetTop { get; set; }

    public AppConfig Clone() => (AppConfig)MemberwiseClone();
}
