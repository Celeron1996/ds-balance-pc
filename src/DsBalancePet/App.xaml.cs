using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using DsBalancePet.Models;
using DsBalancePet.Services;
using DsBalancePet.Views;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace DsBalancePet;

public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private ConfigStore? _configStore;
    private HistoryStore? _historyStore;
    private StartupManager? _startupManager;
    private BalanceClient? _balanceClient;
    private BalanceMonitor? _monitor;
    private MainWindow? _mainWindow;
    private BubbleWindow? _bubbleWindow;
    private WinForms.NotifyIcon? _trayIcon;
    private WinForms.ContextMenuStrip? _trayMenu;
    private WinForms.ToolStripMenuItem? _trayDetailsItem;
    private WinForms.ToolStripMenuItem? _trayRefreshItem;
    private WinForms.ToolStripMenuItem? _traySettingsItem;
    private WinForms.ToolStripMenuItem? _trayTopmostItem;
    private WinForms.ToolStripMenuItem? _trayAutoStartItem;
    private WinForms.ToolStripMenuItem? _trayTogglePetItem;
    private WinForms.ToolStripMenuItem? _trayExitItem;
    private Drawing.Icon? _trayIconHandle;
    private bool _ownsTrayIconHandle;
    private DispatcherTimer? _pollTimer;
    private readonly CancellationTokenSource _lifetimeCts = new();

    private AppConfig _config = new();
    private BalanceResponse? _snapshot;
    private BalanceErrorKind? _lastError;
    private string? _lastErrorMessage;
    private DateTimeOffset? _lastAttemptAt;
    private bool _isRefreshing;
    private bool _isManualRefreshing;
    private bool _isExiting;
    private bool _bubbleVisible;
    private bool _settingsOpen;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new SingleInstance();
        if (!_singleInstance.TryAcquire())
        {
            _singleInstance.SignalExisting();
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _configStore = new ConfigStore();
        _config = _configStore.Load();
        _historyStore = new HistoryStore(_configStore.BaseDirectory);
        _historyStore.Prune(DateTimeOffset.Now);
        _startupManager = new StartupManager();
        var apiBaseOverride = Environment.GetEnvironmentVariable("DSBALANCEPET_API_BASE");
        _balanceClient = new BalanceClient(baseUrl: string.IsNullOrWhiteSpace(apiBaseOverride)
            ? BalanceClient.DefaultBaseUrl
            : apiBaseOverride.Trim());
        _monitor = new BalanceMonitor(_balanceClient, ResolveApiKey);
        _monitor.FetchCompleted += OnFetchCompleted;

        _mainWindow = new MainWindow();
        _mainWindow.ApplyConfig(_config);
        _mainWindow.RestoreOrInitPosition(_config);
        _mainWindow.PetClicked += OnPetClicked;
        _mainWindow.DetailsRequested += ShowPetAndBubble;
        _mainWindow.PositionCommitted += OnPetPositionCommitted;
        _mainWindow.MenuOpening += SyncMenuChecks;
        _mainWindow.RefreshRequested += () => _ = RefreshAsync(manual: true);
        _mainWindow.SettingsRequested += OpenSettings;
        _mainWindow.TopmostToggled += SetAlwaysOnTop;
        _mainWindow.AutoStartToggled += SetAutoStart;
        _mainWindow.HideRequested += HidePet;
        _mainWindow.ExitRequested += ExitApplication;
        _mainWindow.WindowDeactivated += OnMainWindowDeactivated;
        _mainWindow.Closing += OnMainWindowClosing;

        _bubbleWindow = new BubbleWindow();
        _bubbleWindow.ApplyOpacityPercent(_config.OpacityPercent);
        _bubbleWindow.Deactivated += (_, _) => OnBubbleDeactivated();

        _pollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(_config.PollIntervalSeconds)
        };
        _pollTimer.Tick += OnPollTimerTick;

        _mainWindow.Show();
        _bubbleWindow.Owner = _mainWindow;
        CreateTrayIcon();
        _singleInstance.StartListening(() => Dispatcher.BeginInvoke(new Action(ShowPetAndBubble)));

        UpdateVisualState();
        _pollTimer.Start();
        _ = RefreshAsync(manual: false);

        if (string.IsNullOrEmpty(ResolveApiKey()))
        {
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                if (!_isExiting) OpenSettings();
            }));
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _pollTimer?.Stop(); } catch { /* ignore */ }
        try { _lifetimeCts.Cancel(); } catch { /* ignore */ }
        try { _bubbleWindow?.Close(); } catch { /* ignore */ }

        if (_trayIcon != null)
        {
            try
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            catch { /* ignore */ }
            _trayIcon = null;
        }

        if (_ownsTrayIconHandle)
        {
            try { _trayIconHandle?.Dispose(); } catch { /* ignore */ }
        }
        _trayIconHandle = null;

        try { _monitor?.Dispose(); } catch { /* ignore */ }
        try { _balanceClient?.Dispose(); } catch { /* ignore */ }
        try { _singleInstance?.Dispose(); } catch { /* ignore */ }
        _lifetimeCts.Dispose();

        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        MessageBox.Show(
            "发生未处理的错误：" + e.Exception.Message,
            "DeepSeek 余额桌宠",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    // ---------------------------------------------------------------- tray

    private void CreateTrayIcon()
    {
        _trayMenu = new WinForms.ContextMenuStrip();

        _trayDetailsItem = new WinForms.ToolStripMenuItem("余额详情");
        _trayDetailsItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(ShowPetAndBubble));
        _trayRefreshItem = new WinForms.ToolStripMenuItem("立即刷新");
        _trayRefreshItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() => _ = RefreshAsync(manual: true)));
        _traySettingsItem = new WinForms.ToolStripMenuItem("设置...");
        _traySettingsItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(OpenSettings));

        _trayTopmostItem = new WinForms.ToolStripMenuItem("始终置顶") { CheckOnClick = false };
        _trayTopmostItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() => SetAlwaysOnTop(!_config.AlwaysOnTop)));
        _trayAutoStartItem = new WinForms.ToolStripMenuItem("开机自启") { CheckOnClick = false };
        _trayAutoStartItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() => SetAutoStart(!SafeIsAutoStartEnabled())));

        _trayTogglePetItem = new WinForms.ToolStripMenuItem("隐藏桌宠");
        _trayTogglePetItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_mainWindow?.IsVisible == true) HidePet();
            else ShowPet();
        }));

        _trayExitItem = new WinForms.ToolStripMenuItem("退出");
        _trayExitItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(ExitApplication));

        _trayMenu.Items.AddRange(new WinForms.ToolStripItem[]
        {
            _trayDetailsItem,
            _trayRefreshItem,
            _traySettingsItem,
            new WinForms.ToolStripSeparator(),
            _trayTopmostItem,
            _trayAutoStartItem,
            _trayTogglePetItem,
            new WinForms.ToolStripSeparator(),
            _trayExitItem
        });
        _trayMenu.Opening += (_, _) => Dispatcher.BeginInvoke(new Action(SyncMenuChecks));

        try
        {
            var resource = GetResourceStream(AssetCatalog.IconUri);
            if (resource?.Stream != null)
            {
                using var stream = resource.Stream;
                _trayIconHandle = new Drawing.Icon(stream, WinForms.SystemInformation.SmallIconSize);
                _ownsTrayIconHandle = true;
            }
        }
        catch (Exception)
        {
            _trayIconHandle = null;
            _ownsTrayIconHandle = false;
        }

        if (_trayIconHandle == null) _trayIconHandle = Drawing.SystemIcons.Application;

        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = _trayIconHandle,
            Text = "DeepSeek 余额桌宠",
            Visible = true,
            ContextMenuStrip = _trayMenu
        };
        _trayIcon.MouseClick += OnTrayMouseClick;
    }

    private void OnTrayMouseClick(object? sender, WinForms.MouseEventArgs e)
    {
        if (e.Button != WinForms.MouseButtons.Left) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_mainWindow?.IsVisible != true) ShowPetAndBubble();
            else ToggleBubble();
        }));
    }

    // ---------------------------------------------------------------- windows

    private void ShowPet()
    {
        if (_mainWindow == null) return;
        if (!_mainWindow.IsVisible) _mainWindow.Show();
        _mainWindow.Activate();
        SyncMenuChecks();
    }

    private void ShowPetAndBubble()
    {
        ShowPet();
        ShowBubble();
    }

    private void HidePet()
    {
        HideBubble();
        _mainWindow?.Hide();
        _bubbleVisible = false;
        SyncMenuChecks();
    }

    private void ToggleBubble()
    {
        if (_bubbleVisible) HideBubble();
        else ShowBubble();
    }

    private void ShowBubble()
    {
        if (_bubbleWindow == null || _mainWindow == null || !_mainWindow.IsVisible) return;
        _bubbleWindow.UpdateContent(BuildBubbleContent());
        _bubbleWindow.Show();
        _bubbleWindow.UpdateLayout();
        _bubbleVisible = true;
        PositionBubble();
    }

    private void HideBubble()
    {
        if (!_bubbleVisible) return;
        _bubbleVisible = false;
        try { _bubbleWindow?.Hide(); } catch { /* ignore */ }
    }

    private void OnMainWindowDeactivated()
    {
        // Clicking the interactive bubble activates it and deactivates the pet window;
        // keep the bubble open in that case and hide it only when focus moved elsewhere.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (_isExiting || !_bubbleVisible) return;
            if (_bubbleWindow?.IsActive == true) return;
            HideBubble();
        }));
    }

    private void OnBubbleDeactivated()
    {
        // Clicking the pet activates the main window just before the click toggles the bubble,
        // so leave the bubble alone when the pet window became active (PetClicked decides).
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (_isExiting || !_bubbleVisible) return;
            if (_mainWindow?.IsActive == true) return;
            if (_bubbleWindow?.IsActive == true) return;
            HideBubble();
        }));
    }

    private void PositionBubble()
    {
        if (_bubbleWindow == null || _mainWindow == null) return;

        _bubbleWindow.UpdateLayout();
        var bubbleWidth = _bubbleWindow.ActualWidth;
        var bubbleHeight = _bubbleWindow.ActualHeight;
        if (bubbleWidth <= 0 || bubbleHeight <= 0) return;

        var virtualLeft = SystemParameters.VirtualScreenLeft;
        var virtualTop = SystemParameters.VirtualScreenTop;
        var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
        var virtualBottom = virtualTop + SystemParameters.VirtualScreenHeight;

        var petLeft = _mainWindow.Left;
        var petTop = _mainWindow.Top;
        var petWidth = _mainWindow.ActualWidth;
        var petHeight = _mainWindow.ActualHeight;

        var x = petLeft + (petWidth - bubbleWidth) / 2;
        var y = petTop - bubbleHeight + 10;
        if (y < virtualTop + 4) y = petTop + petHeight - 10;

        x = ClampCoordinate(x, virtualLeft + 4, virtualRight - bubbleWidth - 4);
        y = ClampCoordinate(y, virtualTop + 4, virtualBottom - bubbleHeight - 4);

        _bubbleWindow.Left = x;
        _bubbleWindow.Top = y;
    }

    private static double ClampCoordinate(double value, double min, double max)
        => max < min ? min : Math.Max(min, Math.Min(value, max));

    private void OnPetClicked()
    {
        ToggleBubble();
    }

    private void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_isExiting) return;
        e.Cancel = true;
        Dispatcher.BeginInvoke(new Action(HidePet));
    }

    private void OnPetPositionCommitted(double left, double top)
    {
        _config.PetLeft = left;
        _config.PetTop = top;
        HideBubble();
        SaveConfigQuietly();
    }

    // ---------------------------------------------------------------- settings

    private void OpenSettings()
    {
        if (_settingsOpen || _isExiting) return;
        _settingsOpen = true;
        try
        {
            HideBubble();
            var hasEnvKey = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY"));
            var existingKey = ResolveApiKey();
            var dialog = new SettingsWindow(_config.Clone(), existingKey, hasEnvKey, _balanceClient!)
            {
                Owner = _mainWindow?.IsVisible == true ? _mainWindow : null
            };

            if (dialog.ShowDialog() == true && dialog.SavedConfig != null)
            {
                _config = dialog.SavedConfig;
                ApplyConfigAfterSettings();
            }
        }
        finally
        {
            _settingsOpen = false;
        }
    }

    private void ApplyConfigAfterSettings()
    {
        SaveConfigQuietly(showError: true);

        if (_pollTimer != null)
            _pollTimer.Interval = TimeSpan.FromSeconds(_config.PollIntervalSeconds);

        _mainWindow?.ApplyConfig(_config);
        _mainWindow?.EnsureOnScreen();
        _bubbleWindow?.ApplyOpacityPercent(_config.OpacityPercent);

        try
        {
            _startupManager?.SetEnabled(_config.AutoStart);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "设置开机自启失败：" + ex.Message,
                "DeepSeek 余额桌宠",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        _config.AutoStart = SafeIsAutoStartEnabled();
        SaveConfigQuietly();
        SyncMenuChecks();
        UpdateVisualState();
        _ = RefreshAsync(manual: true);
    }

    private void SetAlwaysOnTop(bool enabled)
    {
        _config.AlwaysOnTop = enabled;
        _mainWindow?.ApplyConfig(_config);
        SaveConfigQuietly();
        SyncMenuChecks();
    }

    private void SetAutoStart(bool enabled)
    {
        try
        {
            _startupManager?.SetEnabled(enabled);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "设置开机自启失败：" + ex.Message,
                "DeepSeek 余额桌宠",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        _config.AutoStart = SafeIsAutoStartEnabled();
        SaveConfigQuietly();
        SyncMenuChecks();
    }

    private bool SafeIsAutoStartEnabled()
    {
        try
        {
            return _startupManager?.IsEnabled() ?? false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private bool SaveConfigQuietly(bool showError = false)
    {
        try
        {
            _configStore?.Save(_config);
            return true;
        }
        catch (Exception ex)
        {
            if (showError)
            {
                MessageBox.Show(
                    "保存配置失败：" + ex.Message,
                    "DeepSeek 余额桌宠",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            return false;
        }
    }

    private string? ResolveApiKey()
    {
        var envKey = Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY");
        if (!string.IsNullOrWhiteSpace(envKey)) return envKey.Trim();
        var stored = SecretProtector.Unprotect(_config.ApiKeyProtected);
        return string.IsNullOrWhiteSpace(stored) ? null : stored.Trim();
    }

    // ---------------------------------------------------------------- polling

    private async void OnPollTimerTick(object? sender, EventArgs e)
    {
        if (_isExiting) return;
        if (_isRefreshing || _isManualRefreshing) return;
        await RefreshAsync(manual: false);
    }

    private async Task RefreshAsync(bool manual)
    {
        if (_isExiting || _monitor == null) return;

        if (manual)
        {
            if (_isManualRefreshing) return;
            _isManualRefreshing = true;
        }
        else
        {
            if (_isRefreshing || _isManualRefreshing) return;
            _isRefreshing = true;
        }

        UpdateVisualState();
        try
        {
            await _monitor.FetchAsync(manual, _lifetimeCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Application is shutting down.
        }
        catch (Exception ex)
        {
            _lastError = BalanceErrorKind.Unknown;
            _lastErrorMessage = ex.Message;
            _lastAttemptAt = DateTimeOffset.Now;
        }
        finally
        {
            if (!_isExiting)
            {
                _isRefreshing = false;
                _isManualRefreshing = false;
                UpdateVisualState();
            }
        }
    }

    private void OnFetchCompleted(BalanceFetchResult result, bool manual)
    {
        if (_isExiting) return;
        _lastAttemptAt = result.CompletedAt;

        if (result.Success && result.Data != null)
        {
            var trend = PetStateResolver.DetectBalanceTrend(_snapshot, result.Data, _config.Currency);
            _snapshot = result.Data;
            _lastError = null;
            _lastErrorMessage = null;
            _historyStore?.Add(result.Data, result.CompletedAt);
            UpdateVisualState();

            // A balance change is the most informative event, so it takes priority over the generic
            // "manual refresh succeeded" animation. The transient GIF then settles back into the base state.
            if (trend == BalanceTrend.Decreased)
            {
                _mainWindow?.PlayTransient(
                    PetAnimationState.BalanceDown,
                    AssetCatalog.GetTransientDurationMs(_config, PetAnimationState.BalanceDown));
            }
            else if (trend == BalanceTrend.Increased)
            {
                _mainWindow?.PlayTransient(
                    PetAnimationState.BalanceUp,
                    AssetCatalog.GetTransientDurationMs(_config, PetAnimationState.BalanceUp));
            }
            else if (manual)
            {
                var baseState = PetStateResolver.Resolve(
                    _snapshot, null, isRefreshing: false, isManualRefresh: false,
                    _config.Currency, _config.LowBalanceThreshold);
                if (baseState.Status == PetStatus.Normal)
                    _mainWindow?.PlayTransient(
                        PetAnimationState.Success,
                        AssetCatalog.GetTransientDurationMs(_config, PetAnimationState.Success));
            }
        }
        else
        {
            _lastError = result.ErrorKind == BalanceErrorKind.None ? BalanceErrorKind.Unknown : result.ErrorKind;
            _lastErrorMessage = result.ErrorMessage ?? "未知错误";
            UpdateVisualState();
        }
    }

    // ---------------------------------------------------------------- presentation

    private void UpdateVisualState()
    {
        if (_mainWindow == null) return;

        var state = PetStateResolver.Resolve(
            _snapshot,
            _lastError,
            _isRefreshing || _isManualRefreshing,
            _isManualRefreshing,
            _config.Currency,
            _config.LowBalanceThreshold);
        var tagText = PetStateResolver.BuildTagText(_snapshot, _lastError, _config.Currency);
        _mainWindow.ApplyViewState(state, tagText);

        UpdateBubble();
        UpdateTray();
    }

    private BubbleContent BuildBubbleContent()
    {
        var displayCurrency = _snapshot != null
            ? PetStateResolver.FindPrimary(_snapshot, _config.Currency)?.Currency ?? _config.Currency
            : _config.Currency;
        var spend = DailyUsageCalculator.EstimateTodaySpend(
            _historyStore?.GetEntries(),
            displayCurrency,
            DateTimeOffset.Now);

        return BubblePresenter.Build(
            _snapshot,
            _lastError,
            _lastErrorMessage,
            _config.Currency,
            _config.LowBalanceThreshold,
            spend,
            displayCurrency,
            _lastAttemptAt,
            DateTimeOffset.Now);
    }

    private void UpdateBubble()
    {
        if (_bubbleWindow == null) return;
        _bubbleWindow.UpdateContent(BuildBubbleContent());
        if (_bubbleVisible) PositionBubble();
    }

    private void UpdateTray()
    {
        if (_trayIcon == null) return;
        _trayIcon.Text = CurrencyFormatter.Truncate(BuildTrayTooltip(), 63);
        SyncMenuChecks();
    }

    private string BuildTrayTooltip()
    {
        const string name = "DeepSeek 余额桌宠";
        if (_snapshot != null)
        {
            var primary = PetStateResolver.FindPrimary(_snapshot, _config.Currency);
            var amount = primary != null
                ? CurrencyFormatter.FormatAmount(primary.Currency, primary.TotalBalance)
                : "—";
            var updated = _snapshot.FetchedAt.ToLocalTime().ToString("HH:mm");
            if (_lastError != null)
                return $"{name}\n余额 {amount}（更新失败，上次成功 {updated}）";
            return $"{name}\n余额 {amount}（{updated} 更新）";
        }

        if (_lastError != null)
            return $"{name}\n未获取到余额：{BubblePresenter.DescribeError(_lastError.Value, _lastErrorMessage)}";
        return $"{name}\n正在获取余额…";
    }

    private void SyncMenuChecks()
    {
        var topmost = _config.AlwaysOnTop;
        var autoStart = SafeIsAutoStartEnabled();
        var petVisible = _mainWindow?.IsVisible ?? false;

        _mainWindow?.UpdateMenuState(topmost, autoStart);

        if (_trayTopmostItem != null) _trayTopmostItem.Checked = topmost;
        if (_trayAutoStartItem != null) _trayAutoStartItem.Checked = autoStart;
        if (_trayTogglePetItem != null) _trayTogglePetItem.Text = petVisible ? "隐藏桌宠" : "显示桌宠";
    }

    private void ExitApplication()
    {
        if (_isExiting) return;
        _isExiting = true;
        HideBubble();
        try { _pollTimer?.Stop(); } catch { /* ignore */ }
        try { _lifetimeCts.Cancel(); } catch { /* ignore */ }
        try { _mainWindow?.Close(); } catch { /* ignore */ }
        Shutdown();
    }
}
