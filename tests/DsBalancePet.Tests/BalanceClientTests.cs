using DsBalancePet.Models;
using DsBalancePet.Services;
using Xunit;

namespace DsBalancePet.Tests;

public class BalanceClientTests
{
    private static readonly DateTimeOffset FetchedAt = new(2026, 12, 15, 9, 30, 0, TimeSpan.FromHours(8));

    [Fact]
    public void Parse_OfficialResponse_ParsesCnyBalance()
    {
        const string json = """
            {"is_available":true,"balance_infos":[{"currency":"CNY","total_balance":"28.64","granted_balance":"0.00","topped_up_balance":"28.64"}]}
            """;

        var result = BalanceClient.ParseBalanceResponse(json, FetchedAt);

        Assert.True(result.IsAvailable);
        Assert.Equal(FetchedAt, result.FetchedAt);
        var info = Assert.Single(result.BalanceInfos);
        Assert.Equal("CNY", info.Currency);
        Assert.Equal(28.64m, info.TotalBalance);
        Assert.Equal(0.00m, info.GrantedBalance);
        Assert.Equal(28.64m, info.ToppedUpBalance);
    }

    [Fact]
    public void Parse_MultipleCurrenciesAndNumericAmounts_ParsesAll()
    {
        const string json = """
            {"is_available":false,"balance_infos":[
              {"currency":"usd","total_balance":12.5,"granted_balance":2,"topped_up_balance":"10.50"},
              {"currency":"CNY","total_balance":"5.00","granted_balance":"1.00","topped_up_balance":"4.00"}
            ]}
            """;

        var result = BalanceClient.ParseBalanceResponse(json, FetchedAt);

        Assert.False(result.IsAvailable);
        Assert.Equal(2, result.BalanceInfos.Count);
        Assert.Equal("USD", result.BalanceInfos[0].Currency);
        Assert.Equal(12.5m, result.BalanceInfos[0].TotalBalance);
        Assert.Equal(2m, result.BalanceInfos[0].GrantedBalance);
        Assert.Equal(10.50m, result.BalanceInfos[0].ToppedUpBalance);
        Assert.Equal("CNY", result.BalanceInfos[1].Currency);
        Assert.Equal(5.00m, result.BalanceInfos[1].TotalBalance);
    }

    [Fact]
    public void Parse_MissingGrantedFields_DefaultsToZero()
    {
        const string json = """
            {"is_available":true,"balance_infos":[{"currency":"CNY","total_balance":"9.99"}]}
            """;

        var result = BalanceClient.ParseBalanceResponse(json, FetchedAt);

        var info = Assert.Single(result.BalanceInfos);
        Assert.Equal(9.99m, info.TotalBalance);
        Assert.Equal(0m, info.GrantedBalance);
        Assert.Equal(0m, info.ToppedUpBalance);
    }

    [Fact]
    public void Parse_EmptyBalanceArray_IsAccepted()
    {
        var result = BalanceClient.ParseBalanceResponse("""{"is_available":true,"balance_infos":[]}""", FetchedAt);
        Assert.Empty(result.BalanceInfos);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"balance_infos":[]}""")]
    [InlineData("""{"is_available":"yes","balance_infos":[]}""")]
    [InlineData("""{"is_available":true}""")]
    [InlineData("""{"is_available":true,"balance_infos":{}}""")]
    [InlineData("""{"is_available":true,"balance_infos":[{"total_balance":"1.00"}]}""")]
    [InlineData("""{"is_available":true,"balance_infos":[{"currency":"CNY"}]}""")]
    [InlineData("""{"is_available":true,"balance_infos":[{"currency":"CNY","total_balance":"abc"}]}""")]
    [InlineData("""{"is_available":true,"balance_infos":[{"currency":"","total_balance":"1.00"}]}""")]
    public void Parse_InvalidPayload_ThrowsBalanceParseException(string json)
    {
        Assert.Throws<BalanceParseException>(() => BalanceClient.ParseBalanceResponse(json, FetchedAt));
    }

    [Fact]
    public async Task Fetch_EmptyApiKey_ReturnsInvalidApiKeyWithoutNetworkCall()
    {
        using var client = new BalanceClient();
        var result = await client.FetchBalanceAsync("   ");

        Assert.False(result.Success);
        Assert.Equal(BalanceErrorKind.InvalidApiKey, result.ErrorKind);
        Assert.Null(result.Data);
        Assert.NotNull(result.ErrorMessage);
        Assert.True(result.CompletedAt > DateTimeOffset.MinValue);
    }
}
