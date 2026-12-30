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

    private static EarAction[] Ears(params int[] worn)
    {
        var d = new EarDetector();
        return [.. worn.Select(d.Update).Where(a => a != EarAction.None)];
    }

    [Fact]
    public void Removing_a_bud_pauses_and_putting_it_back_resumes() =>
        Assert.Equal([EarAction.Pause, EarAction.Resume], Ears(2, 2, 1, 1, 2, 2));

    [Fact]
    public void One_message_is_enough_to_pause()
    {
        // Captured from AirPods Pro 2: the second removal was reported only once.
        byte[] statuses = [0x2B, 0x29, 0x29, 0x29, 0x2B, 0x2B, 0x29, 0x2B];
        Assert.Equal([EarAction.Pause, EarAction.Resume, EarAction.Pause, EarAction.Resume],
            Ears([.. statuses.Select(b => Parse(b).WornCount!.Value)]));
    }

    [Fact]
    public void Each_bud_removed_pauses_again() => // The user may have pressed play in between.
        Assert.Equal([EarAction.Pause, EarAction.Pause, EarAction.Resume], Ears(2, 1, 0, 1));

    [Fact]
    public void First_reading_does_nothing() => Assert.Empty(Ears(0));

    [Fact]
    public void Tracker_keeps_following_when_the_signal_dips()
    {
        var t = new BroadcastTracker();
        Assert.True(t.Accept(1, -60, Worn(), 0x200E, At(0)));
        Assert.True(t.Accept(1, -85, Worn(), 0x200E, At(1)));
        Assert.False(t.Accept(1, -95, Worn(), 0x200E, At(2)));
        Assert.False(t.Accept(1, -85, Worn(), 0x200E, At(30))); // gone too long: must be close again
    }

    [Fact]
    public void Two_buds_of_one_pair_are_matched_by_level()
    {
        // Captured from AirPods Pro 2 with both worn: the case level is not sent.
        var worn = Parse(0x2B, buds: 0x99, box: 0x8F, lid: 0x16, link: 5, model: 0x2024);
        Assert.Null(worn.Case.Percent);
        Assert.Equal(2, worn.WornCount);

        Assert.True(Parse(0x71, buds: 0x99, box: 0x07, model: 0x2024).LooksLikeSamePairAs(worn));
        Assert.False(Parse(0x71, buds: 0x59, box: 0x07, model: 0x2024).LooksLikeSamePairAs(worn));
        Assert.False(Parse(0x71, buds: 0x99, box: 0x07, model: 0x2014).LooksLikeSamePairAs(worn));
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
