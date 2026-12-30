namespace AirPodsConnector.Core;

/// <summary>
/// Picks the user's AirPods out of everything nearby. Broadcast addresses are random and change, so
/// they cannot be tied to the paired device. Instead we match the model and follow the closest sender.
/// </summary>
public sealed class BroadcastTracker
{
    public const int MinimumSignal = -72;
    private const int SwitchMargin = 10;
    private static readonly TimeSpan Stale = TimeSpan.FromSeconds(6);

    private ulong _address;
    private double _signal;
    private DateTimeOffset _lastSeen = DateTimeOffset.MinValue;

    /// <summary>Returns true if this broadcast should be treated as coming from the user's AirPods.</summary>
    public bool Accept(ulong address, int signal, AirPodsStatus status, ushort pairedModelId, DateTimeOffset now)
    {
        if (status.Model.Id != pairedModelId || signal < MinimumSignal) return false;

        bool sameSender = address == _address;
        if (!sameSender && now - _lastSeen < Stale && signal < _signal + SwitchMargin) return false;

        _signal = sameSender ? _signal * 0.7 + signal * 0.3 : signal;
        _address = address;
        _lastSeen = now;
        return true;
    }

    public void Reset() => _lastSeen = DateTimeOffset.MinValue;
}
