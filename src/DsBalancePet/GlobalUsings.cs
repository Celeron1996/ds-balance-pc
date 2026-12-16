// The project enables both WPF and Windows Forms (for the tray icon), so implicit global usings
// pull in System.Drawing and System.Windows.Forms. Resolve the resulting type name ambiguities
// in favour of the WPF types used by the UI.
global using Application = System.Windows.Application;
global using Brush = System.Windows.Media.Brush;
global using Brushes = System.Windows.Media.Brushes;
global using Button = System.Windows.Controls.Button;
global using Color = System.Windows.Media.Color;
global using ColumnDefinition = System.Windows.Controls.ColumnDefinition;
global using Control = System.Windows.Controls.Control;
global using Cursors = System.Windows.Input.Cursors;
global using Grid = System.Windows.Controls.Grid;
global using GridLength = System.Windows.GridLength;
global using GridUnitType = System.Windows.GridUnitType;
global using MessageBox = System.Windows.MessageBox;
global using MessageBoxButton = System.Windows.MessageBoxButton;
global using MessageBoxImage = System.Windows.MessageBoxImage;
global using MouseEventArgs = System.Windows.Input.MouseEventArgs;
global using Pen = System.Windows.Media.Pen;
global using Point = System.Windows.Point;
global using TextBlock = System.Windows.Controls.TextBlock;
global using TextBox = System.Windows.Controls.TextBox;
global using TextTrimming = System.Windows.TextTrimming;
global using Thickness = System.Windows.Thickness;
global using VerticalAlignment = System.Windows.VerticalAlignment;
