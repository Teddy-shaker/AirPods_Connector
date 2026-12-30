using System.Collections.ObjectModel;
using System.ComponentModel;
using Windows.Devices.Enumeration;

namespace AirPodsConnector;

internal sealed record BatteryView(string Label, Battery Battery)
{
    public string Text => Battery.Percent is { } p ? $"{p}%" : "–";
    public double Level => Battery.Percent ?? 0;
    public bool Charging => Battery.Charging && Battery.Percent is not null;
    public bool Low => Battery is { Percent: <= 20, Charging: false };
    private string Spoken => $"{Label}: {(Battery.Percent is { } p ? $"{p} percent" : "unknown")}{(Charging ? ", charging" : "")}";

    /// <summary>Screen readers use this as the item's name.</summary>
    public override string ToString() => Spoken;
}

internal sealed class FlyoutViewModel(ConnectorService service, Settings settings) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Title => service.Device?.Name ?? "AirPods Connector";

    public string Subtitle => service.Link switch
    {
        LinkState.NoBluetooth => "Bluetooth is off. Turn it on in Windows settings.",
        LinkState.NotPaired => "No AirPods paired with this PC yet",
        LinkState.Connecting => "Connecting…",
        LinkState.Connected => "Connected",
        _ => service.Problem ?? (service.Status is null ? "Not connected" : "Nearby, not connected"),
    };

    public bool IsConnected => service.Link == LinkState.Connected;
    public bool NeedsPairing => service.Link == LinkState.NotPaired;
    public bool ShowBatteries => service.Device is not null && service.Link != LinkState.NoBluetooth;
    public bool ShowAction => ShowBatteries;
    public bool CanAct => service.Link is LinkState.Connected or LinkState.Disconnected;

    public string ActionText => service.Link switch
    {
        LinkState.Connected => "Disconnect",
        LinkState.Connecting => "Connecting…",
        _ => "Connect",
    };

    public IReadOnlyList<BatteryView> Batteries => service.Device?.Model.IsHeadset == true
        ? [new("Headphones", service.Status?.Left ?? default)]
        : [new("Left", service.Status?.Left ?? default), new("Right", service.Status?.Right ?? default), new("Case", CaseBattery)];

    private bool CaseIsLive => service.Status?.Case.Percent is not null;

    private Battery CaseBattery => CaseIsLive ? service.Status!.Case : new(service.LastCase?.Percent, false);

    /// <summary>Explains a case level that is old or missing.</summary>
    public string CaseNote => service.LastCase is { } seen
        ? $"Case level from {Ago(DateTimeOffset.Now - seen.SeenAt)}. It updates when an AirPod is in the case."
        : "Put an AirPod in the case to see the case battery.";

    public bool ShowCaseNote => ShowBatteries && !CaseIsLive && service.Device?.Model.IsHeadset == false;

    private static string Ago(TimeSpan age) => age switch
    {
        { TotalMinutes: < 2 } => "a moment ago",
        { TotalHours: < 1 } => $"{(int)age.TotalMinutes} minutes ago",
        { TotalHours: < 2 } => "an hour ago",
        { TotalDays: < 1 } => $"{(int)age.TotalHours} hours ago",
        { TotalDays: < 2 } => "yesterday",
        _ => $"{(int)age.TotalDays} days ago",
    };

    public ObservableCollection<DeviceInformation> Nearby { get; } = [];

    public string PairingMessage { get; private set; } = "Looking for AirPods…";
    public bool IsPairing { get; private set; }
    public bool CanPair => !IsPairing;

    public void SetPairing(bool busy, string message)
    {
        (IsPairing, PairingMessage) = (busy, message);
        Refresh();
    }

    public bool AutoConnect { get => settings.AutoConnect; set { settings.AutoConnect = value; settings.Save(); } }
    public bool SwitchSound { get => settings.SwitchSound; set { settings.SwitchSound = value; settings.Save(); } }
    public bool KeepPcMicrophone { get => settings.KeepPcMicrophone; set { settings.KeepPcMicrophone = value; settings.Save(); } }
    public bool PauseWhenRemoved { get => settings.PauseWhenRemoved; set { settings.PauseWhenRemoved = value; settings.Save(); } }
    public bool ShowPopup { get => settings.ShowPopup; set { settings.ShowPopup = value; settings.Save(); } }
    public bool StartWithWindows { get => Settings.StartWithWindows; set => Settings.StartWithWindows = value; }

    /// <summary>One line for the tray icon's tooltip.</summary>
    public string Summary
    {
        get
        {
            var known = Batteries.Where(b => ShowBatteries && b.Battery.Percent is not null).Select(b => $"{b.Label} {b.Text}").ToList();
            string text = known.Count > 0 ? $"{Title}: {string.Join(", ", known)}" : $"{Title}: {Subtitle}";
            return text.Length > 120 ? text[..120] : text;
        }
    }

    /// <summary>An empty name tells WPF to re-read every property.</summary>
    public void Refresh() => PropertyChanged?.Invoke(this, new(string.Empty));
}
