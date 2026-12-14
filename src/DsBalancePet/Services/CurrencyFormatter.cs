using System.Globalization;

namespace DsBalancePet.Services;

public static class CurrencyFormatter
{
    public static string Symbol(string? currency) => (currency ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "CNY" => "¥",
        "USD" => "$",
        "EUR" => "€",
        "GBP" => "£",
        "JPY" => "¥",
        "HKD" => "HK$",
        _ => string.IsNullOrWhiteSpace(currency) ? string.Empty : currency.Trim() + " "
    };

    public static string FormatAmount(string? currency, decimal amount)
        => Symbol(currency) + amount.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Truncate(string? text, int maxLength)
    {
        if (string.IsNullOrEmpty(text) || maxLength <= 0) return string.Empty;
        return text.Length <= maxLength ? text : text[..maxLength];
    }
}
