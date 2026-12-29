using OpenTabletDriver.Desktop;
using OpenTabletDriver.Desktop.Contracts;
using OpenTabletDriver.Desktop.Reflection;
using OpenTabletDriver.Desktop.RPC;
using OpenTabletDriver.Plugin.Tablet;

namespace CalibrationSuite.Otd;

public interface IAcquisitionDaemon
{
    event EventHandler<DebugReportData>? DeviceReport;
    event EventHandler? Invalidated;
    Task SetDebug(bool enabled);
    Task<TabletReference[]> GetTablets();
}

public sealed class DaemonConnection : IAcquisitionDaemon
{
    private readonly RpcClient<IDriverDaemon> client;
    private IDriverDaemon Daemon => client.Instance ?? throw new InvalidOperationException("Not connected to OTD.");
    private Task? connecting;
    public event EventHandler<DebugReportData>? DeviceReport;
    public event EventHandler? Invalidated;

    public DaemonConnection(string pipeName = "OpenTabletDriver.Daemon")
    {
        client = new(pipeName);
        client.Disconnected += (_, _) =>
        {
            connecting = null;
            Invalidated?.Invoke(this, EventArgs.Empty);
        };
    }

    // OTD cannot cancel a pending connection, so every retry waits for the same one.
    public Task Connect()
    {
        if (connecting?.IsFaulted == true)
            connecting = null;
        return connecting ??= Initialize();
    }

    private async Task Initialize()
    {
        if (!client.IsConnected)
            await client.Connect().ConfigureAwait(false);
        AppInfo.Current = await Daemon.GetApplicationInfo().ConfigureAwait(false);
        // Rebuilding a report needs its type, which can come from an installed plugin.
        AppInfo.PluginManager = new DesktopPluginManager();
        AppInfo.PluginManager.Load();
        Daemon.DeviceReport += (_, report) => DeviceReport?.Invoke(this, report);
        Daemon.TabletsChanged += (_, _) => Invalidated?.Invoke(this, EventArgs.Empty);
    }

    public Task SetDebug(bool enabled) => Daemon.SetTabletDebug(enabled);
    public async Task<TabletReference[]> GetTablets() => [.. await Daemon.GetTablets().ConfigureAwait(false)];
}
