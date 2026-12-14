using System.Windows;
using System.Windows.Media;
using DsBalancePet.Models;

namespace DsBalancePet.Views;

/// <summary>
/// Simple vector blob shown when a GIF asset cannot be loaded.
/// </summary>
public static class PlaceholderArt
{
    public static ImageSource Create(PetAnimationState state)
    {
        var body = state switch
        {
            PetAnimationState.Low => Color.FromRgb(0xEF, 0x44, 0x44),
            PetAnimationState.Error => Color.FromRgb(0xD9, 0x77, 0x06),
            PetAnimationState.Success => Color.FromRgb(0x22, 0xC5, 0x5E),
            PetAnimationState.Thinking => Color.FromRgb(0x60, 0x7D, 0xE8),
            _ => Color.FromRgb(0x4D, 0x6B, 0xFE)
        };

        var group = new DrawingGroup();
        var outline = new Pen(Brushes.White, 6) { LineJoin = PenLineJoin.Round };
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(body),
            outline,
            new EllipseGeometry(new Point(100, 105), 72, 72)));

        var dark = new SolidColorBrush(Color.FromRgb(0x1F, 0x29, 0x37));
        group.Children.Add(new GeometryDrawing(dark, null, new EllipseGeometry(new Point(76, 96), 9, 12)));
        group.Children.Add(new GeometryDrawing(dark, null, new EllipseGeometry(new Point(124, 96), 9, 12)));

        var cheek = new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0x8F, 0xA8));
        group.Children.Add(new GeometryDrawing(cheek, null, new EllipseGeometry(new Point(58, 118), 11, 6)));
        group.Children.Add(new GeometryDrawing(cheek, null, new EllipseGeometry(new Point(142, 118), 11, 6)));

        var mouthPen = new Pen(dark, 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        Geometry mouth;
        if (state is PetAnimationState.Low or PetAnimationState.Error)
        {
            mouth = new EllipseGeometry(new Point(100, 136), 9, 7);
        }
        else
        {
            var mouthGroup = new GeometryGroup();
            mouthGroup.Children.Add(new LineGeometry(new Point(90, 132), new Point(100, 139)));
            mouthGroup.Children.Add(new LineGeometry(new Point(100, 139), new Point(110, 132)));
            mouth = mouthGroup;
        }
        group.Children.Add(new GeometryDrawing(null, mouthPen, mouth));

        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }
}
