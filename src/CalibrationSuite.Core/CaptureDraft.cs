namespace CalibrationSuite.Core;

public sealed class CaptureDraft
{
    private readonly CalibrationGrid grid;
    private CalibrationSample?[] samples;
    // What starting over returns to: nothing for a new capture, the other measurements for a recapture.
    private CalibrationSample?[] initial;
    public CaptureSettings Settings { get; private set; }
    public SourceGeometry Geometry { get; }
    public IReadOnlyList<Point2> Poses { get; private set; }
    public bool UsesTilt => Poses.Count > 1;
    public Point2? RequestedTilt => UsesTilt ? Poses[CurrentIndex % Poses.Count] : null;
    public int Total => samples.Length;
    public int CapturedCount => samples.Count(sample => sample != null);
    public int NewCount => samples.Zip(initial).Count(pair => pair.First != null && !ReferenceEquals(pair.First, pair.Second));
    public bool Complete => !samples.Contains(null);
    public int CurrentIndex { get; private set; }
    public Point2 CurrentTarget => Target(CurrentIndex);

    public CaptureDraft(CaptureSettings settings, SourceGeometry geometry)
    {
        Settings = settings;
        Geometry = geometry;
        grid = settings.CreateGrid(geometry);
        Poses = Array.AsReadOnly(settings.CreatePoses());
        samples = new CalibrationSample?[settings.TotalCaptures];
        initial = [.. samples];
    }

    private CaptureDraft(CaptureDraft source, int firstCleared, int count)
    {
        Settings = source.Settings;
        Geometry = source.Geometry;
        grid = source.grid;
        Poses = source.Poses;
        initial = [.. source.samples];
        Array.Clear(initial, firstCleared, count);
        samples = [.. initial];
        SelectNextMissing();
    }

    public Point2 Target(int index) => new(grid.PreTransformColumnCoordinates[index / Poses.Count % Settings.ColumnCount],
        grid.PreTransformRowCoordinates[index / Poses.Count / Settings.ColumnCount]);
    public CalibrationSample? Sample(int index) => samples[index];

    // Resolve report capability before the first measurement; retain all other settings.
    public void UsePositionOnly()
    {
        if (!UsesTilt || CapturedCount != 0)
            return;
        Settings = Settings with
        {
            TiltDirections = 0,
            TiltLevels = 0
        };
        Poses = Array.AsReadOnly(Settings.CreatePoses());
        samples = new CalibrationSample?[Settings.TotalCaptures];
        initial = [.. samples];
        CurrentIndex = 0;
    }

    public CaptureDraft Recapture(int index, bool wholeNode)
    {
        if (!Complete)
            throw new CalibrationException("Finish this capture first; until then, the arrow keys go back to any pose.");
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, samples.Length);
        int start = wholeNode ? index / Poses.Count * Poses.Count : index;
        return new(this, start, wholeNode ? Poses.Count : 1);
    }

    public void Move(int poses) => CurrentIndex = Math.Clamp(CurrentIndex + poses, 0, samples.Length - 1);

    public void Restart()
    {
        samples = [.. initial];
        CurrentIndex = 0;
        SelectNextMissing();
    }

    // Looks ahead first, so a pose skipped on purpose comes back at the end.
    private void SelectNextMissing()
    {
        int next = Array.IndexOf(samples, null, CurrentIndex);
        if (next < 0)
            next = Array.IndexOf(samples, null);
        if (next >= 0)
            CurrentIndex = next;
    }

    public void Store(CalibrationSample sample)
    {
        if (Complete)
            throw new InvalidOperationException("Capture is already complete.");

        int index = CurrentIndex;
        int nodeStart = index / Poses.Count * Poses.Count;
        int capturedInNode = 1;
        for (int i = nodeStart; i < nodeStart + Poses.Count; i++)
        {
            if (i == index || samples[i] is not { } existing)
                continue;
            if (existing.Tilt == sample.Tilt)
                throw new CalibrationException("Same tilt as another pose · change it slightly, then Space");
            capturedInNode++;
        }

        if (capturedInNode == Poses.Count)
        {
            CalibrationSample[] node = samples[nodeStart..(nodeStart + Poses.Count)]!;
            node[index % Poses.Count] = sample;
            try
            {
                NodeMesh.Prepare(node, CurrentTarget);
            }
            catch (CalibrationException) { throw new CalibrationException("Unusable tilt coverage · go back and measure a pose again"); }
        }

        // Commit only after every validation succeeds; failed replacements preserve the old sample.
        samples[index] = sample;
        SelectNextMissing();
    }

    public CalibrationData ToData()
    {
        if (!Complete)
            throw new CalibrationException("Capture every requested pose before accepting.");
        return new(Geometry, new([.. grid.PreTransformRowCoordinates], [.. grid.PreTransformColumnCoordinates]),
            samples.Cast<CalibrationSample>()
                .Chunk(Poses.Count).Select(node => new CalibrationNode(node))
                .Chunk(Settings.ColumnCount).ToArray());
    }
}
