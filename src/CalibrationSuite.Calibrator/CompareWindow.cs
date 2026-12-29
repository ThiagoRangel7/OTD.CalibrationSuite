using System.Windows.Input;
using CalibrationSuite.Core;
using CalibrationSuite.Otd;

namespace CalibrationSuite.Calibrator;

public sealed class CompareWindow : FullScreenWindow
{
    private readonly CompareView view;

    public CompareWindow(AcquisitionSession acquisition, PreparedCalibration calibration, SourceGeometry geometry, DisplayGeometry display)
        : base(acquisition, display, "before / after")
    {
        Content = view = new(calibration, geometry);
        Closed += (_, _) => acquisition.Cancel("");
    }

    protected override void Press(Key key, bool repeated)
    {
        if (key == Key.Escape)
            Close();
    }

    protected override void Render() => view.Update(Acquisition.Latest);
}
