using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DsBalancePet.Models;
using DsBalancePet.Services;

namespace DsBalancePet.Views;

public partial class SettingsWindow : Window
{
    private static readonly SolidColorBrush ErrorBrush = Freeze(Color.FromRgb(0xDC, 0x26, 0x26));
    private static readonly SolidColorBrush SuccessBrush = Freeze(Color.FromRgb(0x15, 0x80, 0x3D));
    private static readonly SolidColorBrush NeutralBrush = Freeze(Color.FromRgb(0x4B, 0x55, 0x63));
    private static readonly SolidColorBrush RowNameBrush = Freeze(Color.FromRgb(0x37, 0x41, 0x51));
    private static readonly SolidColorBrush RowSourceBrush = Freeze(Color.FromRgb(0x4B, 0x55, 0x63));

    private static readonly (PetAnimationState State, string Name, string Hint)[] GifScenarios =
    {
        (PetAnimationState.Idle, "待机", "正常状态，循环播放"),
        (PetAnimationState.Thinking, "思考 / 刷新中", "首次加载或手动刷新中"),
        (PetAnimationState.Low, "低余额预警", "余额低于阈值或账户不可用"),
        (PetAnimationState.Error, "请求出错", "Key 无效、断网、接口异常"),
        (PetAnimationState.Success, "手动刷新成功", "手动刷新成功且余额未变"),
        (PetAnimationState.Click, "点击桌宠", "点击桌宠或标签时播放一次"),
        (PetAnimationState.BalanceDown, "余额减少", "余额比上次减少时播放一次"),
        (PetAnimationState.BalanceUp, "余额增加", "余额比上次增加时播放一次")
    };

    private readonly AppConfig _original;
    private readonly BalanceClient _balanceClient;
    private readonly string? _existingApiKey;
    private readonly CancellationTokenSource _testCts = new();
    private readonly Dictionary<string, string> _pendingCustomGifs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<PetAnimationState, TextBlock> _gifSourceLabels = new();
    private readonly Dictionary<PetAnimationState, Button> _gifResetButtons = new();

    public SettingsWindow(AppConfig config, string? existingApiKey, bool hasEnvKey, BalanceClient balanceClient)
    {
        InitializeComponent();

        _original = config;
        _existingApiKey = existingApiKey;
        _balanceClient = balanceClient;

        PollIntervalBox.Text = config.PollIntervalSeconds.ToString(CultureInfo.InvariantCulture);
        ThresholdBox.Text = config.LowBalanceThreshold.ToString("0.##", CultureInfo.InvariantCulture);

        PetSizeSlider.ValueChanged += OnPetSizeChanged;
        PetSizeSlider.Value = Math.Clamp(config.PetSize, SettingsRules.MinPetSize, SettingsRules.MaxPetSize);
        UpdatePetSizeLabel();

        OpacitySlider.ValueChanged += OnOpacityChanged;
        OpacitySlider.Value = SettingsRules.ClampOpacityPercent(config.OpacityPercent);
        UpdateOpacityLabel();

        CurrencyBox.Items.Add("CNY");
        if (!CurrencyBox.Items.Contains("USD")) CurrencyBox.Items.Add("USD");
        if (!string.IsNullOrWhiteSpace(config.Currency) && !CurrencyBox.Items.Contains(config.Currency))
            CurrencyBox.Items.Add(config.Currency);
        CurrencyBox.SelectedItem = config.Currency;

        TopmostCheck.IsChecked = config.AlwaysOnTop;
        AutoStartCheck.IsChecked = config.AutoStart;
        ShowTagCheck.IsChecked = config.ShowBalanceTag;

        if (config.CustomGifs != null)
        {
            foreach (var pair in config.CustomGifs)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value))
                    _pendingCustomGifs[pair.Key.Trim()] = pair.Value.Trim();
            }
        }
        BuildGifRows();

        if (hasEnvKey)
            ApiKeyHint.Text = "检测到环境变量 DEEPSEEK_API_KEY，将优先使用环境变量中的 Key；这里留空即可。";
        else if (!string.IsNullOrEmpty(existingApiKey))
            ApiKeyHint.Text = "已保存 Key（DPAPI 加密）。留空表示保持不变。";
        else
            ApiKeyHint.Text = "请输入 DeepSeek API Key。保存后会用 Windows DPAPI 加密存储。";

        if (hasEnvKey || string.IsNullOrEmpty(existingApiKey))
            Loaded += (_, _) => ApiKeyBox.Focus();
        Closed += (_, _) => _testCts.Cancel();
    }

    public AppConfig? SavedConfig { get; private set; }

    private static SolidColorBrush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    // ---------------------------------------------------------------- general tab

    private void OnPetSizeChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdatePetSizeLabel();

    private void UpdatePetSizeLabel()
    {
        if (PetSizeValue != null)
            PetSizeValue.Text = ((int)Math.Round(PetSizeSlider.Value)).ToString(CultureInfo.InvariantCulture) + " px";
    }

    private void OnOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateOpacityLabel();

    private void UpdateOpacityLabel()
    {
        if (OpacityValue != null)
            OpacityValue.Text = ((int)Math.Round(OpacitySlider.Value)).ToString(CultureInfo.InvariantCulture) + "%";
    }

    private async void OnTestClick(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = string.Empty;
        var key = ApiKeyBox.Password.Trim();
        if (key.Length == 0) key = _existingApiKey?.Trim() ?? string.Empty;
        if (key.Length == 0)
        {
            ShowTestResult("请先输入 API Key。", ErrorBrush);
            ApiKeyBox.Focus();
            return;
        }

        TestButton.IsEnabled = false;
        ShowTestResult("正在测试连接…", NeutralBrush);
        try
        {
            var result = await _balanceClient.FetchBalanceAsync(key, _testCts.Token);
            if (result.Success && result.Data != null)
            {
                var infos = result.Data.BalanceInfos
                    .Select(b => $"{CurrencyFormatter.FormatAmount(b.Currency, b.TotalBalance)}（{b.Currency}）")
                    .ToList();
                var text = infos.Count > 0
                    ? "连接成功，总余额 " + string.Join("、", infos)
                    : "连接成功，但接口未返回余额信息。";
                if (!result.Data.IsAvailable) text += " 注意：账户当前不可用。";
                ShowTestResult(text, SuccessBrush);
            }
            else
            {
                ShowTestResult("连接失败：" + BubblePresenter.DescribeError(result.ErrorKind, result.ErrorMessage), ErrorBrush);
            }
        }
        catch (OperationCanceledException)
        {
            // Window closed while testing.
        }
        catch (Exception ex)
        {
            ShowTestResult("连接失败：" + ex.Message, ErrorBrush);
        }
        finally
        {
            if (!_testCts.IsCancellationRequested) TestButton.IsEnabled = true;
        }
    }

    // ---------------------------------------------------------------- GIF tab

    private void BuildGifRows()
    {
        GifRowsPanel.Children.Clear();
        _gifSourceLabels.Clear();
        _gifResetButtons.Clear();

        foreach (var scenario in GifScenarios)
        {
            var state = scenario.State;

            var row = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var nameBlock = new TextBlock
            {
                Text = scenario.Name,
                Foreground = RowNameBrush,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = scenario.Hint
            };
            Grid.SetColumn(nameBlock, 0);
            row.Children.Add(nameBlock);

            var sourceBlock = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = RowSourceBrush,
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(sourceBlock, 1);
            row.Children.Add(sourceBlock);

            var selectButton = new Button
            {
                Content = "选择…",
                Width = 68,
                Height = 26,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 6, 0),
                Tag = state
            };
            selectButton.Click += OnSelectGifClick;
            Grid.SetColumn(selectButton, 2);
            row.Children.Add(selectButton);

            var resetButton = new Button
            {
                Content = "恢复默认",
                Width = 76,
                Height = 26,
                Padding = new Thickness(0),
                Tag = state
            };
            resetButton.Click += OnResetGifClick;
            Grid.SetColumn(resetButton, 3);
            row.Children.Add(resetButton);

            _gifSourceLabels[state] = sourceBlock;
            _gifResetButtons[state] = resetButton;
            GifRowsPanel.Children.Add(row);
        }

        RefreshGifRows();
    }

    private void RefreshGifRows()
    {
        foreach (var scenario in GifScenarios)
        {
            var state = scenario.State;
            var key = state.ToString();

            if (_pendingCustomGifs.TryGetValue(key, out var path) && !string.IsNullOrWhiteSpace(path))
            {
                var exists = File.Exists(path);
                _gifSourceLabels[state].Text = Path.GetFileName(path) + (exists ? string.Empty : "（文件不存在，将使用默认 GIF）");
                _gifSourceLabels[state].ToolTip = path;
                _gifResetButtons[state].IsEnabled = true;
            }
            else
            {
                _gifSourceLabels[state].Text = "默认：" + AssetCatalog.GifFileName(state);
                _gifSourceLabels[state].ToolTip = "内置默认 GIF";
                _gifResetButtons[state].IsEnabled = false;
            }
        }

        var customCount = _pendingCustomGifs.Count(pair => !string.IsNullOrWhiteSpace(pair.Value));
        GifStatusText.Text = customCount > 0
            ? $"已自定义 {customCount} / {GifScenarios.Length} 个场景"
            : "当前全部使用默认 GIF";
    }

    private void OnSelectGifClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: PetAnimationState state }) return;
        ErrorText.Text = string.Empty;

        var scenarioName = GifScenarios.FirstOrDefault(s => s.State == state).Name ?? state.ToString();
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择 GIF - " + scenarioName,
            Filter = "GIF 动图 (*.gif)|*.gif",
            CheckFileExists = true,
            Multiselect = false
        };

        if (_pendingCustomGifs.TryGetValue(state.ToString(), out var current) && !string.IsNullOrWhiteSpace(current))
        {
            var directory = Path.GetDirectoryName(current);
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory)) dialog.InitialDirectory = directory;
        }

        if (dialog.ShowDialog(this) != true) return;

        var path = dialog.FileName;
        if (!AssetCatalog.IsValidGifFile(path))
        {
            ErrorText.Text = "所选文件不是有效的 GIF 图片，请重新选择。";
            return;
        }

        _pendingCustomGifs[state.ToString()] = path;
        RefreshGifRows();
    }

    private void OnResetGifClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: PetAnimationState state }) return;
        _pendingCustomGifs.Remove(state.ToString());
        RefreshGifRows();
    }

    private void OnResetAllGifsClick(object sender, RoutedEventArgs e)
    {
        _pendingCustomGifs.Clear();
        RefreshGifRows();
    }

    // ---------------------------------------------------------------- save

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = string.Empty;

        if (!SettingsRules.TryParsePollInterval(PollIntervalBox.Text, out var seconds))
        {
            ShowValidation(
                $"刷新间隔需为 {SettingsRules.MinPollIntervalSeconds}–{SettingsRules.MaxPollIntervalSeconds} 之间的整数秒。",
                PollIntervalBox);
            return;
        }

        if (!SettingsRules.TryParseThreshold(ThresholdBox.Text, out var threshold))
        {
            ShowValidation("低额预警阈值需为不小于 0 的数字（最大 1000000）。", ThresholdBox);
            return;
        }

        var currency = (CurrencyBox.SelectedItem as string ?? "CNY").Trim().ToUpperInvariant();
        if (currency.Length == 0) currency = "CNY";

        var config = _original.Clone();
        config.PollIntervalSeconds = seconds;
        config.LowBalanceThreshold = threshold;
        config.Currency = currency;
        config.PetSize = (int)Math.Round(PetSizeSlider.Value);
        config.OpacityPercent = SettingsRules.ClampOpacityPercent((int)Math.Round(OpacitySlider.Value));
        config.AlwaysOnTop = TopmostCheck.IsChecked == true;
        config.AutoStart = AutoStartCheck.IsChecked == true;
        config.ShowBalanceTag = ShowTagCheck.IsChecked == true;
        config.CustomGifs = new Dictionary<string, string>(_pendingCustomGifs, StringComparer.OrdinalIgnoreCase);

        var newKey = ApiKeyBox.Password.Trim();
        if (newKey.Length > 0)
        {
            try
            {
                config.ApiKeyProtected = SecretProtector.Protect(newKey);
            }
            catch (Exception ex)
            {
                ShowValidation("保存 API Key 失败：" + ex.Message, ApiKeyBox);
                return;
            }
        }

        SavedConfig = SettingsRules.Normalize(config);
        DialogResult = true;
    }

    private void ShowTestResult(string text, Brush brush)
    {
        TestResultText.Text = text;
        TestResultText.Foreground = brush;
    }

    private void ShowValidation(string message, Control focusTarget)
    {
        ErrorText.Text = message;
        focusTarget.Focus();
        if (focusTarget is TextBox textBox) textBox.SelectAll();
    }
}
