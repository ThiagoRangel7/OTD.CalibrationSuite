using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using CalibrationSuite.Core;
using CalibrationSuite.Otd;
using Microsoft.Win32;
using OpenTabletDriver.Plugin.Tablet;

namespace CalibrationSuite.Calibrator;

public sealed class MainWindow : Window
{
    private readonly DaemonConnection daemon = new();
    private readonly CalibrationWorkspace workspace = new();
    private readonly CaptureSettingsPanel settings = new();
    private readonly TextBlock tabletName = Ui.Heading("Connecting to OTD…", 14);
    private readonly TextBlock tabletDetail = Ui.Text("Connect one display tablet and start OTD.", 12, Ui.Muted);
    private readonly TextBlock total = Ui.Heading("", 17);
    private readonly TextBlock state = Ui.Text();
    private readonly TextBlock status = Ui.Text();
    private readonly Button start = new() { Content = "Calibrate", IsEnabled = false };
    private readonly Button resume = new() { Content = "Resume Capture", Visibility = Visibility.Collapsed };
    private readonly Button review = new() { Content = "Review Calibration", IsEnabled = false };
    private readonly Button copy = new() { Content = "Copy Calibration", IsEnabled = false };
    private readonly CancellationTokenSource lifetime = new();
    private AcquisitionSession? acquisition;
    private TabletReference? readyTablet;
    private bool running, restartRequired, closingAccepted;

    public MainWindow()
    {
        SetResourceReference(StyleProperty, typeof(Window));
        Title = "Calibration Suite";
        Width = Math.Min(920, SystemParameters.WorkArea.Width);
        Height = Math.Min(850, SystemParameters.WorkArea.Height);
        MinWidth = 560;
        MinHeight = 420;
        var intro = Ui.Text("Move this window to your tablet screen, then calibrate.");
        intro.Margin = new(0, 4, 0, 16);
        tabletDetail.Margin = new(0, 4, 0, 0);
        var connectionCard = Ui.Card(new StackPanel { Children = { tabletName, tabletDetail } });
        connectionCard.Margin = new(0, 0, 0, 12);
        total.Margin = new(0, 0, 0, 10);
        var actions = new WrapPanel();
        foreach (var button in new[] { start, resume, review, copy })
        {
            button.Margin = new(0, 0, 8, 8);
            actions.Children.Add(button);
        }
        Ui.Primary(start);
        copy.ToolTip = CalibrationWorkspace.CopyReminder;
        var setupHint = Ui.Text("Close OTD's tablet debugger. Aim with the nib; you may lift or pause between captures.", 12, Ui.Muted);
        setupHint.Margin = new(0, 0, 0, 12);
        state.Margin = new(0, 0, 0, 4);
        var saveHint = Ui.Text("Accepted data → Copy → paste in OTD → Save. Measurements stay in this app session until saved in OTD.", 12, Ui.Muted);
        status.Margin = new(0, 12, 0, 0);
        status.Foreground = Ui.Accent;
        Content = new ScrollViewer
        {
            Background = Ui.Brush("#F5F7FB"),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new StackPanel
            {
                Margin = new(24),
                Children =
                {
                    Ui.Heading("Calibration Suite", 28), intro, connectionCard, settings,
                    total, actions, setupHint, state, saveHint, status
                }
            }
        };
        settings.Changed += Refresh;
        Loaded += async (_, _) => await MonitorTabletAsync();
        start.Click += async (_, _) => await CaptureAsync(true);
        resume.Click += async (_, _) => await CaptureAsync(false);
        review.Click += async (_, _) => await ReviewAsync();
        copy.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(workspace.CopyPayload());
                status.Text = "✓ Calibration copied. Paste into OTD's Calibration data field and Save.";
            }
            catch (Exception ex) { status.Text = $"Could not copy calibration: {ex.Message}. Try Copy Calibration again."; }
        };
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        Closing += OnClosing;
        Closed += (_, _) => SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        Refresh();
    }

    private void Refresh()
    {
        bool ready = readyTablet != null && !running && !restartRequired;
        settings.IsEnabled = !running;
        start.IsEnabled = false;
        try
        {
            var value = settings.Read(readyTablet == null ? null : CaptureDevice.Geometry(readyTablet));
            int poses = value.PoseCount;
            int count = value.TotalCaptures;
            total.Foreground = Ui.Ink;
            total.Text = $"Up to {count} captures  ·  {value.RowCount} × {value.ColumnCount} targets  ·  {poses} poses each";
            start.IsEnabled = ready;
        }
        catch (CalibrationException)
        {
            total.Foreground = Ui.Error;
            total.Text = "Check capture settings before starting.";
        }
        resume.Visibility = workspace.Session != null ? Visibility.Visible : Visibility.Collapsed;
        resume.IsEnabled = ready;
        review.IsEnabled = !running && workspace.HasSessionData;
        copy.IsEnabled = !running && workspace.Working != null;
        state.Text = (workspace.Session is { } draft ? $"Unfinished capture: {draft.CapturedCount}/{draft.Total}. " : "")
            + (workspace.Candidate != null ? "Candidate awaits review and acceptance. " : "")
            + (workspace.Working != null ? "Accepted calibration available — session only." : "No accepted calibration yet.");
    }

    private async Task MonitorTabletAsync()
    {
        while (!lifetime.IsCancellationRequested)
        {
            if (!running && !restartRequired)
            {
                try
                {
                    await daemon.Connect().WaitAsync(TimeSpan.FromSeconds(3), lifetime.Token);
                    var tablet = TabletSelection.Single(await daemon.GetTablets().WaitAsync(TimeSpan.FromSeconds(3), lifetime.Token));
                    if (!running && !lifetime.IsCancellationRequested)
                    {
                        readyTablet = tablet;
                        tabletName.Text = "● Ready · " + tablet.Properties.Name;
                        tabletName.Foreground = Ui.Ink;
                        tabletDetail.Text = "Display tablet · full-area mapping. No reported tilt: positions only.";
                    }
                }
                catch (Exception ex)
                {
                    if (!running)
                    {
                        readyTablet = null;
                        tabletName.Text = "Waiting for OTD / tablet";
                        tabletName.Foreground = Ui.Ink;
                        tabletDetail.Text = $"Start OTD and connect one display tablet. {ex.Message}";
                    }
                }
                Refresh();
            }
            try
            {
                await Task.Delay(1000, lifetime.Token);
            }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task CaptureAsync(bool newCapture, bool openReview = true)
    {
        if (newCapture && (workspace.Session != null || workspace.Candidate != null)
            && MessageBox.Show(this, "Start a new calibration and discard unaccepted measurements? Accepted data is preserved.",
                "New calibration", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        await AcquireAsync((tablet, geometry, session, display) =>
        {
            if (newCapture)
                workspace.Begin(settings.Read(), geometry);
            var draft = workspace.Session ?? throw new CalibrationException("No unfinished capture to resume.");
            if (!draft.Geometry.Matches(geometry))
                throw new CalibrationException("Tablet geometry changed. Start a new calibration.");
            var controller = new CaptureController(draft);
            session.Reading += controller.Read;
            return new CaptureWindow(session, controller, draft, tablet.Properties.Name, display);
        });
        if (workspace.Session is not { Complete: true })
            return;
        workspace.Finish();
        Refresh();
        if (openReview && !lifetime.IsCancellationRequested)
            await ReviewAsync();
    }

    private Task<bool> CompareAsync(CaptureDraft draft) => AcquireAsync((_, geometry, session, display) =>
        new CompareWindow(session, PreparedCalibration.Prepare(draft.ToData(), geometry), geometry, display));

    // Keeps the window open while OTD sends raw reports. False when something other than the user ended it.
    private async Task<bool> AcquireAsync(Func<TabletReference, SourceGeometry, AcquisitionSession, DisplayGeometry, FullScreenWindow> open)
    {
        if (running || restartRequired || lifetime.IsCancellationRequested)
            return false;
        running = true;
        Refresh();
        FullScreenWindow? window = null;
        bool closed = false;
        try
        {
            var tablet = TabletSelection.Single(await daemon.GetTablets().WaitAsync(TimeSpan.FromSeconds(3), lifetime.Token));
            lifetime.Token.ThrowIfCancellationRequested();
            acquisition = new(daemon, tablet);
            window = open(tablet, CaptureDevice.Geometry(tablet), acquisition, DisplayGeometry.ForWindow(this));
            window.Owner = this;
            window.GeometryChanged += CancelForDisplayChange;
            window.Closed += (_, _) => closed = true;
            window.Show();
            status.Text = await acquisition.RunAsync();
            restartRequired = acquisition.RestartRequired;
            return closed;
        }
        catch (Exception ex)
        {
            status.Text = ex.Message;
            return false;
        }
        finally
        {
            window?.Close();
            acquisition = null;
            running = false;
            Refresh();
            if (lifetime.IsCancellationRequested)
                Close();
        }
    }

    private async Task ReviewAsync()
    {
        CaptureDraft? compared = null;
        while (!lifetime.IsCancellationRequested)
        {
            var window = new ReviewWindow(workspace, compared) { Owner = this };
            window.ShowDialog();
            Refresh();
            compared = window.CompareRequested;
            if (compared != null)
            {
                if (await CompareAsync(compared))
                    continue;
                return;
            }
            if (!window.RecaptureRequested)
                return;
            await CaptureAsync(false, openReview: false);
            if (workspace.Session != null)
                return;
        }
    }

    private void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(CancelForDisplayChange);
    private void CancelForDisplayChange() => acquisition?.Cancel("Display geometry/DPI changed. Move this window to the tablet screen and resume with fresh geometry.");
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!closingAccepted && workspace.HasSessionData && MessageBox.Show(this, CalibrationWorkspace.CloseReminder,
            "Session measurements", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        closingAccepted = true;
        e.Cancel = running;
        lifetime.Cancel();
        acquisition?.Cancel();
    }
}
