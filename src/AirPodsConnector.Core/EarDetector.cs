namespace AirPodsConnector.Core;

public enum EarAction { None, Pause, Resume }

/// <summary>
/// Turns "how many buds are worn" into pause and resume. It acts on the first message, because
/// Windows only receives about one a second and a bud can be out and back within a single message.
/// </summary>
public sealed class EarDetector
{
    private int? _worn;

    public EarAction Update(int worn)
    {
        int before = _worn ?? worn;
        _worn = worn;
        return worn < before ? EarAction.Pause : worn > before ? EarAction.Resume : EarAction.None;
    }

    public void Reset() => _worn = null;
}
