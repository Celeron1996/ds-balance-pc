using DsBalancePet.Models;

namespace DsBalancePet.Services;

/// <summary>
/// Serializes balance requests and raises FetchCompleted after every attempt.
/// FetchCompleted is raised on the caller's synchronization context when FetchAsync is awaited from the UI thread.
/// </summary>
public sealed class BalanceMonitor : IDisposable
{
    private readonly BalanceClient _client;
    private readonly Func<string?> _apiKeyProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _disposed;

    public BalanceMonitor(BalanceClient client, Func<string?> apiKeyProvider)
    {
        _client = client;
        _apiKeyProvider = apiKeyProvider;
    }

    public event Action<BalanceFetchResult, bool>? FetchCompleted;

    public async Task<BalanceFetchResult?> FetchAsync(bool manual, CancellationToken cancellationToken = default)
    {
        if (_disposed) return null;

        BalanceFetchResult result;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var apiKey = _apiKeyProvider();
            result = await _client.FetchBalanceAsync(apiKey, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }

        if (_disposed) return result;
        FetchCompleted?.Invoke(result, manual);
        return result;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gate.Dispose();
    }
}
