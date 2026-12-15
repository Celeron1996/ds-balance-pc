using DsBalancePet.Models;
using DsBalancePet.Services;
using Xunit;

namespace DsBalancePet.Tests;

public class BubblePresenterTests
{
    private static readonly TimeSpan Cst = TimeSpan.FromHours(8);
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, Cst);
    private static readonly DateTimeOffset SnapshotTime = new(2026, 12, 15, 9, 59, 30, Cst);

    private static BalanceResponse Snapshot(
        decimal total = 28.64m,
        decimal granted = 0m,
        decimal toppedUp = 28.64m,
        bool isAvailable = true,
        params BalanceInfo[] extra)
    {
        var infos = new List<BalanceInfo> { new("CNY", total, granted, toppedUp) };
        infos.AddRange(extra);
        return new BalanceResponse(isAvailable, infos, SnapshotTime);
    }

    private static BubbleContent Build(
        BalanceResponse? snapshot,
        BalanceErrorKind? lastError = null,
        string? lastErrorMessage = null,
        decimal threshold = 10m,
        decimal spend = 1.50m,
        DateTimeOffset? lastAttemptAt = null)
        => BubblePresenter.Build(
            snapshot, lastError, lastErrorMessage, "CNY", threshold, spend, "CNY",
            lastAttemptAt ?? SnapshotTime, Now);

    [Fact]
    public void Build_WithSnapshot_ShowsBreakdownSpendAndUpdateTime()
    {
        var content = Build(Snapshot());

        Assert.Equal("DeepSeek 余额", content.Title);
        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.KeyValue && r.Label == "总余额" && r.Value == "¥28.64" && !r.Warn);
        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.KeyValue && r.Label == "赠送余额" && r.Value == "¥0.00");
        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.KeyValue && r.Label == "充值余额" && r.Value == "¥28.64");
        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.KeyValue && r.Label == "今日消耗（估算）" && r.Value == "¥1.50");
        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.Note && r.Label.Contains("最后更新：09:59:30"));
        Assert.DoesNotContain(content.Rows, r => r.Kind == BubbleRowKind.Warning);
    }

    [Fact]
    public void Build_LowBalance_MarksTotalAndAddsWarning()
    {
        var content = Build(Snapshot(total: 5.00m, toppedUp: 5.00m), threshold: 10m);

        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.KeyValue && r.Label == "总余额" && r.Warn);
        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.Warning && r.Label.Contains("低于预警线"));
    }

    [Fact]
    public void Build_NotAvailable_AddsUnavailableWarning()
    {
        var content = Build(Snapshot(isAvailable: false));

        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.Warning && r.Label.Contains("账户当前不可用"));
    }

    [Fact]
    public void Build_WithoutDataAndWithError_ShowsFailure()
    {
        var content = Build(null, BalanceErrorKind.InvalidApiKey, "API Key 无效或无权限", lastAttemptAt: Now);

        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.Warning && r.Label.Contains("尚未获取到余额"));
        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.Warning && r.Label.Contains("更新失败：API Key 无效或无权限"));
        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.Note && r.Label.StartsWith("尝试时间"));
    }

    [Fact]
    public void Build_WithoutDataAndNoError_ShowsFetchingNoteAndWebsiteLink()
    {
        var content = Build(null);

        Assert.Equal(2, content.Rows.Count);
        Assert.Equal(BubbleRowKind.Note, content.Rows[0].Kind);
        Assert.Equal("正在获取余额…", content.Rows[0].Label);
        Assert.Equal(BubbleRowKind.Link, content.Rows[1].Kind);
        Assert.Equal(BubblePresenter.OfficialWebsiteLinkText, content.Rows[1].Label);
        Assert.Equal(BubblePresenter.OfficialWebsiteUrl, content.Rows[1].Value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Build_AlwaysIncludesOfficialWebsiteLinkAsLastRow(bool hasSnapshot)
    {
        var content = hasSnapshot
            ? Build(Snapshot())
            : Build(null, BalanceErrorKind.Network, "网络连接失败", lastAttemptAt: Now);

        var link = content.Rows[^1];
        Assert.Equal(BubbleRowKind.Link, link.Kind);
        Assert.Equal("访问 DeepSeek 官网 ↗", link.Label);
        Assert.Equal("https://www.deepseek.com/", link.Value);
    }

    [Fact]
    public void Build_WithSnapshotAndError_KeepsBalanceAndShowsUpdateFailure()
    {
        var content = Build(Snapshot(), BalanceErrorKind.Network, "网络连接失败", lastAttemptAt: Now);

        Assert.Contains(content.Rows, r => r.Label == "总余额" && r.Value == "¥28.64");
        Assert.Contains(content.Rows, r => r.Kind == BubbleRowKind.Warning && r.Label.Contains("更新失败：网络连接失败（尝试于 10:00:00）"));
    }

    [Fact]
    public void Build_ExtraCurrencies_AreListed()
    {
        var content = Build(Snapshot(extra: new BalanceInfo("USD", 5.5m, 0.5m, 5m)));

        Assert.Contains(content.Rows, r => r.Label == "USD 总余额" && r.Value == "$5.50（赠送 $0.50 / 充值 $5.00）");
    }

    [Fact]
    public void DescribeError_PrefersExplicitMessage()
    {
        Assert.Equal("自定义错误", BubblePresenter.DescribeError(BalanceErrorKind.Network, "自定义错误"));
        Assert.NotEmpty(BubblePresenter.DescribeError(BalanceErrorKind.Timeout, null));
        Assert.NotEmpty(BubblePresenter.DescribeError(BalanceErrorKind.Unknown, " "));
    }
}
