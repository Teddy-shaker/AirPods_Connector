using System.Globalization;
using System.Text.RegularExpressions;

namespace AirPodsConnector.Core;

/// <summary>Reads the Apple product ID from names such as "{0000110b-...}_VID&amp;0001004c_PID&amp;2014".</summary>
public static partial class HardwareId
{
    [GeneratedRegex(@"VID&(?:0001004c|000205ac)_PID&([0-9a-f]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex ApplePattern();

    public static ushort? AppleProductId(string name) =>
        ApplePattern().Match(name) is { Success: true } m
            ? ushort.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : null;
}
