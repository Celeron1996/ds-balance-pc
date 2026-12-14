namespace DsBalancePet.Services;

/// <summary>
/// Named mutex + event so only one pet instance runs; launching again signals the existing
/// instance to show the pet and its details bubble.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\DsBalancePet.SingleInstance.v1";
    private const string ShowEventName = @"Local\DsBalancePet.ShowEvent.v1";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private Thread? _listener;
    private volatile bool _disposed;

    public bool IsFirstInstance { get; private set; }

    public bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        IsFirstInstance = createdNew;
        if (!createdNew)
        {
            _mutex.Dispose();
            _mutex = null;
        }
        return createdNew;
    }

    public void SignalExisting()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                using var showEvent = EventWaitHandle.OpenExisting(ShowEventName);
                showEvent.Set();
                return;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                Thread.Sleep(120);
            }
            catch (Exception)
            {
                return;
            }
        }
    }

    public void StartListening(Action onShowRequested)
    {
        if (!IsFirstInstance) return;

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _listener = new Thread(() =>
        {
            while (!_disposed)
            {
                bool signaled;
                try
                {
                    signaled = _showEvent.WaitOne(500);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception)
                {
                    break;
                }

                if (_disposed) break;
                if (!signaled) continue;
                try
                {
                    onShowRequested();
                }
                catch (Exception)
                {
                    // Ignore listener callback failures; the tray icon remains usable.
                }
            }
        })
        {
            IsBackground = true,
            Name = "DsBalancePet.SingleInstanceListener"
        };
        _listener.Start();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _showEvent?.Set(); } catch { /* ignore */ }
        try { _showEvent?.Dispose(); } catch { /* ignore */ }
        try
        {
            if (IsFirstInstance) _mutex?.ReleaseMutex();
        }
        catch { /* ignore */ }
        try { _mutex?.Dispose(); } catch { /* ignore */ }
    }
}
