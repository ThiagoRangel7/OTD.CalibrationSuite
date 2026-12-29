using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CalibrationSuite.Core;
using CalibrationSuite.Otd;

namespace CalibrationSuite.Calibrator;

// Draws where the tablet reports the pen, and where the filter would move that report.
public sealed class CompareView : Grid
{
    private const double EdgeGap = 24, PenGap = 80;
    private static readonly Pen Before = Ui.Line("#FFD18B", 1.5);
    private static readonly Pen After = Ui.Line("#76E7C2", 1.5);
    private readonly PreparedCalibration calibration;
    private readonly SourceGeometry geometry;
    private readonly TextBlock readings = Ui.Text("", 13, Ui.Brush("#F0F6FF"));
    private readonly Border card;
    private OverlayBounds cardBounds;
    private Point2? before, after;

    public CompareView(PreparedCalibration calibration, SourceGeometry geometry)
    {
        this.calibration = calibration;
        this.geometry = geometry;
        Background = Ui.Brush("#101A28");
        IsHitTestVisible = false;
        var hint = Ui.Text("Hold the pen still. The cross should sit under the tip.\nEsc return", 12, Ui.Brush("#DDE9F8"));
        hint.Margin = new(0, 8, 0, 0);
        readings.Margin = new(0, 8, 0, 0);
        card = new Border
        {
            Name = "CompareSummary",
            Width = 320,
            CornerRadius = new(12),
            Background = Ui.Brush("#1C2A3D"),
            BorderBrush = Ui.Brush("#40546F"),
            BorderThickness = new(1),
            Padding = new(16),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new StackPanel
            {
                Children =
                {
                    Ui.Text("○  Before · reported position", 14, Before.Brush),
                    Ui.Text("+  After · corrected position", 14, After.Brush),
                    readings, hint
                }
            }
        };
        Children.Add(card);
        SizeChanged += (_, _) => { cardBounds = default; PlaceCard(); InvalidateVisual(); };
    }

    public void Update(ReportReading? latest)
    {
        before = after = null;
        if (latest is { Kind: ReadingKind.Paired, Position: { } position })
        {
            before = position;
            after = calibration.Correct(position, latest.Tilt ?? new(double.NaN, double.NaN));
        }
        readings.Text = before == null ? "Bring the pen to the screen.\n"
            : calibration.RequiresTilt && latest!.Tilt == null ? "This report has no tilt, so it stays unchanged.\n"
            : $"Moved  {Ui.Pair(geometry.ToMillimeters(after!.Value - before.Value), 2)} mm\nTilt       {Ui.Pair(latest!.Tilt)}°";
        PlaceCard();
        InvalidateVisual();
    }

    // The card changes corner only when the pen comes near it.
    private void PlaceCard()
    {
        card.Measure(new(card.Width, double.PositiveInfinity));
        var pen = before is { } raw ? ToView(raw) : new(ActualWidth, ActualHeight);
        if (cardBounds.Width > 0 && (before == null || cardBounds.DistanceTo(pen) >= PenGap))
            return;
        cardBounds = CaptureOverlay.Place(ActualWidth, ActualHeight, pen, card.Width, card.DesiredSize.Height, EdgeGap);
        card.Margin = new(cardBounds.Left, cardBounds.Top, 0, 0);
    }

    private Point2 ToView(Point2 raw) => geometry.ToDisplay(raw, new((float)ActualWidth, (float)ActualHeight));

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (before is not { } raw || after is not { } corrected)
            return;
        var (from, to) = (ToView(raw), ToView(corrected));
        dc.DrawEllipse(null, Before, new(from.X, from.Y), 14, 14);
        dc.DrawEllipse(Before.Brush, null, new(from.X, from.Y), 2, 2);
        Ui.DrawCrosshair(dc, After, new(to.X, to.Y));
        dc.DrawEllipse(After.Brush, null, new(to.X, to.Y), 2, 2);
    }
}
