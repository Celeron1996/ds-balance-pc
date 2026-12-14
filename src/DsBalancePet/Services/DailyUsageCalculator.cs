using DsBalancePet.Models;

namespace DsBalancePet.Services;

/// <summary>
/// Estimates today's spend from locally recorded balance snapshots.
/// Only balance drops between consecutive snapshots are counted; top-ups or grants (balance increases)
/// do not erase spend accumulated earlier in the day. The DeepSeek balance API has no usage endpoint,
/// so this value is explicitly an estimate.
/// </summary>
public static class DailyUsageCalculator
{
    public static decimal EstimateTodaySpend(IEnumerable<HistoryEntry>? entries, string? currency, DateTimeOffset nowLocal)
    {
        if (entries == null || string.IsNullOrWhiteSpace(currency)) return 0m;

        var offset = nowLocal.Offset;
        var localNow = nowLocal.ToOffset(offset);
        var dayStart = new DateTimeOffset(localNow.Year, localNow.Month, localNow.Day, 0, 0, 0, offset);
        var dayEnd = dayStart.AddDays(1);

        // points[0] is the latest pre-day baseline (if any), followed by today's snapshots in time order.
        var points = new List<Point>();
        foreach (var entry in entries.OrderBy(e => e.Timestamp))
        {
            var amount = entry.Balances?.FirstOrDefault(b =>
                string.Equals(b.Currency, currency.Trim(), StringComparison.OrdinalIgnoreCase));
            if (amount == null) continue;

            var time = entry.Timestamp.ToOffset(offset);
            if (time >= dayStart && time < dayEnd)
            {
                points.Add(new Point(time, amount.Total));
            }
            else if (time < dayStart)
            {
                if (points.Count == 0) points.Add(new Point(time, amount.Total));
                else points[0] = new Point(time, amount.Total);
            }
        }

        if (points.Count < 2) return 0m;

        // points[0] is either the last pre-day snapshot or today's first snapshot; either way it is
        // the starting balance, so every consecutive drop after it belongs to today's spend.
        decimal spend = 0m;
        for (var i = 1; i < points.Count; i++)
        {
            var drop = points[i - 1].Total - points[i].Total;
            if (drop > 0m) spend += drop;
        }

        return Math.Round(spend, 2, MidpointRounding.AwayFromZero);
    }

    private readonly record struct Point(DateTimeOffset Time, decimal Total);
}
