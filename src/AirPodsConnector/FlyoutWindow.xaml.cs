using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AirPodsConnector.Bluetooth;
using Microsoft.Win32;
using Windows.Devices.Enumeration;

namespace AirPodsConnector;

/// <summary>The panel above the tray. It is also shown briefly, without settings, when the case opens.</summary>
internal partial class FlyoutWindow : Window
{
    private readonly ConnectorService _service;
    private readonly FlyoutViewModel _model;
    private readonly Pairing _pairing = new();
    private readonly DispatcherTimer _autoHide = new() { Interval = TimeSpan.FromSeconds(6) };

    public DateTime HiddenAt { get; private set; }

    public FlyoutWindow(ConnectorService service, FlyoutViewModel model)
    {
        (_service, _model) = (service, model);
        InitializeComponent();
        ApplyTheme();
        DataContext = model;

        SizeChanged += (_, _) => MoveToCorner();
        Deactivated += (_, _) => { if (!_autoHide.IsEnabled) HideNow(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) HideNow(); };
        MouseEnter += (_, _) => _autoHide.Stop();
        MouseLeave += (_, _) => { if (IsVisible && !IsActive) _autoHide.Start(); };
        _autoHide.Tick += (_, _) => HideNow();
        service.Changed += UpdatePairing;

        _pairing.Found += d => Dispatcher.BeginInvoke(() =>
        {
            if (_model.Nearby.All(n => n.Id != d.Id)) _model.Nearby.Add(d);
        });
        _pairing.Lost += id => Dispatcher.BeginInvoke(() =>
        {
            if (_model.Nearby.FirstOrDefault(n => n.Id == id) is { } gone) _model.Nearby.Remove(gone);
        });
    }

    public void ShowFull()
    {
        _autoHide.Stop();
        ApplyTheme();
        Options.Visibility = Visibility.Visible;
        _model.Refresh();
        ShowActivated = true;
        Show();
        MoveToCorner();
        Activate();
        UpdatePairing();
    }

    public void ShowBriefly()
    {
        if (IsVisible) return;
        ApplyTheme();
        Options.Visibility = Visibility.Collapsed;
        ShowActivated = false; // Do not take the keyboard away from what the user is doing.
        Show();
        MoveToCorner();
        _autoHide.Start();
    }

    private void HideNow()
    {
        _autoHide.Stop();
        HiddenAt = DateTime.Now;
        Hide();
        UpdatePairing();
    }

    private void MoveToCorner()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth;
        Top = Math.Max(area.Top, area.Bottom - ActualHeight);
    }

    private void UpdatePairing()
    {
        if (IsVisible && _model.NeedsPairing) { _pairing.Start(); return; }
        if (_model.IsPairing) return;
        _pairing.Stop();
        _model.Nearby.Clear();
    }

    private async void OnAction(object sender, RoutedEventArgs e)
    {
        if (_service.Link == LinkState.Connected) await _service.DisconnectAsync();
        else await _service.ConnectAsync();
    }

    private async void OnPair(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not DeviceInformation device) return;
        _model.SetPairing(true, "Pairing…");
        bool paired = false;
        try { paired = await Pairing.PairAsync(device); }
        catch (Exception error) { Log.Write($"Pairing failed: {error.Message}"); }
        _model.SetPairing(false, paired
            ? "Paired. Windows is setting up the sound…"
            : "That didn't work. Make sure the light is flashing white, then try again.");
        if (paired) await _service.RefreshAsync(full: true);
    }

    private void OnBluetoothSettings(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });

    private void ApplyTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        bool light = key?.GetValue("AppsUseLightTheme") is 1;
        Set("Surface", light ? 0xF9F9F9 : 0x242424);
        Set("Raised", light ? 0xE6E6E6 : 0x3A3A3A);
        Set("Line", light ? 0xDADADA : 0x444444);
        Set("Text", light ? 0x1B1B1B : 0xFFFFFF);
        Set("Muted", light ? 0x5C5C5C : 0xB8B8B8);
        Set("Accent", light ? 0x0F7B3F : 0x5FD38D);
        Set("OnAccent", light ? 0xFFFFFF : 0x0B2616);
        Set("Danger", light ? 0xC42B1C : 0xFF8A7A);

        void Set(string name, int rgb) =>
            Resources[name] = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
    }
}
