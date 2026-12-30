using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace AirPodsConnector.Bluetooth;

/// <summary>Finds AirPods in pairing mode and pairs the one the user picks.</summary>
internal sealed class Pairing
{
    private DeviceWatcher? _watcher;

    public event Action<DeviceInformation>? Found;
    public event Action<string>? Lost;

    public void Start()
    {
        if (_watcher is not null) return;
        _watcher = DeviceInformation.CreateWatcher(BluetoothDevice.GetDeviceSelectorFromPairingState(false));
        _watcher.Added += (_, d) => { if (d.Name.Contains("AirPods", StringComparison.OrdinalIgnoreCase)) Found?.Invoke(d); };
        _watcher.Removed += (_, d) => Lost?.Invoke(d.Id);
        _watcher.Updated += (_, _) => { }; // Windows only reports removals when this has a handler.
        _watcher.Start();
    }

    public void Stop()
    {
        if (_watcher?.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted) _watcher.Stop();
        _watcher = null;
    }

    public static async Task<bool> PairAsync(DeviceInformation device)
    {
        var custom = device.Pairing.Custom;
        custom.PairingRequested += Accept;
        try
        {
            var result = await custom.PairAsync(DevicePairingKinds.ConfirmOnly);
            Log.Write($"Pairing: {result.Status}");
            return result.Status is DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired;
        }
        finally { custom.PairingRequested -= Accept; }

        static void Accept(DeviceInformationCustomPairing sender, DevicePairingRequestedEventArgs e) => e.Accept();
    }
}
