using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CalibrationSuite.Core;
using CalibrationSuite.Otd;

namespace CalibrationSuite.Calibrator;

// Presentation only: snapshots come from the acquisition consumer, never from UI input or animation.
public sealed class CaptureView : Grid
{
    private readonly CaptureSettings settings;
    private readonly SourceGeometry geometry;
    private readonly Canvas canvas = new();
    private readonly Border hud;
    private readonly Border details;
    private readonly OrientationGuide guide = new();
    private readonly StackPanel feedback;
    private readonly TextBlock address = Text("", 15), count = Text("", 12, true);
    private readonly TextBlock symbol = Text("", 20), heading = Text("", 14), hint = Text("", 12);
    private readonly TextBlock requested = Text("", 13), current = Text("", 13);
    private readonly TextBlock readings = Text("", 12, true), keys = Text("Space capture · ← → choose pose\nR start over · Esc return / keep progress", 12);
    private readonly TextBlock restartHeading = Text("", 18);
    private readonly Border restartPrompt;
    private readonly ProgressBar overall = new()
    {
        Height = 4,
        Minimum = 0,
        BorderThickness = new(0),
        Background = Ui.Brush("#3D5069"),
        Foreground = Ui.Brush("#76E7C2")
    };
    private CaptureProgress? snapshot;
    private Size layoutSize;
    private Point2 feedbackAnchor;
    private Point2? feedbackTilt;
    private Rect feedbackBounds = Rect.Empty;

    private static TextBlock Text(string value, double size, bool muted = false) => Ui.Text(value, size, Ui.Brush(muted ? "#BDCDDF" : "#F0F6FF"));

    public CaptureView(CaptureSettings settings, SourceGeometry geometry, string tabletName)
    {
        this.settings = settings;
        this.geometry = geometry;
        Background = Ui.Brush("#101A28");
        IsHitTestVisible = false;
        Children.Add(canvas);
        var device = Text(tabletName, 11, true);
        device.TextWrapping = TextWrapping.NoWrap;
        device.TextTrimming = TextTrimming.CharacterEllipsis;
        address.FontWeight = FontWeights.SemiBold;
        count.Margin = new(0, 3, 0, 4);
        symbol.VerticalAlignment = VerticalAlignment.Center;
        heading.FontWeight = FontWeights.SemiBold;
        heading.VerticalAlignment = VerticalAlignment.Center;
        heading.TextWrapping = TextWrapping.NoWrap;
        heading.TextTrimming = TextTrimming.CharacterEllipsis;
        SetColumn(heading, 1);
        hint.Height = 34;
        hint.LineHeight = 16;
        hint.TextTrimming = TextTrimming.CharacterEllipsis;
        feedback = new StackPanel
        {
            Name = "CrosshairFeedback",
            Width = 200,
            Height = 64,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = { new() { Width = new(28) }, new() },
                    Children = { symbol, heading }
                },
                hint
            }
        };
        hud = new Border
        {
            Name = "CaptureSummary",
            CornerRadius = new(12),
            Background = Ui.Brush("#1C2A3D"),
            BorderBrush = Ui.Brush("#40546F"),
            BorderThickness = new(1),
            Padding = new(16),
            Child = new StackPanel
            {
                Children =
                {
                    new StackPanel { Children = { device, address, count, overall } },
                    new StackPanel { Margin = new(0, 2, 0, 6), Children = { requested, current } }
                }
            }
        };
        readings.Margin = new(0, 0, 0, 8);
        keys.Foreground = Ui.Brush("#DDE9F8");
        details = new Border
        {
            Name = "CaptureDetails",
            Child = new StackPanel { Children = { readings, keys } },
            CornerRadius = new(10),
            Background = Ui.Brush("#1C2A3D"),
            BorderBrush = Ui.Brush("#40546F"),
            BorderThickness = new(1),
            Padding = new(12)
        };
        foreach (var element in new UIElement[] { guide, feedback, hud, details })
            canvas.Children.Add(element);
        restartHeading.FontWeight = FontWeights.SemiBold;
        restartHeading.Margin = new(0, 0, 0, 6);
        restartPrompt = new Border
        {
            Name = "RestartPrompt",
            Child = new StackPanel { Children = { restartHeading, Text("Press R again to erase. Any other key keeps them.", 14) } },
            CornerRadius = new(12),
            Background = Ui.Brush("#1C2A3D"),
            BorderBrush = Ui.Brush("#FFD18B"),
            BorderThickness = new(1),
            Padding = new(20),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        Children.Add(restartPrompt);
        SizeChanged += (_, _) => Place();
    }

    public void Update(CaptureProgress state, ReportReading? latest, double now, bool confirmingRestart = false)
    {
        snapshot = state;
        restartPrompt.Visibility = confirmingRestart ? Visibility.Visible : Visibility.Collapsed;
        restartHeading.Text = $"Erase {state.NewMeasurements} measurement{(state.NewMeasurements == 1 ? "" : "s")}?";
        Point2? tilt = latest is { Kind: ReadingKind.Paired } ? latest.Tilt : null;
        int poseCount = state.Total / (settings.RowCount * settings.ColumnCount);
        var cue = CaptureFeedback.Resolve(state, latest, settings.TiltTolerance, now);
        var color = Ui.Brush(cue.Cue switch
        {
            CaptureCue.Ready => "#76E7C2",
            CaptureCue.Capturing => "#73DEFF",
            CaptureCue.Accepted => "#EFFDF8",
            CaptureCue.Retry when cue.ReadyToRetry => "#76E7C2",
            CaptureCue.Retry or CaptureCue.Adjusting => "#FFD18B",
            _ => "#91A0B5"
        });
        symbol.Text = cue.Symbol;
        symbol.Foreground = color;
        heading.Text = cue.Heading;
        heading.Foreground = color;
        hint.Text = cue.Hint;
        if (cue.Cue == CaptureCue.Accepted && state.AcceptedIndex is { } acceptedIndex)
            hint.Text = $"Target {acceptedIndex / poseCount + 1} · pose {acceptedIndex % poseCount + 1} captured";
        address.Text = $"Target {state.Index / poseCount + 1} / {settings.RowCount * settings.ColumnCount} · Pose {state.Index % poseCount + 1} / {poseCount}";
        count.Text = $"{state.Captured} / {state.Total} measurements" + (state.Measured ? " · this pose is measured" : "");
        overall.Maximum = state.Total;
        overall.Value = state.Captured;
        requested.Text = state.RequestedTilt is { } targetTilt ? $"Tilt target: {Ui.Pair(targetTilt)}°" : "Positions only · normal grip";
        current.Text = state.ReportsTilt == false ? "OTD reports no tilt · tilt blocked"
            : state.UsesTilt ? "Reported tilt · X → / Y ↑" : "Tilt capture disabled";
        static Point2? Finite(Point2? p) => p is { IsFinite: true } ? p : null;
        var position = Finite(latest?.Position);
        string Millimeters(Point2? value) => Ui.Pair(value is { } p ? geometry.ToMillimeters(p) : null, 2) + " mm";
        readings.Text = $"Target     {Millimeters(state.Target)}\nPosition  {Millimeters(position)}\nError       {Millimeters(position - state.Target)}\nTilt          {Ui.Pair(Finite(latest?.Tilt))}°\nBurst       {state.BurstSamples} reports · {state.BurstDurationMs:F0} ms";
        guide.Update(state.RequestedTilt, state.UsesTilt ? tilt : null,
            settings.TiltTolerance, settings.TiltRange + settings.TiltTolerance,
            cue.GuideCue, state.BurstProgress, cue.ReadyToRetry);
        Place();
    }

    private void Place()
    {
        if (snapshot == null || ActualWidth <= 0 || ActualHeight <= 0)
            return;
        bool compact = ActualHeight < 560;
        double margin = compact ? 12 : 24;
        if (layoutSize != RenderSize)
        {
            layoutSize = RenderSize;
            hud.Width = CaptureOverlay.Width(ActualWidth, margin);
            hud.Padding = new(compact ? 10 : 16);
            address.FontSize = compact ? 12 : 15;
            count.FontSize = compact ? 11 : 12;
            foreach (var text in new[] { readings, keys, requested, current })
                text.FontSize = compact ? 11 : 13;
            readings.LineHeight = keys.LineHeight = compact ? 13 : 17;
            details.Width = hud.Width;
            details.Padding = new(compact ? 9 : 12);
            guide.Width = ActualWidth;
            guide.Height = ActualHeight;
        }
        hud.Measure(new(hud.Width, double.PositiveInfinity));
        details.Measure(new(details.Width, double.PositiveInfinity));
        // Auto height lets WPF reuse measurement when text and viewport are unchanged.
        // Toggling Height through NaN every frame invalidated the whole card layout.
        double hudHeight = hud.DesiredSize.Height, detailsHeight = details.DesiredSize.Height;
        Point2 target = geometry.ToDisplay(snapshot.Target, new((float)ActualWidth, (float)ActualHeight));
        var primary = CaptureOverlay.Place(ActualWidth, ActualHeight, target, hud.Width, hudHeight, margin);
        Canvas.SetLeft(hud, primary.Left);
        Canvas.SetTop(hud, primary.Top);
        var secondary = CaptureOverlay.Place(ActualWidth, ActualHeight, target, details.Width, detailsHeight, margin, primary);
        Canvas.SetLeft(details, secondary.Left);
        Canvas.SetTop(details, secondary.Top);
        guide.Place(target, CaptureOverlay.GuidanceRadius(ActualWidth, ActualHeight, target, primary, secondary));
        PlaceFeedback(target, snapshot.RequestedTilt, new(primary.Left, primary.Top, primary.Width, primary.Height),
            new(secondary.Left, secondary.Top, secondary.Width, secondary.Height));
    }

    private void PlaceFeedback(Point2 target, Point2? requestedTilt, Rect primary, Rect secondary)
    {
        double width = feedback.Width, height = feedback.Height;
        var viewport = new Rect(4, 4, Math.Max(0, ActualWidth - 8), Math.Max(0, ActualHeight - 8));
        bool Clear(Rect bounds) => viewport.Contains(bounds) && !bounds.IntersectsWith(primary)
            && !bounds.IntersectsWith(secondary) && !guide.OverlapsGuidance(bounds);

        // Keep a valid placement while the pen moves; the caption should not jitter.
        if (target != feedbackAnchor || requestedTilt != feedbackTilt || !Clear(feedbackBounds))
        {
            var candidates = new List<Rect>();
            foreach (double gap in new[] { 36d, 52, 76 })
            {
                foreach (var (left, top) in new[]
                {
                    (target.X - width / 2, target.Y + gap),
                    (target.X - width / 2, target.Y - gap - height),
                    (target.X + gap, target.Y - height / 2),
                    (target.X - gap - width, target.Y - height / 2),
                    (target.X + gap, target.Y + gap),
                    (target.X - gap - width, target.Y + gap),
                    (target.X + gap, target.Y - gap - height),
                    (target.X - gap - width, target.Y - gap - height)
                })
                    candidates.Add(new(Math.Clamp(left, 4, Math.Max(4, ActualWidth - width - 4)),
                        Math.Clamp(top, 4, Math.Max(4, ActualHeight - height - 4)), width, height));
            }
            feedbackBounds = candidates.FirstOrDefault(Clear, candidates[0]);
            feedbackAnchor = target;
            feedbackTilt = requestedTilt;
        }
        Canvas.SetLeft(feedback, feedbackBounds.Left);
        Canvas.SetTop(feedback, feedbackBounds.Top);
    }
}
