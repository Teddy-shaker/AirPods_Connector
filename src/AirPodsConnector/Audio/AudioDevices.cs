using System.Runtime.InteropServices;

namespace AirPodsConnector.Audio;

internal sealed record Endpoint(string Id, DataFlow Flow, bool Active, bool IsHeadset);

/// <summary>Finds, connects and selects the Windows audio devices that belong to the AirPods.</summary>
internal static class AudioDevices
{
    private const uint AllStates = 0xF;
    private const uint ActiveState = 0x1;
    private const uint AllContexts = 23;
    private const uint HeadsetFormFactor = 5;

    private static readonly Guid BluetoothAudioProperties = new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");
    private const uint Reconnect = 0;
    private const uint DisconnectNow = 1;
    private const uint PropertyGet = 1;

    /// <summary>Lists the audio devices for one Bluetooth device, whether or not it is connected.</summary>
    public static List<Endpoint> FindFor(Guid? container, string addressHex)
    {
        var enumerator = Enumerator();
        var found = new List<Endpoint>();
        foreach (var flow in new[] { DataFlow.Render, DataFlow.Capture })
        {
            foreach (var device in Devices(enumerator, flow, AllStates))
            {
                try
                {
                    var store = device.OpenPropertyStore(0);
                    bool match = container is not null && Read(store, PropertyKey.ContainerId, v => v.AsGuid()) == container;
                    if (!match && !DriverPaths(device).Any(p => p.Contains(addressHex, StringComparison.OrdinalIgnoreCase)))
                        continue;
                    bool headset = Read(store, PropertyKey.FormFactor, v => v.AsUInt()) == HeadsetFormFactor;
                    found.Add(new(device.GetId(), flow, device.GetState() == ActiveState, headset));
                }
                catch (COMException) { } // The device went away while we were looking at it.
            }
        }
        return found;
    }

    public static bool AnyActive(IEnumerable<string> ids)
    {
        var enumerator = Enumerator();
        return ids.Any(id => enumerator.GetDevice(id, out var d) == 0 && d!.GetState() == ActiveState);
    }

    /// <summary>Asks the Bluetooth audio driver to connect or disconnect. Returns false if no driver accepted.</summary>
    public static bool Request(IEnumerable<Endpoint> endpoints, bool connect)
    {
        var enumerator = Enumerator();
        var request = new KsPropertyRequest
        {
            Set = BluetoothAudioProperties,
            Id = connect ? Reconnect : DisconnectNow,
            Flags = PropertyGet,
        };

        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var endpoint in endpoints)
            if (enumerator.GetDevice(endpoint.Id, out var device) == 0)
                paths.UnionWith(DriverPaths(device!));

        bool accepted = false;
        foreach (var path in paths)
        {
            if (enumerator.GetDevice(path, out var driver) != 0) continue;
            if (driver!.Activate(typeof(IKsControl).GUID, AllContexts, 0, out var control) != 0) continue;
            int result = ((IKsControl)control!).KsProperty(request, (uint)Marshal.SizeOf(request), 0, 0, out _);
            Log.Write($"{(connect ? "Connect" : "Disconnect")} request: 0x{result:X8}");
            accepted |= result >= 0;
        }
        return accepted;
    }

    public static string? DefaultId(DataFlow flow, Role role) =>
        Enumerator().GetDefaultAudioEndpoint(flow, role, out var device) == 0 ? device!.GetId() : null;

    public static void SetDefault(string id, params Role[] roles)
    {
        var policy = (IPolicyConfig)new PolicyConfigClient();
        foreach (var role in roles)
        {
            int result = policy.SetDefaultEndpoint(id, role);
            if (result < 0) Log.Write($"Set default device failed: 0x{result:X8}");
        }
    }

    public static List<string> ActiveIds(DataFlow flow) =>
        [.. Devices(Enumerator(), flow, ActiveState).Select(d => d.GetId())];

    private static IMMDeviceEnumerator Enumerator() => (IMMDeviceEnumerator)new MMDeviceEnumerator();

    private static IEnumerable<IMMDevice> Devices(IMMDeviceEnumerator enumerator, DataFlow flow, uint states)
    {
        var all = enumerator.EnumAudioEndpoints(flow, states);
        uint count = all.GetCount();
        for (uint i = 0; i < count; i++) yield return all.Item(i);
    }

    /// <summary>The Bluetooth drivers behind an audio device. Other kinds of driver are left out.</summary>
    private static List<string> DriverPaths(IMMDevice device)
    {
        var paths = new List<string>();
        if (device.Activate(typeof(IDeviceTopology).GUID, AllContexts, 0, out var result) != 0) return paths;
        var topology = (IDeviceTopology)result!;
        uint count = topology.GetConnectorCount();
        for (uint i = 0; i < count; i++)
            if (topology.GetConnector(i).GetDeviceIdConnectedTo(out var id) == 0 && id is not null &&
                id.Contains(@"\\?\bth", StringComparison.OrdinalIgnoreCase))
                paths.Add(id);
        return paths;
    }

    private static T? Read<T>(IPropertyStore store, in PropertyKey key, Func<PropVariant, T?> convert) where T : struct
    {
        if (store.GetValue(key, out var value) < 0) return null;
        try { return convert(value); }
        finally { _ = PropVariant.PropVariantClear(ref value); }
    }
}
