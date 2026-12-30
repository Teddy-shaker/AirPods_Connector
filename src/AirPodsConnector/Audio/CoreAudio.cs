using System.Runtime.InteropServices;

namespace AirPodsConnector.Audio;

// The Windows audio COM interfaces this app needs. Method order must match the Windows headers.
// Methods named "_" are placeholders that keep the order and are never called.

internal enum DataFlow { Render, Capture, All }
internal enum Role { Console, Multimedia, Communications }

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
internal class MMDeviceEnumerator;

[ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
internal class PolicyConfigClient;

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    IMMDeviceCollection EnumAudioEndpoints(DataFlow flow, uint stateMask);
    [PreserveSig] int GetDefaultAudioEndpoint(DataFlow flow, Role role, out IMMDevice? device);
    [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice? device);
}

[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceCollection
{
    uint GetCount();
    IMMDevice Item(uint index);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice
{
    [PreserveSig] int Activate(in Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object? result);
    IPropertyStore OpenPropertyStore(uint access);
    [return: MarshalAs(UnmanagedType.LPWStr)] string GetId();
    uint GetState();
}

[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPropertyStore
{
    uint GetCount();
    PropertyKey GetAt(uint index);
    [PreserveSig] int GetValue(in PropertyKey key, out PropVariant value);
}

[ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDeviceTopology
{
    uint GetConnectorCount();
    IConnector GetConnector(uint index);
}

[ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IConnector
{
    void _GetType();
    void _GetDataFlow();
    void _ConnectTo();
    void _Disconnect();
    void _IsConnected();
    void _GetConnectedTo();
    void _GetConnectorIdConnectedTo();
    [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string? id);
}

[ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IKsControl
{
    [PreserveSig] int KsProperty(in KsPropertyRequest request, uint length, IntPtr data, uint dataLength, out uint returned);
}

/// <summary>Not documented by Microsoft, but unchanged since Windows 7. It is the only way to set the default device.</summary>
[ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPolicyConfig
{
    void _GetMixFormat();
    void _GetDeviceFormat();
    void _ResetDeviceFormat();
    void _SetDeviceFormat();
    void _GetProcessingPeriod();
    void _SetProcessingPeriod();
    void _GetShareMode();
    void _SetShareMode();
    void _GetPropertyValue();
    void _SetPropertyValue();
    [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, Role role);
}

[StructLayout(LayoutKind.Sequential)]
internal struct KsPropertyRequest
{
    public Guid Set;
    public uint Id;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal readonly record struct PropertyKey(Guid Format, uint Id)
{
    public static readonly PropertyKey ContainerId = new(new("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"), 2);
    public static readonly PropertyKey FormFactor = new(new("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"), 0);
}

[StructLayout(LayoutKind.Sequential)]
internal struct PropVariant
{
    private readonly ushort _type;
    private readonly ushort _r1, _r2, _r3;
    private readonly IntPtr _value;
    private readonly IntPtr _more;

    public readonly Guid? AsGuid() => _type == 72 && _value != 0 ? Marshal.PtrToStructure<Guid>(_value) : null; // VT_CLSID
    public readonly uint? AsUInt() => _type == 19 ? (uint)_value.ToInt64() : null; // VT_UI4

    [DllImport("ole32.dll")]
    public static extern int PropVariantClear(ref PropVariant value);
}
