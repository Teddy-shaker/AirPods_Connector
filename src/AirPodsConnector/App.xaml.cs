using System.Diagnostics;
using System.Windows;
using Forms = System.Windows.Forms;

namespace AirPodsConnector;

public partial class App : Application
{
    private Mutex? _single;
    private EventWaitHandle? _showSignal;
    private Forms.NotifyIcon? _tray;
    private ConnectorService? _service;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool demo = e.Args.Contains("--demo");
        string name = demo ? @"Local\AirPodsConnector.Demo" : @"Local\AirPodsConnector";
        _showSignal = new(false, EventResetMode.AutoReset, name + ".Show");
        _single = new(true, name, out bool first);
        if (!first)
        {
            _showSignal.Set(); // Already running: ask that copy to show itself.
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Write($"Unexpected error: {args.Exception}");
            args.Handled = true;
        };

        var settings = Settings.Load();
        _service = new(settings, Dispatcher);
        var model = new FlyoutViewModel(_service, settings);
        var flyout = new FlyoutWindow(_service, model);

        void Toggle()
        {
            // Clicking the tray icon hides the panel first, so do not open it straight back up.
            if (!flyout.IsActive && DateTime.Now - flyout.HiddenAt > TimeSpan.FromMilliseconds(300)) flyout.ShowFull();
        }

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => flyout.ShowFull());
        menu.Items.Add("Open log file", null, (_, _) => OpenLog());
        menu.Items.Add("Exit", null, (_, _) => Shutdown());

        using var icon = GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico")).Stream;
        _tray = new()
        {
            Icon = new System.Drawing.Icon(icon, Forms.SystemInformation.SmallIconSize),
            Text = "AirPods Connector",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.MouseClick += (_, args) => { if (args.Button == Forms.MouseButtons.Left) Toggle(); };

        _service.Changed += () => { model.Refresh(); _tray.Text = model.Summary; };
        _service.CaseOpened += () => { if (settings.ShowPopup) flyout.ShowBriefly(); };

        ThreadPool.RegisterWaitForSingleObject(_showSignal, (_, _) => Dispatcher.BeginInvoke(flyout.ShowFull), null, -1, false);

        Log.Write($"Started {typeof(App).Assembly.GetName().Version} on {Environment.OSVersion.Version}");
        if (demo) _service.LoadDemo();
        else _service.Start();
        if (!e.Args.Contains("--hidden")) flyout.ShowFull();
    }

    private static void OpenLog() =>
        Process.Start(new ProcessStartInfo("notepad.exe", $"\"{Log.FilePath}\"") { UseShellExecute = true });

    protected override void OnExit(ExitEventArgs e)
    {
        _service?.Dispose();
        _tray?.Dispose();
        base.OnExit(e);
    }
}
