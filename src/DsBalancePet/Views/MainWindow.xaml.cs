using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DsBalancePet.Models;
using DsBalancePet.Services;
using WpfAnimatedGif;

namespace DsBalancePet.Views;

public partial class MainWindow : Window
{
    private const double WindowHorizontalPadding = 20;
    private const double MinWindowWidth = 170;

    // The balance tag is designed at a 200 px pet size; every tag metric scales linearly with PetSize.
    private const double BasePetSize = 200.0;
    private const double BaseTagAreaHeight = 44.0;
    private const double BaseTagFontSize = 14.0;
    private const double BaseTagPaddingHorizontal = 11.0;
    private const double BaseTagPaddingVertical = 4.0;
    private const double BaseTagCornerRadius = 13.0;
    private const double BaseTagMarginTop = 4.0;
    private const double BaseTagMarginBottom = 6.0;

    private static readonly SolidColorBrush NormalTagBrush = Freeze(Color.FromArgb(0xE6, 0x1E, 0x24, 0x30));
    private static readonly SolidColorBrush LowTagBrush = Freeze(Color.FromArgb(0xE6, 0xDC, 0x26, 0x26));
    private static readonly SolidColorBrush ErrorTagBrush = Freeze(Color.FromArgb(0xE6, 0xB4, 0x53, 0x09));
    private static readonly SolidColorBrush LoadingTagBrush = Freeze(Color.FromArgb(0xB3, 0x3F, 0x46, 0x55));

    private readonly DispatcherTimer _transientTimer;
    private AppConfig _config = new();
    private PetViewState _baseState = new(PetStatus.Loading, PetAnimationState.Thinking);
    private PetAnimationState? _currentAnimation;
    private string? _currentSourceKey;
    private bool _transientActive;
    private bool _dragCandidate;
    private Point _dragStartLocal;

    public MainWindow()
    {
        InitializeComponent();
        _transientTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _transientTimer.Tick += OnTransientTimerTick;
        SetAnimation(PetAnimationState.Thinking);
    }

    public event Action? PetClicked;
    public event Action? DetailsRequested;
    public event Action<double, double>? PositionCommitted;
    public event Action? MenuOpening;
    public event Action? RefreshRequested;
    public event Action? SettingsRequested;
    public event Action<bool>? TopmostToggled;
    public event Action<bool>? AutoStartToggled;
    public event Action? HideRequested;
    public event Action? ExitRequested;
    public event Action? WindowDeactivated;

    public void ApplyConfig(AppConfig config)
    {
        _config = config.Clone();
        var size = Math.Clamp(config.PetSize, SettingsRules.MinPetSize, SettingsRules.MaxPetSize);
        var scale = size / BasePetSize;

        PetImage.Width = size;
        PetImage.Height = size;
        Width = Math.Max(size, MinWindowWidth) + WindowHorizontalPadding;
        Height = size + (config.ShowBalanceTag ? BaseTagAreaHeight * scale : 0);
        TagBorder.Visibility = config.ShowBalanceTag ? Visibility.Visible : Visibility.Collapsed;

        // Scale the balance tag (text, padding, corner radius and spacing) together with the pet.
        TagText.FontSize = BaseTagFontSize * scale;
        TagBorder.Padding = new Thickness(
            BaseTagPaddingHorizontal * scale,
            BaseTagPaddingVertical * scale,
            BaseTagPaddingHorizontal * scale,
            BaseTagPaddingVertical * scale);
        TagBorder.CornerRadius = new CornerRadius(BaseTagCornerRadius * scale);
        TagBorder.Margin = new Thickness(0, BaseTagMarginTop * scale, 0, BaseTagMarginBottom * scale);

        // Opacity applies to the whole pet overlay (GIF + balance tag) so both fade together.
        Root.Opacity = SettingsRules.ClampOpacityPercent(config.OpacityPercent) / 100.0;

        Topmost = config.AlwaysOnTop;

        // Reload the current GIF when its custom/default source changed (e.g. after saving settings).
        if (!_transientActive) SetAnimation(_baseState.Animation);
    }

    public void RestoreOrInitPosition(AppConfig config)
    {
        var virtualLeft = SystemParameters.VirtualScreenLeft;
        var virtualTop = SystemParameters.VirtualScreenTop;
        var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
        var virtualBottom = virtualTop + SystemParameters.VirtualScreenHeight;

        if (config.PetLeft is double left && config.PetTop is double top &&
            !double.IsNaN(left) && !double.IsNaN(top) &&
            left + Width > virtualLeft + 40 && left < virtualRight - 40 &&
            top + 24 > virtualTop && top < virtualBottom - 24)
        {
            Left = left;
            Top = top;
            EnsureOnScreen();
            return;
        }

        var work = SystemParameters.WorkArea;
        Left = Math.Max(work.Left, work.Right - Width - 24);
        Top = Math.Max(work.Top, work.Bottom - Height - 24);
    }

    public void EnsureOnScreen()
    {
        var virtualLeft = SystemParameters.VirtualScreenLeft;
        var virtualTop = SystemParameters.VirtualScreenTop;
        var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
        var virtualBottom = virtualTop + SystemParameters.VirtualScreenHeight;

        Left = Clamp(Left, virtualLeft - Width + 80, virtualRight - 80);
        Top = Clamp(Top, virtualTop, virtualBottom - 60);
    }

    public void ApplyViewState(PetViewState state, string tagText)
    {
        _baseState = state;
        TagText.Text = tagText;
        TagBorder.Background = state.Status switch
        {
            PetStatus.Normal => NormalTagBrush,
            PetStatus.Low => LowTagBrush,
            PetStatus.Error => ErrorTagBrush,
            _ => LoadingTagBrush
        };

        if (!_transientActive)
            SetAnimation(state.Animation);
    }

    public void PlayTransient(PetAnimationState animation, int durationMs)
    {
        _transientTimer.Stop();
        _transientActive = true;
        SetAnimation(animation);
        _transientTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(120, durationMs));
        _transientTimer.Start();
    }

    public void UpdateMenuState(bool alwaysOnTop, bool autoStart)
    {
        MenuTopmost.IsChecked = alwaysOnTop;
        MenuAutoStart.IsChecked = autoStart;
    }

    private static SolidColorBrush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static double Clamp(double value, double min, double max)
    {
        if (max < min) return min;
        return Math.Max(min, Math.Min(value, max));
    }

    private void OnTransientTimerTick(object? sender, EventArgs e)
    {
        _transientTimer.Stop();
        _transientActive = false;
        SetAnimation(_baseState.Animation);
    }

    private void SetAnimation(PetAnimationState state)
    {
        var source = AssetCatalog.ResolveGifSource(_config, state);
        if (_currentAnimation == state && string.Equals(_currentSourceKey, source.Key, StringComparison.Ordinal))
            return;

        // Prefer the user-selected custom GIF (only resolved when the file exists and has a GIF header).
        if (source.IsCustom && Uri.TryCreate(source.Location, UriKind.Absolute, out var customUri) && TryLoadGif(customUri))
        {
            _currentAnimation = state;
            _currentSourceKey = source.Key;
            return;
        }

        // Embedded default GIF.
        var defaultUri = AssetCatalog.GifUri(state);
        if (TryLoadGif(defaultUri))
        {
            _currentAnimation = state;
            _currentSourceKey = "pack:" + AssetCatalog.GifFileName(state);
            return;
        }

        // Missing or unreadable GIF: fall back to a built-in placeholder drawing.
        try { ImageBehavior.SetAnimatedSource(PetImage, null); } catch { /* ignore */ }
        PetImage.Source = PlaceholderArt.Create(state);
        _currentAnimation = state;
        _currentSourceKey = "placeholder:" + state;
    }

    private bool TryLoadGif(Uri uri)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = uri;
            bitmap.EndInit();

            ImageBehavior.SetRepeatBehavior(PetImage, RepeatBehavior.Forever);
            ImageBehavior.SetAnimatedSource(PetImage, bitmap);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragCandidate = true;
        _dragStartLocal = e.GetPosition(this);
        CaptureMouse();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragCandidate || e.LeftButton != MouseButtonState.Pressed) return;

        var position = e.GetPosition(this);
        if (Math.Abs(position.X - _dragStartLocal.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(position.Y - _dragStartLocal.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        _dragCandidate = false;
        ReleaseMouseCapture();
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // DragMove can throw if the mouse button was released in the meantime.
        }

        PositionCommitted?.Invoke(Left, Top);
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragCandidate) return;

        _dragCandidate = false;
        ReleaseMouseCapture();
        PlayTransient(PetAnimationState.Click, AssetCatalog.GetTransientDurationMs(_config, PetAnimationState.Click));
        PetClicked?.Invoke();
        e.Handled = true;
    }

    private void OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        _dragCandidate = false;
    }

    private void OnMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        PetMenu.IsOpen = true;
        e.Handled = true;
    }

    private void OnContextMenuOpened(object sender, RoutedEventArgs e)
    {
        MenuOpening?.Invoke();
    }

    private void OnMenuDetailsClick(object sender, RoutedEventArgs e) => DetailsRequested?.Invoke();

    private void OnMenuRefreshClick(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke();

    private void OnMenuSettingsClick(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void OnMenuTopmostClick(object sender, RoutedEventArgs e) => TopmostToggled?.Invoke(MenuTopmost.IsChecked);

    private void OnMenuAutoStartClick(object sender, RoutedEventArgs e) => AutoStartToggled?.Invoke(MenuAutoStart.IsChecked);

    private void OnMenuHideClick(object sender, RoutedEventArgs e) => HideRequested?.Invoke();

    private void OnMenuExitClick(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();

    private void OnWindowDeactivated(object? sender, EventArgs e) => WindowDeactivated?.Invoke();
}
