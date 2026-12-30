namespace AirPodsConnector.Core;

/// <summary>
/// Picks the user's AirPods out of everything nearby. Broadcast addresses are random and change, so
/// they cannot be tied to the paired device. Instead we match the model and follow the closest sender.
/// </summary>
public sealed class BroadcastTracker
{
    /// <summary>How close AirPods must be before we start following them.</summary>
    public const int MinimumSignal = -72;

    /// <summary>Once followed, they may get this weak. A head or hand in the way easily costs 20 dB.</summary>
    private const int KeepSignal = -90;
    private const int SwitchMargin = 10;
    private static readonly TimeSpan Stale = TimeSpan.FromSeconds(6);

    private ulong _address;
    private double _signal;
    private DateTimeOffset _lastSeen = DateTimeOffset.MinValue;

    /// <summary>Returns true if this broadcast should be treated as coming from the user's AirPods.</summary>
    public bool Accept(ulong address, int signal, AirPodsStatus status, ushort pairedModelId, DateTimeOffset now)
    {
        if (status.Model.Id != pairedModelId) return false;

        bool fresh = now - _lastSeen < Stale;
        bool sameSender = address == _address;
        if (signal < (sameSender && fresh ? KeepSignal : MinimumSignal)) return false;
        if (!sameSender && fresh && signal < _signal + SwitchMargin) return false;

        _signal = sameSender ? _signal * 0.7 + signal * 0.3 : signal;
        _address = address;
        _lastSeen = now;
        return true;
    }

    public void Reset() => _lastSeen = DateTimeOffset.MinValue;
}
