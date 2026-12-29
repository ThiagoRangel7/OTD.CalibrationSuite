using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CalibrationSuite.Core;

public sealed class CalibrationException(string message, string? parameterName = null) : Exception(message)
{
    public string? ParameterName { get; } = parameterName;
}

// Structs need the attribute: otherwise System.Text.Json skips this constructor and reads missing coordinates as zero.
[method: JsonConstructor]
public readonly record struct Point2(double X, double Y)
{
    [JsonIgnore] public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y);
    // OTD reports are single precision: widening them is exact, going back can round or overflow.
    public static implicit operator Point2(Vector2 value) => new(value.X, value.Y);
    public static explicit operator Vector2(Point2 value) => new((float)value.X, (float)value.Y);
    public static Point2 operator +(Point2 a, Point2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Point2 operator -(Point2 a, Point2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Point2 operator *(Point2 a, double b) => new(a.X * b, a.Y * b);
    public static double Dot(Point2 a, Point2 b) => a.X * b.X + a.Y * b.Y;
    public static double Cross(Point2 a, Point2 b) => a.X * b.Y - a.Y * b.X;
}

public sealed record SourceGeometry(double MaxX, double MaxY, double WidthMm, double HeightMm)
{
    public void Validate()
    {
        static bool Positive(double value) => double.IsFinite(value) && value > 0;
        if (!Positive(MaxX) || !Positive(MaxY) || !Positive(WidthMm) || !Positive(HeightMm))
            throw new CalibrationException("Digitizer geometry must be finite and positive.");
    }

    public bool Matches(SourceGeometry other) => Close(MaxX, other.MaxX) && Close(MaxY, other.MaxY)
        && Close(WidthMm, other.WidthMm) && Close(HeightMm, other.HeightMm);
    private static bool Close(double a, double b) => Math.Abs(a - b) <= 1e-6 * Math.Max(Math.Abs(a), Math.Abs(b));

    // The same conversion as OTD's absolute output mode.
    public Point2 ToMillimeters(Point2 raw) => new(raw.X * WidthMm / MaxX, raw.Y * HeightMm / MaxY);
    public Point2 FromMillimeters(Point2 mm) => new(mm.X / WidthMm * MaxX, mm.Y / HeightMm * MaxY);

    // The full digitizer covers the full viewport. WPF supplies viewport dimensions in DIPs.
    public Vector2 ToDisplay(Point2 raw, Vector2 viewport) => (Vector2)raw / new Vector2((float)MaxX, (float)MaxY) * viewport;
}

public sealed record CalibrationSample(Point2 Position, Point2 Tilt);
public sealed record CalibrationNode(CalibrationSample[] Samples);
public sealed record CalibrationGrid(double[] PreTransformRowCoordinates, double[] PreTransformColumnCoordinates);

// The text pasted into OTD. Preparation copies everything the correction uses.
public sealed record CalibrationData(SourceGeometry SourceGeometry, CalibrationGrid Grid, CalibrationNode[][] Nodes)
{
    // Every record parameter must be present and not null. Array items are not covered by this.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    public static CalibrationData Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<CalibrationData>(json, JsonOptions)
                ?? throw new CalibrationException("Calibration data must be an object.");
        }
        catch (JsonException ex) { throw new CalibrationException($"Invalid calibration JSON: {ex.Message}"); }
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}
