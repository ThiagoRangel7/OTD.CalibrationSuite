namespace CalibrationSuite.Core;

// A plot of reported tilt, not a physical pen-angle projection. X right, Y up.
public static class OrientationScene
{
    public static Point2 ArrowTip(Point2 offset, double scale) => new(offset.X / scale, -offset.Y / scale);

    public static Point2 PointAt(double radius, double azimuthDeg)
    {
        double azimuth = double.DegreesToRadians(azimuthDeg);
        return new(radius * Math.Cos(azimuth), radius * Math.Sin(azimuth));
    }
}

public readonly record struct OverlayBounds(double Left, double Top, double Width, double Height)
{
    public double DistanceTo(Point2 point)
    {
        double dx = Math.Max(Math.Max(Left - point.X, point.X - Left - Width), 0);
        double dy = Math.Max(Math.Max(Top - point.Y, point.Y - Top - Height), 0);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public bool Overlaps(OverlayBounds other, double gap) =>
        Left < other.Left + other.Width + gap && Left + Width + gap > other.Left
        && Top < other.Top + other.Height + gap && Top + Height + gap > other.Top;
}

public static class CaptureOverlay
{
    public const double MaxGuidanceRadius = 200;

    // Compact information cards leave room for the guide around a central nib.
    public static double Width(double viewportWidth, double margin) =>
        Math.Min(320, Math.Max(0, viewportWidth / 2 - margin - 80));

    // The guide stays anchored to the raw target. Only its scale changes to fit
    // the display and both cards; neither the target region nor its tolerance is inflated.
    public static double GuidanceRadius(double width, double height, Point2 target, OverlayBounds primary, OverlayBounds secondary)
    {
        double[] limits = [MaxGuidanceRadius, target.X - 5, width - target.X - 5, target.Y - 5, height - target.Y - 5,
            primary.DistanceTo(target) - 12, secondary.DistanceTo(target) - 12];
        return Math.Max(0, limits.Min());
    }

    public static OverlayBounds Place(double width, double height, Point2 target,
        double panelWidth, double panelHeight, double margin, OverlayBounds? avoid = null)
    {
        double right = Math.Max(margin, width - panelWidth - margin), bottom = Math.Max(margin, height - panelHeight - margin);
        OverlayBounds At(double left, double top) => new(left, top, panelWidth, panelHeight);
        OverlayBounds[] corners = [At(margin, margin), At(right, margin), At(margin, bottom), At(right, bottom)];
        // Use the free corner farthest from the nib.
        return corners.Where(corner => avoid is not { } occupied || !corner.Overlaps(occupied, 8))
            .DefaultIfEmpty(At(0, 0)).MaxBy(corner => corner.DistanceTo(target));
    }
}
