using System.Globalization;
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

    private readonly AppConfig _original;
    private readonly BalanceClient _balanceClient;
    private readonly string? _existingApiKey;
    private readonly CancellationTokenSource _testCts = new();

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
