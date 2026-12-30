using AirPodsConnector.Core;

namespace AirPodsConnector.Tests;

public class StatusTests
{
    internal static byte[] Message(byte status, byte buds, byte box, byte lid = 0x31, byte link = 0, ushort model = 0x200E)
    {
        var data = new byte[27];
        new byte[] { 0x07, 0x19, 0x01, (byte)model, (byte)(model >> 8), status, buds, box, lid, 0, link }.CopyTo(data, 0);
        return data;
    }

    internal static AirPodsStatus Parse(byte status, byte buds = 0xAA, byte box = 0x05, byte lid = 0x31, byte link = 0, ushort model = 0x200E) =>
        AirPodsStatus.TryParse(Message(status, buds, box, lid, link, model))!;

    [Fact]
    public void Left_primary_reads_left_from_the_low_nibble()
    {
        var s = Parse(0b0010_0010, buds: 0x95, box: 0x13);
        Assert.Equal("AirPods Pro", s.Model.Name);
        Assert.Equal(new Battery(50, true), s.Left);
        Assert.Equal(new Battery(90, false), s.Right);
        Assert.Equal(new Battery(30, false), s.Case);
        Assert.True(s.LeftInEar);
        Assert.False(s.RightInEar);
    }

    [Fact]
    public void Right_primary_swaps_left_and_right()
    {
        var s = Parse(0b0000_0010, buds: 0x95, box: 0x53);
        Assert.Equal(new Battery(90, false), s.Left);
        Assert.Equal(new Battery(50, true), s.Right);
        Assert.True(s.Case.Charging);
        Assert.False(s.LeftInEar);
        Assert.True(s.RightInEar);
    }

    [Fact]
    public void Ear_bits_swap_again_when_the_sender_is_in_the_case()
    {
        Assert.True(Parse(0b0111_0010).RightInEar);
        Assert.True(Parse(0b0101_0010).LeftInEar);
    }

    [Fact]
    public void Fifteen_means_not_reporting()
    {
        var s = Parse(0x20, buds: 0xFA, box: 0x0F);
        Assert.Equal(100, s.Left.Percent);
        Assert.Null(s.Right.Percent);
        Assert.Null(s.Case.Percent);
    }

    [Theory]
    [InlineData(0b0101_0101, 0x31, LidState.Open)]
    [InlineData(0b0101_0101, 0x38, LidState.Closed)]
    [InlineData(0b0011_0000, 0x31, LidState.Unknown)] // sender is outside the case: old value
    [InlineData(0b0010_1010, 0x31, LidState.Unknown)]
    public void Lid_is_only_trusted_from_inside_the_case(byte status, byte lid, LidState expected) =>
        Assert.Equal(expected, Parse(status, lid: lid).Lid);

    [Fact]
    public void Over_ear_models_have_one_battery()
    {
        var s = Parse(0x20, buds: 0xF7, box: 0x1F, model: 0x200A);
        Assert.Equal(new Battery(70, true), s.Left);
        Assert.Null(s.Right.Percent);
        Assert.Null(s.WornCount);
    }

    [Fact]
    public void Ignores_other_apple_messages()
    {
        Assert.Null(AirPodsStatus.TryParse([]));
        Assert.Null(AirPodsStatus.TryParse([0x10, 0x05, 0x01]));
        Assert.Null(AirPodsStatus.TryParse(Message(0, 0, 0)[..20]));
        Assert.Null(AirPodsStatus.TryParse(Message(0, 0, 0, model: 0x2099)));
        var pairing = Message(0, 0, 0);
        pairing[2] = 0;
        Assert.Null(AirPodsStatus.TryParse(pairing));
    }

    [Theory]
    [InlineData("{0000110b-0000-1000-8000-00805f9b34fb}_VID&0001004c_PID&2014", 0x2014)]
    [InlineData("{0000110b-0000-1000-8000-00805f9b34fb}_VID&0001004C_PID&200E", 0x200E)]
    public void Reads_the_apple_product_id(string name, int expected) =>
        Assert.Equal((ushort)expected, HardwareId.AppleProductId(name));

    [Fact]
    public void Ignores_other_makers() =>
        Assert.Null(HardwareId.AppleProductId("{0000110b-0000-1000-8000-00805f9b34fb}_VID&00010075_PID&a013"));
}
