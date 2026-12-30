namespace AirPodsConnector.Core;

/// <summary>Battery level in steps of 10. <see cref="Percent"/> is null when that part is not reporting.</summary>
public readonly record struct Battery(int? Percent, bool Charging);

public enum LidState { Unknown, Open, Closed }

/// <summary>One decoded status broadcast. For over-ear models <see cref="Left"/> holds the only battery.</summary>
public sealed record AirPodsStatus(
    AirPodsModel Model,
    Battery Left,
    Battery Right,
    Battery Case,
    bool LeftInEar,
    bool RightInEar,
    LidState Lid,
    bool LinkedToAHost)
{
    public const ushort AppleCompanyId = 0x004C;

    private const byte ProximityType = 0x07;
    private const byte ProximityLength = 0x19;
    private const byte PairedFormat = 0x01;

    /// <summary>Number of buds being worn, or null for models that do not report it.</summary>
    public int? WornCount => Model.IsHeadset ? null : (LeftInEar ? 1 : 0) + (RightInEar ? 1 : 0);

    /// <summary>
    /// Each bud broadcasts by itself, and only one inside the case knows the case level.
    /// Matching bud levels tell us that two senders belong to the same pair.
    /// </summary>
    public bool LooksLikeSamePairAs(AirPodsStatus other) =>
        Model == other.Model && Left.Percent == other.Left.Percent && Right.Percent == other.Right.Percent;

    /// <summary>
    /// Decodes Apple manufacturer data (the bytes after the company ID). Layout:
    /// [0] type, [1] length, [2] format, [3..4] model, [5] status bits, [6] bud batteries,
    /// [7] charging bits and case battery, [8] lid, [9] colour, [10] link state, [11..] encrypted.
    /// </summary>
    public static AirPodsStatus? TryParse(ReadOnlySpan<byte> data)
    {
        if (data.Length < ProximityLength + 2 || data[0] != ProximityType ||
            data[1] != ProximityLength || data[2] != PairedFormat)
            return null;

        if (AirPodsModel.Find((ushort)(data[3] | data[4] << 8)) is not { } model)
            return null;

        byte status = data[5];
        int low = data[6] & 0x0F, high = data[6] >> 4;
        int charging = data[7] >> 4;
        bool linked = data[10] != 0;

        if (model.IsHeadset)
            return new(model, new(ToPercent(low), Bit(charging, 0)), default, default,
                false, false, LidState.Unknown, linked);

        // Values are ordered by "primary" bud. When the right bud is primary, left and right swap.
        bool swapped = !Bit(status, 5);
        bool senderInCase = Bit(status, 6);
        bool bothInCase = Bit(status, 2);

        var left = new Battery(ToPercent(swapped ? high : low), Bit(charging, swapped ? 1 : 0));
        var right = new Battery(ToPercent(swapped ? low : high), Bit(charging, swapped ? 0 : 1));
        var box = new Battery(ToPercent(data[7] & 0x0F), Bit(charging, 2));

        // The ear bits swap once more when the bud that is broadcasting sits in the case.
        bool earSwapped = swapped ^ senderInCase;
        bool leftInEar = Bit(status, earSwapped ? 3 : 1);
        bool rightInEar = Bit(status, earSwapped ? 1 : 3);

        // A bud outside the case sends an old lid value, so only trust one that is inside.
        var lid = !(senderInCase || bothInCase) ? LidState.Unknown
            : Bit(data[8], 3) ? LidState.Closed : LidState.Open;

        return new(model, left, right, box, leftInEar, rightInEar, lid, linked);
    }

    private static bool Bit(int value, int index) => (value >> index & 1) != 0;

    private static int? ToPercent(int nibble) => nibble == 15 ? null : Math.Min(nibble, 10) * 10;
}
