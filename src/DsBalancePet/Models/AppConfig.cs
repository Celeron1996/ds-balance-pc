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

    /// <summary>
    /// Optional custom GIF overrides keyed by <see cref="PetAnimationState"/> name (e.g. "Idle").
    /// Values are absolute file paths; missing keys use the embedded default GIF.
    /// </summary>
    public Dictionary<string, string> CustomGifs { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public AppConfig Clone()
    {
        var clone = (AppConfig)MemberwiseClone();
        clone.CustomGifs = CustomGifs == null
            ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(CustomGifs, StringComparer.OrdinalIgnoreCase);
        return clone;
    }
}
