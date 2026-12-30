using Windows.Media.Control;

namespace AirPodsConnector.Media;

/// <summary>Pauses whatever is playing (Spotify, browsers and so on) and later resumes only what it paused.</summary>
internal sealed class MediaPlayback
{
    private readonly List<GlobalSystemMediaTransportControlsSession> _paused = [];

    public async Task PauseAsync()
    {
        _paused.Clear();
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        foreach (var session in manager.GetSessions())
        {
            if (session.GetPlaybackInfo()?.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) continue;
            if (await session.TryPauseAsync()) _paused.Add(session);
        }
    }

    public async Task ResumeAsync()
    {
        var sessions = _paused.ToArray();
        _paused.Clear();
        foreach (var session in sessions) await session.TryPlayAsync();
    }

    public void Forget() => _paused.Clear();
}
