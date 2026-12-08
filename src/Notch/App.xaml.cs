using System.IO;
using System.Windows;
using Notch.Core;

namespace Notch;

public partial class App : Application
{
    Mutex? single;
    Tray? tray;
    NotchWindow? notch;
    AppSettings settings = AppSettings.Default;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, ex) =>
        {
            File.AppendAllText(Path.Combine(Paths.Root, "error.log"), $"[{DateTime.Now:s}] {ex.Exception}\n\n");
            ex.Handled = true; // un fallo en un módulo no debe tumbar toda la notch
        };
        single = new Mutex(true, "Notch.SingleInstance", out var first);
        if (!first) { Shutdown(); return; }

        settings = JsonStore.Load(Paths.Settings, AppSettings.Default).Normalize();

        var modules = CreateModules().ToDictionary(m => m.Id);
        notch = new NotchWindow(settings, modules);
        tray = new Tray(OpenSettings, p => notch.SetPaused(p), () => Shutdown());
        notch.HotkeyFailed += key => tray.Balloon(string.Format(Strings.HotkeyTaken, key));
        notch.Show();
        if (e.Args.Contains("--settings")) OpenSettings();
    }

    static readonly System.Net.Http.HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    IEnumerable<INotchModule> CreateModules() =>
        [new Modules.MusicModule(), new Modules.WeatherModule(Http), new Modules.NotesModule()];

    SettingsWindow? settingsWindow;

    void OpenSettings()
    {
        if (settingsWindow is null)
        {
            settingsWindow = new SettingsWindow(settings, SaveSettings, Http);
            settingsWindow.Closed += (_, _) => settingsWindow = null;
            settingsWindow.Show();
        }
        settingsWindow.Activate();
    }

    public void SaveSettings(AppSettings s)
    {
        settings = s;
        JsonStore.Save(Paths.Settings, s);
        notch?.ApplySettings(s);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        tray?.Dispose();
        notch?.Close();
        single?.Dispose();
        base.OnExit(e);
    }
}
