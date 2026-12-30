using System.Windows.Threading;
using AirPodsConnector.Audio;
using AirPodsConnector.Bluetooth;
using AirPodsConnector.Media;

namespace AirPodsConnector;

internal enum LinkState { NoBluetooth, NotPaired, Disconnected, Connecting, Connected }

/// <summary>
/// Ties everything together. All state lives on the UI thread; slow Windows calls run in the background.
/// </summary>
internal sealed class ConnectorService(Settings settings, Dispatcher ui) : IDisposable
{
    private static readonly TimeSpan BroadcastLifetime = TimeSpan.FromSeconds(30);
    private const int ConnectAttempts = 3;

    private readonly BroadcastScanner _scanner = new();
    private readonly BroadcastTracker _tracker = new();
    private readonly AutoConnectPolicy _autoConnect = new();
    private readonly EarDetector _ears = new();
    private readonly MediaPlayback _media = new();
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background, ui) { Interval = TimeSpan.FromSeconds(3) };

    private List<Endpoint> _endpoints = [];
    private string? _pcMicrophone;
    private DateTimeOffset _statusTime;
    private bool _refreshing;
    private bool _changingLink;
    private int _tick;
    private (LinkState, PairedAirPods?, AirPodsStatus?, int?, string?)? _lastView;

    public LinkState Link { get; private set; } = LinkState.Disconnected;
    public PairedAirPods? Device { get; private set; }
    public AirPodsStatus? Status { get; private set; }

    /// <summary>The last case level for this model. The case only reports while an AirPod is inside it.</summary>
    public CaseReading? LastCase => settings.LastCase is { } c && c.ModelId == Device?.Model.Id ? c : null;

    /// <summary>Set when the last connect or disconnect did not work.</summary>
    public string? Problem { get; private set; }

    public event Action? Changed;
    public event Action? CaseOpened;

    public void Start()
    {
        _scanner.Received += (address, signal, status) => ui.BeginInvoke(() => OnBroadcast(address, signal, status));
        _timer.Tick += async (_, _) => await RefreshAsync(full: _tick++ % 5 == 0);
        _timer.Start();
        _ = RefreshAsync(full: true);
    }

    public async Task RefreshAsync(bool full)
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            if (full)
            {
                if (!await PairedAirPods.IsBluetoothOnAsync())
                {
                    _endpoints = [];
                    SetLink(LinkState.NoBluetooth);
                    return;
                }
                _scanner.EnsureRunning();

                var pairs = await PairedAirPods.FindAllAsync();
                var candidates = await Task.Run(() =>
                    pairs.Select(p => (Pair: p, Endpoints: AudioDevices.FindFor(p.Container, p.AddressHex))).ToList());

                // With several pairs, prefer the one in use, then the one we already follow.
                var pick = candidates.OrderByDescending(c => c.Endpoints.Any(e => e.Active))
                    .ThenByDescending(c => c.Pair.AddressHex == Device?.AddressHex).FirstOrDefault();
                if (pick.Pair?.AddressHex != Device?.AddressHex) ForgetStatus();
                Device = pick.Pair;
                _endpoints = pick.Endpoints ?? [];
            }

            if (Status is not null && DateTimeOffset.Now - _statusTime > BroadcastLifetime) Status = null;

            if (Device is null) { if (full) SetLink(LinkState.NotPaired); return; }
            if (_changingLink || Link == LinkState.NoBluetooth && !full) return;

            var ids = _endpoints.Select(e => e.Id).ToList();
            var (active, microphone) = await Task.Run(() =>
                (AudioDevices.AnyActive(ids), AudioDevices.DefaultId(DataFlow.Capture, Role.Communications)));

            if (_changingLink) return;
            if (microphone is not null && !ids.Contains(microphone)) _pcMicrophone = microphone;

            bool justConnected = active && Link != LinkState.Connected;
            SetLink(active ? LinkState.Connected : LinkState.Disconnected);
            if (justConnected) await SelectSoundAsync();
        }
        catch (Exception e) { Log.Write($"Refresh failed: {e}"); }
        finally { _refreshing = false; }
    }

    public Task ConnectAsync() => ChangeLinkAsync(connect: true);

    public Task DisconnectAsync()
    {
        _autoConnect.Pause(DateTimeOffset.Now);
        return ChangeLinkAsync(connect: false);
    }

    private async Task ChangeLinkAsync(bool connect)
    {
        if (_changingLink || Device is not { } device) return;
        _changingLink = true;
        Problem = null;
        if (connect) SetLink(LinkState.Connecting);
        bool done = false;
        try
        {
            for (int attempt = 1; attempt <= ConnectAttempts && !done; attempt++)
            {
                var endpoints = await Task.Run(() => AudioDevices.FindFor(device.Container, device.AddressHex));
                _endpoints = endpoints;
                Log.Write($"{(connect ? "Connect" : "Disconnect")} attempt {attempt}, {endpoints.Count} audio devices");
                if (await Task.Run(() => AudioDevices.Request(endpoints, connect)))
                    done = await WaitForAsync(connect, TimeSpan.FromSeconds(6));
                else
                    await Task.Delay(1000);
            }
        }
        catch (Exception e) { Log.Write($"Changing the connection failed: {e}"); }
        finally { _changingLink = false; }

        if (!done)
            Problem = connect
                ? "Couldn't connect. Open the case lid next to your PC and try again."
                : "Couldn't disconnect. Try again in a moment.";
        SetLink(done == connect ? LinkState.Connected : LinkState.Disconnected);
        if (done && connect) await SelectSoundAsync();
    }

    private async Task<bool> WaitForAsync(bool active, TimeSpan limit)
    {
        var ids = _endpoints.Select(e => e.Id).ToList();
        for (var end = DateTimeOffset.Now + limit; DateTimeOffset.Now < end; await Task.Delay(300))
            if (await Task.Run(() => AudioDevices.AnyActive(ids)) == active) return true;
        return false;
    }

    /// <summary>
    /// Sends sound to the AirPods and keeps the PC's own microphone. Using the AirPods microphone
    /// makes Bluetooth drop to call quality, which is why music can suddenly sound bad on Windows.
    /// </summary>
    private async Task SelectSoundAsync()
    {
        if (Device is not { } device) return;
        bool switchSound = settings.SwitchSound, keepMicrophone = settings.KeepPcMicrophone;
        string? previous = _pcMicrophone;
        try
        {
            await Task.Delay(1000); // Windows picks its own defaults first; ours must come after.
            await Task.Run(() =>
            {
                var own = AudioDevices.FindFor(device.Container, device.AddressHex);
                var speaker = own.Where(e => e is { Active: true, Flow: DataFlow.Render }).OrderBy(e => e.IsHeadset).FirstOrDefault();
                if (switchSound && speaker is not null)
                    AudioDevices.SetDefault(speaker.Id, Role.Console, Role.Multimedia, Role.Communications);

                if (!keepMicrophone) return;
                var others = AudioDevices.ActiveIds(DataFlow.Capture).Except(own.Select(e => e.Id)).ToList();
                string? microphone = previous is not null && others.Contains(previous) ? previous : others.FirstOrDefault();
                if (microphone is null) return;
                foreach (var role in Enum.GetValues<Role>())
                    if (own.Any(e => e.Id == AudioDevices.DefaultId(DataFlow.Capture, role)))
                        AudioDevices.SetDefault(microphone, role);
            });
        }
        catch (Exception e) { Log.Write($"Selecting sound failed: {e}"); }
    }

    private void OnBroadcast(ulong address, int signal, AirPodsStatus status)
    {
        var now = DateTimeOffset.Now;
        if (Device is not { } device) return;
        if (!_tracker.Accept(address, signal, status, device.Model.Id, now))
        {
            // Possibly the other bud, sitting in the case while this one is worn.
            if (signal >= BroadcastTracker.MinimumSignal && Status is { Case.Percent: null } current && status.LooksLikeSamePairAs(current))
                RememberCase(status, now);
            return;
        }

        bool news = Status != status;
        Status = status;
        _statusTime = now;
        RememberCase(status, now);

        bool connected = Link == LinkState.Connected;
        var decision = _autoConnect.Update(status, connected || _changingLink, now);
        if (news) Changed?.Invoke();
        if (decision.LidOpened) CaseOpened?.Invoke();
        if (decision.Connect && settings.AutoConnect) _ = ConnectAsync();

        if (!connected || !settings.PauseWhenRemoved) _ears.Reset();
        else if (status.WornCount is { } worn) _ = ApplyAsync(_ears.Update(worn));
    }

    private void RememberCase(AirPodsStatus status, DateTimeOffset now)
    {
        if (status.Case.Percent is not { } percent) return;
        var old = LastCase;
        if (old?.Percent == percent && now - old.SeenAt < TimeSpan.FromMinutes(1)) return; // Spare the disk.
        settings.LastCase = new(status.Model.Id, percent, now);
        settings.Save();
        if (old?.Percent != percent) Changed?.Invoke();
    }

    private async Task ApplyAsync(EarAction action)
    {
        try
        {
            if (action == EarAction.Pause) await _media.PauseAsync();
            else if (action == EarAction.Resume) await _media.ResumeAsync();
        }
        catch (Exception e) { Log.Write($"Media control failed: {e.Message}"); }
    }

    private void SetLink(LinkState link)
    {
        if (link != LinkState.Connected) { _ears.Reset(); _media.Forget(); }
        if (link == LinkState.Connected) Problem = null;
        Link = link;

        // Refreshes run every few seconds; only redraw when something is different.
        var view = (link, Device, Status, LastCase?.Percent, Problem);
        if (view == _lastView) return;
        _lastView = view;
        Changed?.Invoke();
    }

    private void ForgetStatus()
    {
        Status = null;
        Problem = null;
        _tracker.Reset();
    }

    /// <summary>Fills in sample data so the window can be viewed without AirPods.</summary>
    public void LoadDemo()
    {
        Device = new("AirPods Pro", "", null, AirPodsModel.Find(0x2024)!);
        Status = new(Device.Model, new(90, false), new(80, false), default, true, true, LidState.Unknown, true);
        settings.LastCase = new(Device.Model.Id, 60, DateTimeOffset.Now.AddMinutes(-20)); // Not saved.
        SetLink(LinkState.Connected);
    }

    public void Dispose()
    {
        _timer.Stop();
        _scanner.Dispose();
    }
}
