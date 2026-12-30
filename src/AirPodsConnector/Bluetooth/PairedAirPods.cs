using Microsoft.Win32;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace AirPodsConnector.Bluetooth;

/// <summary>AirPods that are paired with this PC.</summary>
internal sealed record PairedAirPods(string Name, string AddressHex, Guid? Container, AirPodsModel Model)
{
    private const string ContainerProperty = "System.Devices.Aep.ContainerId";
    private const string AddressProperty = "System.Devices.Aep.DeviceAddress";

    public static async Task<List<PairedAirPods>> FindAllAsync()
    {
        var models = ReadModels();
        var found = new List<PairedAirPods>();
        var devices = await DeviceInformation.FindAllAsync(
            BluetoothDevice.GetDeviceSelectorFromPairingState(true), [ContainerProperty, AddressProperty]);
        foreach (var device in devices)
        {
            if (device.Properties.GetValueOrDefault(AddressProperty) is not string address) continue;
            string hex = address.Replace(":", "").ToUpperInvariant();
            if (models.TryGetValue(hex, out var model))
                found.Add(new(device.Name, hex, device.Properties.GetValueOrDefault(ContainerProperty) as Guid?, model));
        }
        return found;
    }

    public static async Task<bool> IsBluetoothOnAsync()
    {
        var adapter = await BluetoothAdapter.GetDefaultAsync();
        var radio = adapter is null ? null : await adapter.GetRadioAsync();
        return radio?.State == RadioState.On;
    }

    /// <summary>Windows keeps each device's product ID in the registry, so a renamed pair is still recognised.</summary>
    private static Dictionary<string, AirPodsModel> ReadModels()
    {
        var models = new Dictionary<string, AirPodsModel>();
        using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\BTHENUM");
        foreach (var service in root?.GetSubKeyNames() ?? [])
        {
            if (HardwareId.AppleProductId(service) is not { } id || AirPodsModel.Find(id) is not { } model) continue;
            using var key = root!.OpenSubKey(service);
            foreach (var instance in key?.GetSubKeyNames() ?? [])
            {
                // Instance names look like "7&1a2b3c4d&0&AABBCCDDEEFF_C00000000".
                string address = instance.Split('&')[^1].Split('_')[0].ToUpperInvariant();
                if (address.Length == 12) models[address] = model;
            }
        }
        return models;
    }
}
