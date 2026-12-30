namespace AirPodsConnector.Core;

/// <summary>
/// Decides when to connect without being asked: just after the case opens or a bud goes in an ear,
/// and only while no other device is using the AirPods, so they are never pulled off a phone.
/// </summary>
public sealed class AutoConnectPolicy
{
    private static readonly TimeSpan ArmedFor = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(20);

    /// <summary>After this long without a broadcast, the next one counts as a fresh start.</summary>
    private static readonly TimeSpan Forget = TimeSpan.FromSeconds(30);

    private LidState _lid;
    private int _worn;
    private DateTimeOffset _lastUpdate = DateTimeOffset.MinValue;
    private DateTimeOffset _armedUntil = DateTimeOffset.MinValue;
    private DateTimeOffset _quietUntil = DateTimeOffset.MinValue;

    public readonly record struct Decision(bool LidOpened, bool Connect);

    public Decision Update(AirPodsStatus status, bool connectedToPc, DateTimeOffset now)
    {
        if (now - _lastUpdate > Forget) (_lid, _worn) = (LidState.Unknown, 0);
        _lastUpdate = now;

        int worn = status.WornCount ?? 0;
        bool lidOpened = status.Lid == LidState.Open && _lid != LidState.Open;
        bool putOn = worn > 0 && _worn == 0;
        if (status.Lid != LidState.Unknown) _lid = status.Lid;
        _worn = worn;

        if (lidOpened || putOn) _armedUntil = now + ArmedFor;

        bool connect = !connectedToPc && !status.LinkedToAHost && now < _armedUntil && now >= _quietUntil;
        if (connect) Pause(now);
        return new(lidOpened, connect);
    }

    /// <summary>Holds off for a while, for example after the user disconnects by hand.</summary>
    public void Pause(DateTimeOffset now)
    {
        _armedUntil = DateTimeOffset.MinValue;
        _quietUntil = now + Cooldown;
    }
}
