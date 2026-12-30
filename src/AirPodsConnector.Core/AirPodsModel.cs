namespace AirPodsConnector.Core;

/// <param name="Id">Bluetooth product ID. The same number appears in the broadcast and in the paired device's hardware ID.</param>
/// <param name="IsHeadset">True for over-ear models, which have one battery and no charging case.</param>
public sealed record AirPodsModel(ushort Id, string Name, bool IsHeadset = false)
{
    private static readonly Dictionary<ushort, AirPodsModel> Known = new AirPodsModel[]
    {
        new(0x2002, "AirPods (1st gen)"),
        new(0x200F, "AirPods (2nd gen)"),
        new(0x2013, "AirPods (3rd gen)"),
        new(0x2019, "AirPods 4"),
        new(0x201B, "AirPods 4 (ANC)"),
        new(0x2030, "AirPods 5 (wireless charging)"),
        new(0x2036, "AirPods 5"),
        new(0x200E, "AirPods Pro"),
        new(0x2014, "AirPods Pro 2 (Lightning)"),
        new(0x2024, "AirPods Pro 2 (USB-C)"),
        new(0x2027, "AirPods Pro 3"),
        new(0x200A, "AirPods Max", IsHeadset: true),
        new(0x201F, "AirPods Max (USB-C)", IsHeadset: true),
        new(0x202D, "AirPods Max 2", IsHeadset: true),
    }.ToDictionary(m => m.Id);

    public static AirPodsModel? Find(ushort id) => Known.GetValueOrDefault(id);
}
