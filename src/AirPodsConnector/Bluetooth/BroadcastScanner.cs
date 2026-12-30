using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Devices.Bluetooth.Advertisement;

namespace AirPodsConnector.Bluetooth;

/// <summary>Listens for the status messages AirPods broadcast. Listening is passive: nothing is sent.</summary>
internal sealed class BroadcastScanner : IDisposable
{
    private readonly BluetoothLEAdvertisementWatcher _watcher = new() { ScanningMode = BluetoothLEScanningMode.Passive };

    public event Action<ulong, int, AirPodsStatus>? Received;

    public BroadcastScanner()
    {
        _watcher.AdvertisementFilter.Advertisement.ManufacturerData.Add(new() { CompanyId = AirPodsStatus.AppleCompanyId });
        _watcher.Received += OnReceived;
        _watcher.Stopped += (_, e) => Log.Write($"Scanner stopped: {e.Error}");
    }

    /// <summary>Safe to call often. Restarts scanning after sleep or after Bluetooth was switched off.</summary>
    public void EnsureRunning()
    {
        if (_watcher.Status is not (BluetoothLEAdvertisementWatcherStatus.Created
            or BluetoothLEAdvertisementWatcherStatus.Stopped
            or BluetoothLEAdvertisementWatcherStatus.Aborted)) return;
        try { _watcher.Start(); }
        catch (Exception e) { Log.Write($"Scanner could not start: {e.Message}"); }
    }

    private void OnReceived(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs e)
    {
        foreach (var section in e.Advertisement.GetManufacturerDataByCompanyId(AirPodsStatus.AppleCompanyId))
            if (AirPodsStatus.TryParse(section.Data.ToArray()) is { } status)
                Received?.Invoke(e.BluetoothAddress, e.RawSignalStrengthInDBm, status);
    }

    public void Dispose() => _watcher.Stop();
}
