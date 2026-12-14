using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using DsBalancePet.Models;

namespace DsBalancePet.Services;

public sealed class BalanceParseException : Exception
{
    public BalanceParseException(string message) : base(message) { }
}

public sealed class BalanceClient : IDisposable
{
    public const string DefaultBaseUrl = "https://api.deepseek.com";

    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly string _balanceUrl;

    public BalanceClient(HttpClient? httpClient = null, string baseUrl = DefaultBaseUrl)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _ownsHttpClient = httpClient == null;
        _balanceUrl = baseUrl.TrimEnd('/') + "/user/balance";
    }

    public string BalanceUrl => _balanceUrl;

    public async Task<BalanceFetchResult> FetchBalanceAsync(string? apiKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return BalanceFetchResult.Fail(BalanceErrorKind.InvalidApiKey, "未配置 API Key", DateTimeOffset.Now);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _balanceUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var completedAt = DateTimeOffset.Now;

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return BalanceFetchResult.Fail(BalanceErrorKind.InvalidApiKey, "API Key 无效或无权限", completedAt);
            if ((int)response.StatusCode == 429)
                return BalanceFetchResult.Fail(BalanceErrorKind.RateLimited, "请求过于频繁（HTTP 429），稍后重试", completedAt);
            if (!response.IsSuccessStatusCode)
                return BalanceFetchResult.Fail(BalanceErrorKind.Server, $"服务返回 HTTP {(int)response.StatusCode}", completedAt);

            var data = ParseBalanceResponse(body, completedAt);
            return BalanceFetchResult.Ok(data);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException)
        {
            return BalanceFetchResult.Fail(BalanceErrorKind.Timeout, "请求超时", DateTimeOffset.Now);
        }
        catch (HttpRequestException ex)
        {
            return BalanceFetchResult.Fail(BalanceErrorKind.Network, "网络连接失败：" + ex.Message, DateTimeOffset.Now);
        }
        catch (BalanceParseException ex)
        {
            return BalanceFetchResult.Fail(BalanceErrorKind.InvalidResponse, "响应解析失败：" + ex.Message, DateTimeOffset.Now);
        }
        catch (Exception ex)
        {
            return BalanceFetchResult.Fail(BalanceErrorKind.Unknown, ex.Message, DateTimeOffset.Now);
        }
    }

    /// <summary>
    /// Parses the official DeepSeek <c>/user/balance</c> response:
    /// <code>
    /// {"is_available":true,"balance_infos":[{"currency":"CNY","total_balance":"28.64","granted_balance":"0.00","topped_up_balance":"28.64"}]}
    /// </code>
    /// </summary>
    public static BalanceResponse ParseBalanceResponse(string json, DateTimeOffset fetchedAt)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new BalanceParseException("响应为空");

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new BalanceParseException("不是有效的 JSON：" + ex.Message);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw new BalanceParseException("根节点不是对象");

            if (!root.TryGetProperty("is_available", out var availableElement) ||
                (availableElement.ValueKind != JsonValueKind.True && availableElement.ValueKind != JsonValueKind.False))
                throw new BalanceParseException("缺少 is_available 字段");

            if (!root.TryGetProperty("balance_infos", out var infosElement) || infosElement.ValueKind != JsonValueKind.Array)
                throw new BalanceParseException("缺少 balance_infos 字段");

            var infos = new List<BalanceInfo>();
            foreach (var item in infosElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                    throw new BalanceParseException("balance_infos 的条目不是对象");

                var currency = GetRequiredString(item, "currency").Trim().ToUpperInvariant();
                if (currency.Length == 0) throw new BalanceParseException("currency 为空");

                infos.Add(new BalanceInfo(
                    currency,
                    GetRequiredDecimal(item, "total_balance"),
                    GetOptionalDecimal(item, "granted_balance"),
                    GetOptionalDecimal(item, "topped_up_balance")));
            }

            return new BalanceResponse(availableElement.GetBoolean(), infos, fetchedAt);
        }
    }

    private static string GetRequiredString(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
            throw new BalanceParseException($"缺少 {name} 字段");
        return element.GetString() ?? string.Empty;
    }

    private static decimal GetRequiredDecimal(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var element)) throw new BalanceParseException($"缺少 {name} 字段");
        return ReadDecimal(element, name);
    }

    private static decimal GetOptionalDecimal(JsonElement obj, string name)
        => obj.TryGetProperty(name, out var element) ? ReadDecimal(element, name) : 0m;

    private static decimal ReadDecimal(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            if (decimal.TryParse(element.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
                return value;
            throw new BalanceParseException($"{name} 不是有效金额");
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out var number)) return number;
        throw new BalanceParseException($"{name} 不是有效金额");
    }

    public void Dispose()
    {
        if (_ownsHttpClient) _http.Dispose();
    }
}
