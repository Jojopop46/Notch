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
        single = new Mutex(true, "Notch.SingleInstance", out var first);
        if (!first) { Shutdown(); return; }

        try
        {
            settings = JsonStore.Load(Paths.Settings, AppSettings.Default).Normalize();
            var modules = CreateModules().ToDictionary(m => m.Id);
            notch = new NotchWindow(settings, modules);
            tray = new Tray(OpenSettings, p => notch.SetPaused(p), () => Shutdown());
            notch.HotkeyFailed += key => tray.Balloon(string.Format(Strings.HotkeyTaken, key));
            notch.Show();
            if (e.Args.Contains("--settings")) OpenSettings();
        }
        catch (Exception ex)
        {
            // Sin esto quedaría un proceso vivo, sin interfaz y con el mutex tomado.
            Log(ex);
            MessageBox.Show($"Notch no pudo iniciar:\n{ex.Message}\n\nDetalles en {Path.Combine(Paths.Root, "error.log")}", Strings.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        // Ya arrancada: un fallo en un módulo se registra y no tumba toda la notch.
        DispatcherUnhandledException += (_, ex) => { Log(ex.Exception); ex.Handled = true; };
    }

    static void Log(Exception ex)
    {
        try { File.AppendAllText(Path.Combine(Paths.Root, "error.log"), $"[{DateTime.Now:s}] {ex}\n\n"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static readonly System.Net.Http.HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    IEnumerable<INotchModule> CreateModules() =>
        [new Modules.MusicModule(), new Modules.WeatherModule(Http), new Modules.NotesModule()];

    SettingsWindow? settingsWindow;

    void OpenSettings()
    {
        if (settingsWindow is null)
        {
            settingsWindow = new SettingsWindow(settings, SaveSettings, Http, () => notch?.HotkeyRegistered == true);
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
