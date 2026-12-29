using System.Diagnostics;
using System.Threading.Channels;
using OpenTabletDriver.Desktop.RPC;
using OpenTabletDriver.Plugin.Tablet;

namespace CalibrationSuite.Otd;

public sealed record AcquisitionOptions(int Capacity = 512, int StallMilliseconds = 2000,
    int RpcTimeoutMilliseconds = 3000);

public sealed class AcquisitionSession
{
    private readonly IAcquisitionDaemon daemon;
    private readonly Func<TabletReference?, bool> matchesTablet;
    private readonly AcquisitionOptions options;
    private readonly Func<DebugReportData, long, ReportReading> reconstruct;
    private readonly CancellationTokenSource stop = new();
    private readonly Channel<(DebugReportData Data, long Timestamp)> queue;
    private string? reason;
    private bool started;
    // Written by the report consumer and read by the UI, which must not show a stale reading.
    public ReportReading? Latest
    {
        get => Volatile.Read(ref field) is { } reading
            && Stopwatch.GetElapsedTime(reading.Timestamp).TotalMilliseconds < 500 ? reading : null;
        private set => Volatile.Write(ref field, value);
    }
    public bool RestartRequired { get; private set; }
    public event Action<ReportReading>? Reading;

    public AcquisitionSession(IAcquisitionDaemon daemon, TabletReference tablet,
        AcquisitionOptions? options = null, Func<DebugReportData, long, ReportReading>? reconstruct = null)
    {
        this.daemon = daemon;
        matchesTablet = TabletSelection.CreateMatcher(tablet);
        this.options = options ?? new();
        this.reconstruct = reconstruct ?? ReportReadingFactory.Read;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.options.Capacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.options.StallMilliseconds);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.options.RpcTimeoutMilliseconds);
        queue = Channel.CreateBounded<(DebugReportData, long)>(new BoundedChannelOptions(this.options.Capacity)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait
        });
    }

    public void Cancel(string message = "Capture stopped. Unfinished measurements are available for review or resume.")
    {
        Interlocked.CompareExchange(ref reason, message, null);
        stop.Cancel();
    }

    private void OnInvalidated(object? sender, EventArgs e) => Cancel("Daemon disconnected or connected tablets changed. Start again when the intended tablet is ready.");

    private void OnReport(object? sender, DebugReportData report)
    {
        if (stop.IsCancellationRequested)
            return;
        // Timestamp at ingress, before filtering/reconstruction. No hardware timing is available.
        if (!queue.Writer.TryWrite((report, Stopwatch.GetTimestamp())))
            Cancel("Report queue overflow. Acquisition cancelled; retry after reducing system load.");
    }

    // Session cleanup must not depend on the caller's UI synchronization context.
    public Task<string> RunAsync() => Task.Run(RunCoreAsync);

    private async Task<string> RunCoreAsync()
    {
        if (Interlocked.Exchange(ref started, true))
            throw new InvalidOperationException("Session already started.");
        daemon.DeviceReport += OnReport;
        daemon.Invalidated += OnInvalidated;
        Task? enable = null;
        Task? worker = null;
        try
        {
            var connected = TabletSelection.Single(await daemon.GetTablets().WaitAsync(RpcTimeout, stop.Token));
            if (!matchesTablet(connected))
                throw new InvalidOperationException("Connected tablet changed. Start again.");
            stop.Token.ThrowIfCancellationRequested();
            enable = daemon.SetDebug(true);
            await enable.WaitAsync(RpcTimeout, stop.Token);
            // Buffered reports may deserialize synchronously; keep cleanup independent of the worker.
            worker = Task.Run(ConsumeAsync);
            await worker.WaitAsync(stop.Token);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            reason ??= "Report consumer stalled. Acquisition cancelled; restart Calibrator if the parser does not stop.";
        }
        catch (Exception ex) { Cancel($"Acquisition stopped: {ex.Message}"); }
        finally
        {
            stop.Cancel();
            daemon.DeviceReport -= OnReport;
            daemon.Invalidated -= OnInvalidated;
            queue.Writer.TryComplete();
            if (enable != null)
                await ConfirmDebugDisabledAsync(enable);
            if (worker != null)
                await WaitForConsumerAsync(worker);
        }
        return reason ?? "Acquisition ended.";
    }

    private TimeSpan RpcTimeout => TimeSpan.FromMilliseconds(options.RpcTimeoutMilliseconds);
    private TimeSpan ConsumerTimeout => TimeSpan.FromMilliseconds(options.StallMilliseconds);

    private async Task ConfirmDebugDisabledAsync(Task enable)
    {
        // One ordered cleanup task also handles an enable reply arriving after timeout.
        var cleanup = DisableAfterEnableAsync(enable);
        try
        {
            await cleanup.WaitAsync(RpcTimeout);
        }
        catch (Exception ex)
        {
            RestartRequired = true;
            reason = $"{reason} Debug cleanup could not be confirmed ({ex.Message}). Restart OTD and Calibrator before retrying.";
            _ = ObserveAsync(cleanup);
        }
    }

    private async Task WaitForConsumerAsync(Task worker)
    {
        // The worker's own failure or cancellation has already ended this session.
        await ObserveAsync(worker.WaitAsync(TimeSpan.FromMilliseconds(200)));
        if (worker.IsCompleted)
            return;
        RestartRequired = true;
        reason += " Report parser has not stopped; restart Calibrator before retrying.";
        _ = ObserveAsync(worker);
    }

    // For failures the session has already reported: wait without throwing them again.
    private static async Task ObserveAsync(Task task) => await task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

    private async Task DisableAfterEnableAsync(Task enable)
    {
        await ObserveAsync(enable).ConfigureAwait(false); // Disable even after a failed reply.
        await daemon.SetDebug(false).ConfigureAwait(false);
    }

    private async Task ConsumeAsync()
    {
        await foreach (var (data, timestamp) in queue.Reader.ReadAllAsync(stop.Token))
        {
            stop.Token.ThrowIfCancellationRequested();
            stop.CancelAfter(ConsumerTimeout);
            if (Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds > options.StallMilliseconds)
                throw new InvalidOperationException("Report consumer stalled; stale queue discarded.");
            if (matchesTablet(data.Tablet))
            {
                var reading = reconstruct(data, timestamp);
                stop.Token.ThrowIfCancellationRequested();
                if (reading.Kind != ReadingKind.Auxiliary)
                    Latest = reading;
                Reading?.Invoke(reading);
            }
            // Waiting for the next report is ordinary pen absence, not a stalled parser.
            stop.CancelAfter(Timeout.InfiniteTimeSpan);
        }
    }
}
