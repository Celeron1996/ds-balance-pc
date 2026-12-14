using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using DsBalancePet.Models;

namespace DsBalancePet.Views;

public partial class BubbleWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    private static readonly SolidColorBrush TitleBrush = Freeze(Color.FromRgb(0x6B, 0x72, 0x80));
    private static readonly SolidColorBrush LabelBrush = Freeze(Color.FromRgb(0x4B, 0x55, 0x63));
    private static readonly SolidColorBrush ValueBrush = Freeze(Color.FromRgb(0x11, 0x18, 0x27));
    private static readonly SolidColorBrush WarningBrush = Freeze(Color.FromRgb(0xDC, 0x26, 0x26));
    private static readonly SolidColorBrush NoteBrush = Freeze(Color.FromRgb(0x6B, 0x72, 0x80));

    public BubbleWindow()
    {
        InitializeComponent();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        // Make the popup a click-through tool window so it never steals focus or blocks clicks.
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLong(handle, GwlExStyle);
        SetWindowLong(handle, GwlExStyle, style | WsExTransparent | WsExToolWindow | WsExNoActivate);
    }

    public void UpdateContent(BubbleContent content)
    {
        ContentPanel.Children.Clear();
        ContentPanel.Children.Add(new TextBlock
        {
            Text = content.Title,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TitleBrush,
            Margin = new Thickness(0, 0, 0, 6)
        });

        foreach (var row in content.Rows)
        {
            switch (row.Kind)
            {
                case BubbleRowKind.Warning:
                    ContentPanel.Children.Add(new TextBlock
                    {
                        Text = row.Label,
                        Foreground = WarningBrush,
                        FontSize = 12.5,
                        TextWrapping = TextWrapping.Wrap,
                        MaxWidth = 300,
                        Margin = new Thickness(0, 5, 0, 0)
                    });
                    break;

                case BubbleRowKind.Note:
                    ContentPanel.Children.Add(new TextBlock
                    {
                        Text = row.Label,
                        Foreground = NoteBrush,
                        FontSize = 11.5,
                        TextWrapping = TextWrapping.Wrap,
                        MaxWidth = 300,
                        Margin = new Thickness(0, 4, 0, 0)
                    });
                    break;

                default:
                    var grid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    var label = new TextBlock
                    {
                        Text = row.Label,
                        Foreground = LabelBrush,
                        FontSize = 13,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    var value = new TextBlock
                    {
                        Text = row.Value,
                        Foreground = row.Warn ? WarningBrush : ValueBrush,
                        FontSize = 13,
                        FontWeight = FontWeights.SemiBold,
                        Margin = new Thickness(16, 0, 0, 0),
                        TextAlignment = TextAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextWrapping = TextWrapping.Wrap
                    };
                    Grid.SetColumn(label, 0);
                    Grid.SetColumn(value, 1);
                    grid.Children.Add(label);
                    grid.Children.Add(value);
                    ContentPanel.Children.Add(grid);
                    break;
            }
        }
    }

    private static SolidColorBrush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
