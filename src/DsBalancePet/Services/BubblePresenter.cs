using DsBalancePet.Models;

namespace DsBalancePet.Services;

/// <summary>
/// Builds the rows shown in the details bubble. Kept free of WPF types so it can be unit tested.
/// </summary>
public static class BubblePresenter
{
    public const string OfficialWebsiteUrl = "https://www.deepseek.com/";
    public const string OfficialWebsiteLinkText = "访问 DeepSeek 官网 ↗";

    public static BubbleContent Build(
        BalanceResponse? snapshot,
        BalanceErrorKind? lastError,
        string? lastErrorMessage,
        string configuredCurrency,
        decimal lowThreshold,
        decimal todaySpend,
        string displayCurrency,
        DateTimeOffset? lastAttemptAt,
        DateTimeOffset nowLocal)
    {
        var rows = new List<BubbleRow>();

        if (snapshot == null)
        {
            if (lastError != null)
            {
                rows.Add(new BubbleRow("尚未获取到余额", string.Empty, BubbleRowKind.Warning));
                rows.Add(new BubbleRow($"更新失败：{DescribeError(lastError.Value, lastErrorMessage)}", string.Empty, BubbleRowKind.Warning));
                if (lastAttemptAt != null)
                    rows.Add(new BubbleRow($"尝试时间：{FormatTime(lastAttemptAt.Value, nowLocal)}", string.Empty, BubbleRowKind.Note));
            }
            else
            {
                rows.Add(new BubbleRow("正在获取余额…", string.Empty, BubbleRowKind.Note));
            }
            rows.Add(WebsiteLinkRow());
            return new BubbleContent("DeepSeek 余额", rows);
        }

        var primary = PetStateResolver.FindPrimary(snapshot, configuredCurrency);
        if (primary != null)
        {
            var low = !snapshot.IsAvailable || primary.TotalBalance < lowThreshold;
            rows.Add(new BubbleRow("总余额", CurrencyFormatter.FormatAmount(primary.Currency, primary.TotalBalance), BubbleRowKind.KeyValue, low));
            rows.Add(new BubbleRow("赠送余额", CurrencyFormatter.FormatAmount(primary.Currency, primary.GrantedBalance)));
            rows.Add(new BubbleRow("充值余额", CurrencyFormatter.FormatAmount(primary.Currency, primary.ToppedUpBalance)));
        }

        foreach (var other in snapshot.BalanceInfos)
        {
            if (primary != null && ReferenceEquals(other, primary)) continue;
            rows.Add(new BubbleRow(
                $"{other.Currency} 总余额",
                $"{CurrencyFormatter.FormatAmount(other.Currency, other.TotalBalance)}（赠送 {CurrencyFormatter.FormatAmount(other.Currency, other.GrantedBalance)} / 充值 {CurrencyFormatter.FormatAmount(other.Currency, other.ToppedUpBalance)}）"));
        }

        rows.Add(new BubbleRow("今日消耗（估算）", CurrencyFormatter.FormatAmount(displayCurrency, todaySpend)));

        if (!snapshot.IsAvailable)
            rows.Add(new BubbleRow("账户当前不可用（余额不足或受限），请尽快充值。", string.Empty, BubbleRowKind.Warning));
        else if (primary != null && primary.TotalBalance < lowThreshold)
            rows.Add(new BubbleRow($"余额低于预警线 {CurrencyFormatter.FormatAmount(primary.Currency, lowThreshold)}，请及时充值。", string.Empty, BubbleRowKind.Warning));

        if (lastError != null)
        {
            var attempt = lastAttemptAt != null ? $"（尝试于 {FormatTime(lastAttemptAt.Value, nowLocal)}）" : string.Empty;
            rows.Add(new BubbleRow($"更新失败：{DescribeError(lastError.Value, lastErrorMessage)}{attempt}", string.Empty, BubbleRowKind.Warning));
        }

        rows.Add(new BubbleRow($"最后更新：{FormatTime(snapshot.FetchedAt, nowLocal)}", string.Empty, BubbleRowKind.Note));
        rows.Add(new BubbleRow("今日消耗按余额变化估算，充值或赠送不计入消耗。", string.Empty, BubbleRowKind.Note));
        rows.Add(WebsiteLinkRow());

        return new BubbleContent("DeepSeek 余额", rows);
    }

    private static BubbleRow WebsiteLinkRow()
        => new(OfficialWebsiteLinkText, OfficialWebsiteUrl, BubbleRowKind.Link);

    public static string DescribeError(BalanceErrorKind kind, string? message)
    {
        if (!string.IsNullOrWhiteSpace(message)) return message!;
        return kind switch
        {
            BalanceErrorKind.InvalidApiKey => "API Key 无效或未配置",
            BalanceErrorKind.RateLimited => "请求过于频繁",
            BalanceErrorKind.Network => "网络连接失败",
            BalanceErrorKind.Timeout => "请求超时",
            BalanceErrorKind.Server => "服务暂时不可用",
            BalanceErrorKind.InvalidResponse => "响应格式异常",
            _ => "未知错误"
        };
    }

    private static string FormatTime(DateTimeOffset time, DateTimeOffset nowLocal)
    {
        var t = time.ToOffset(nowLocal.Offset);
        var n = nowLocal.ToOffset(nowLocal.Offset);
        return t.Date == n.Date ? t.ToString("HH:mm:ss") : t.ToString("MM-dd HH:mm:ss");
    }
}
