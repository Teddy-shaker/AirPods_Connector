using AirPodsConnector.Core;
using static AirPodsConnector.Tests.StatusTests;

namespace AirPodsConnector.Tests;

public class BehaviourTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static DateTimeOffset At(double s) => T0.AddSeconds(s);

    private static AirPodsStatus InCase(bool open, byte link = 0) => Parse(0b0101_0101, lid: (byte)(open ? 0x31 : 0x38), link: link);
    private static AirPodsStatus Worn(byte link = 0) => Parse(0b0010_1010, link: link);

    [Fact]
    public void Opening_the_case_connects_once()
    {
        var p = new AutoConnectPolicy();
        Assert.False(p.Update(InCase(false), false, At(0)).Connect);
        Assert.Equal(new(true, true), p.Update(InCase(true), false, At(1)));
        Assert.Equal(new(false, false), p.Update(InCase(true), false, At(2)));
        Assert.False(p.Update(InCase(true), false, At(25)).Connect);
    }

    [Fact]
    public void Putting_a_bud_in_connects() =>
        Assert.True(new AutoConnectPolicy().Update(Worn(), false, At(0)).Connect);

    [Fact]
    public void Never_takes_them_from_another_device()
    {
        var p = new AutoConnectPolicy();
        Assert.False(p.Update(Worn(link: 5), false, At(0)).Connect);
        Assert.True(p.Update(Worn(), false, At(3)).Connect);

        var late = new AutoConnectPolicy();
        late.Update(Worn(link: 5), false, At(0));
        Assert.False(late.Update(Worn(), false, At(15)).Connect);
    }

    [Fact]
    public void Does_nothing_when_connected_or_just_disconnected_by_hand()
    {
        Assert.False(new AutoConnectPolicy().Update(Worn(), true, At(0)).Connect);
        var p = new AutoConnectPolicy();
        p.Pause(At(0));
        Assert.False(p.Update(Worn(), false, At(1)).Connect);
    }

    [Fact]
    public void Removing_a_bud_pauses_and_putting_it_back_resumes()
    {
        var d = new EarDetector();
        EarAction[] seen = [.. new[] { 2, 2, 1, 1, 0, 0, 1, 1, 2, 2 }.Select(d.Update).Where(a => a != EarAction.None)];
        Assert.Equal([EarAction.Pause, EarAction.Resume], seen);
    }

    [Fact]
    public void One_bad_reading_is_ignored()
    {
        var d = new EarDetector();
        Assert.All(new[] { 2, 2, 0, 2, 1, 2 }.Select(d.Update).ToArray(), a => Assert.Equal(EarAction.None, a));
    }

    [Fact]
    public void Tracker_follows_the_closest_matching_model()
    {
        var t = new BroadcastTracker();
        var s = Worn();
        Assert.False(t.Accept(1, -50, s, 0x2014, At(0)));  // another model
        Assert.False(t.Accept(1, -90, s, 0x200E, At(0)));  // too far
        Assert.True(t.Accept(1, -50, s, 0x200E, At(0)));
        Assert.False(t.Accept(2, -48, s, 0x200E, At(1)));  // not clearly closer
        Assert.True(t.Accept(3, -35, s, 0x200E, At(2)));   // clearly closer
        Assert.True(t.Accept(2, -60, s, 0x200E, At(20)));  // the old sender went quiet
    }
}
