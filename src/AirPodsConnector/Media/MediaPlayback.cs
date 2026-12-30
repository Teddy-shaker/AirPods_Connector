using Windows.Media.Control;

namespace AirPodsConnector.Media;

/// <summary>Pauses whatever is playing (Spotify, browsers and so on) and later resumes only what it paused.</summary>
internal sealed class MediaPlayback
{
    private readonly SemaphoreSlim _oneAtATime = new(1);
    private List<GlobalSystemMediaTransportControlsSession> _paused = [];

    public async Task PauseAsync()
    {
        await _oneAtATime.WaitAsync();
        try
        {
            var paused = new List<GlobalSystemMediaTransportControlsSession>();
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            foreach (var session in manager.GetSessions())
            {
                if (session.GetPlaybackInfo()?.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) continue;
                if (await session.TryPauseAsync()) paused.Add(session);
            }
            Log.Write($"AirPod removed: paused {paused.Count}");

            // Taking out the second AirPod finds nothing playing. Keep what the first one paused.
            if (paused.Count > 0) _paused = paused;
        }
        finally { _oneAtATime.Release(); }
    }

    public async Task ResumeAsync()
    {
        await _oneAtATime.WaitAsync();
        try
        {
            var sessions = _paused;
            _paused = [];
            foreach (var session in sessions) await session.TryPlayAsync();
            Log.Write($"AirPod put back: resumed {sessions.Count}");
        }
        finally { _oneAtATime.Release(); }
    }

    public void Forget() => _paused = [];
}
