using System.Globalization;
using DsBalancePet.Models;

namespace DsBalancePet.Services;

public static class SettingsRules
{
    public const int MinPollIntervalSeconds = 15;
    public const int MaxPollIntervalSeconds = 3600;
    public const int MinPetSize = 100;
    public const int MaxPetSize = 400;
    public const int MinOpacityPercent = 20;
    public const int MaxOpacityPercent = 100;
    public const decimal MaxThreshold = 1_000_000m;

    public static int ClampOpacityPercent(int value)
        => Math.Clamp(value, MinOpacityPercent, MaxOpacityPercent);

    public static bool TryParsePollInterval(string? text, out int seconds)
        => int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds)
           && seconds >= MinPollIntervalSeconds && seconds <= MaxPollIntervalSeconds;

    public static bool TryParseThreshold(string? text, out decimal threshold)
        => decimal.TryParse(text?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out threshold)
           && threshold >= 0m && threshold <= MaxThreshold;

    public static AppConfig Normalize(AppConfig config)
    {
        var normalized = config.Clone();
        normalized.PollIntervalSeconds = Math.Clamp(normalized.PollIntervalSeconds, MinPollIntervalSeconds, MaxPollIntervalSeconds);
        normalized.PetSize = Math.Clamp(normalized.PetSize, MinPetSize, MaxPetSize);
        normalized.OpacityPercent = ClampOpacityPercent(normalized.OpacityPercent);
        normalized.LowBalanceThreshold = Math.Clamp(normalized.LowBalanceThreshold, 0m, MaxThreshold);
        var currency = normalized.Currency?.Trim().ToUpperInvariant();
        normalized.Currency = string.IsNullOrEmpty(currency) ? "CNY" : currency;

        // Keep only known animation states with non-empty paths; keys are stored in canonical enum form.
        var customGifs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (config.CustomGifs != null)
        {
            foreach (var pair in config.CustomGifs)
            {
                if (string.IsNullOrWhiteSpace(pair.Value)) continue;
                var state = Enum.GetNames<PetAnimationState>()
                    .FirstOrDefault(name => string.Equals(name, pair.Key?.Trim(), StringComparison.OrdinalIgnoreCase));
                if (state == null) continue;
                customGifs[state] = pair.Value.Trim();
            }
        }
        normalized.CustomGifs = customGifs;
        return normalized;
    }
}
