using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CalibrationSuite.Core;

namespace CalibrationSuite.Calibrator;

internal static class Ui
{
    private static readonly Dictionary<string, Brush> brushes = [];
    public static readonly Brush Ink = Brush("#203044");
    public static readonly Brush Muted = Brush("#52647A");
    public static readonly Brush Accent = Brush("#1768AB");
    public static readonly Brush Error = Brush("#A53228");
    public static Brush Brush(string color)
    {
        if (brushes.TryGetValue(color, out var cached))
            return cached;
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        brushes.Add(color, brush);
        return brush;
    }
    public static TextBlock Text(string text = "", double size = 14, Brush? color = null) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = color ?? Ink,
        TextWrapping = TextWrapping.Wrap
    };
    public static TextBlock Heading(string text, double size = 16)
    {
        var value = Text(text, size);
        value.FontWeight = FontWeights.SemiBold;
        return value;
    }
    public static Border Card(UIElement content) => new()
    {
        Background = Brushes.White,
        BorderBrush = Brush("#DFE5EE"),
        BorderThickness = new(1),
        CornerRadius = new(10),
        Padding = new(14),
        Child = content
    };
    // Adding zero after rounding keeps tiny negative values from showing as -0.0.
    public static string Pair(Point2? value, int decimals = 1)
    {
        string Number(double number) => (Math.Round(number, decimals) + 0).ToString("F" + decimals);
        return value is { } p ? $"({Number(p.X)}; {Number(p.Y)})" : "—";
    }
    public static Pen Line(string color, double width, DashStyle? dash = null)
    {
        var pen = new Pen(Brush(color), width);
        if (dash != null)
            pen.DashStyle = dash;
        pen.Freeze();
        return pen;
    }
    // Four arms that leave the center free for the nib.
    public static void DrawCrosshair(DrawingContext dc, Pen pen, Point center)
    {
        foreach (var arm in new Vector[] { new(-1, 0), new(1, 0), new(0, -1), new(0, 1) })
            dc.DrawLine(pen, center + arm * 7, center + arm * 20);
    }
    public static void Primary(Button button) => button.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
}
