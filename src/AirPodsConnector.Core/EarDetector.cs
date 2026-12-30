namespace AirPodsConnector.Core;

public enum EarAction { None, Pause, Resume }

/// <summary>Turns "how many buds are worn" into pause and resume, ignoring one-off bad readings.</summary>
public sealed class EarDetector
{
    private const int ReadingsNeeded = 2;

    private int? _stable;
    private int _candidate;
    private int _readings;
    private int? _resumeAt;

    public EarAction Update(int worn)
    {
        if (worn == _stable) { _readings = 0; return EarAction.None; }

        if (_readings == 0 || worn != _candidate) (_candidate, _readings) = (worn, 0);
        if (++_readings < ReadingsNeeded) return EarAction.None;

        int? before = _stable;
        _stable = worn;
        _readings = 0;

        if (before is null) return EarAction.None;
        if (worn < before)
        {
            if (_resumeAt is not null) return EarAction.None;
            _resumeAt = before;
            return EarAction.Pause;
        }
        if (_resumeAt is null || worn < _resumeAt) return EarAction.None;
        _resumeAt = null;
        return EarAction.Resume;
    }

    public void Reset() => (_stable, _readings, _resumeAt) = (null, 0, null);
}
