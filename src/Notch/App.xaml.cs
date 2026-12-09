using System.IO;
using System.Windows;
using System.Windows.Threading;
using Notch.Core;

namespace Notch;

public partial class App : Application
{
    /// <summary>Nombre fijo (no se traduce): también es la entrada de inicio con Windows en el registro.</summary>
    public const string AppName = "Notch";

    const string OpenSettingsSignal = "Notch.OpenSettings";
    const string ExitSignal = "Notch.Exit";

    /// <summary>Lo usa el desinstalador/actualizador: pide a la notch abierta que se cierre y espera hasta 5 s.</summary>
    public static void AskRunningInstanceToExit()
    {
        if (!EventWaitHandle.TryOpenExisting(ExitSignal, out var exit)) return;
        using (exit) exit.Set();
        using var running = Mutex.TryOpenExisting("Notch.SingleInstance", out var m) ? m : null;
        try { running?.WaitOne(TimeSpan.FromSeconds(5)); }
        catch (AbandonedMutexException) { } // se cerró sin soltarlo: igual ya no está
    }

    EventWaitHandle? exitSignal;
    RegisteredWaitHandle? exitWait;

    Mutex? single;
    EventWaitHandle? openSettingsSignal;
    RegisteredWaitHandle? signalWait;
    Tray? tray;
    NotchWindow? notch;
    AppSettings settings = AppSettings.Default;
    readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly Updates updates = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        single = new Mutex(true, "Notch.SingleInstance", out var first);
        openSettingsSignal = new EventWaitHandle(false, EventResetMode.AutoReset, OpenSettingsSignal);
        if (!first)
        {
            // Ya hay una notch abierta: "--settings" le pide que muestre sus Ajustes.
            if (e.Args.Contains("--settings"))
            {
                Win32.AllowSetForegroundWindow(Win32.ASFW_ANY);
                openSettingsSignal.Set();
            }
            Shutdown();
            return;
        }

        try
        {
            settings = JsonStore.Load(Paths.Settings, AppSettings.Default).Normalize();
            var modules = CreateModules().ToDictionary(m => m.Id);
            notch = new NotchWindow(settings, modules);
            notch.SettingsRequested += OpenSettings;
            notch.SettingsChangeRequested += ChangeFromNotch;
            tray = new Tray(OpenSettings, p => notch.SetPaused(p), () => Shutdown());
            notch.HotkeyFailed += key => tray.Balloon(string.Format(Strings.HotkeyTaken, key));
            notch.Show();
            if (e.Args.Contains("--settings")) OpenSettings();
            tray.SetVersion(updates.CurrentVersion);
            updates.Ready += v => tray.ShowUpdate(v, updates.RestartNow);
            _ = updates.CheckAsync();
            exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ExitSignal);
            exitWait = ThreadPool.RegisterWaitForSingleObject(exitSignal,
                (_, _) => Dispatcher.BeginInvoke(() => Shutdown()), null, Timeout.Infinite, executeOnlyOnce: true);
            signalWait = ThreadPool.RegisterWaitForSingleObject(openSettingsSignal,
                (_, _) => Dispatcher.BeginInvoke(OpenSettings), null, Timeout.Infinite, executeOnlyOnce: false);
        }
        catch (Exception ex)
        {
            // Sin esto quedaría un proceso vivo, sin interfaz y con el mutex tomado.
            Log(ex);
            MessageBox.Show(string.Format(Strings.StartupFailed, ex.Message, Path.Combine(Paths.Root, "error.log")), App.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        // Ya arrancada: un fallo en un módulo se registra y no tumba toda la notch.
        DispatcherUnhandledException += (_, ex) => { Log(ex.Exception); ex.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => { if (ex.ExceptionObject is Exception x) Log(x); };
        TaskScheduler.UnobservedTaskException += (_, ex) => { Log(ex.Exception); ex.SetObserved(); };
        saveTimer.Tick += (_, _) => FlushSettings();
    }

    static void Log(Exception ex)
    {
        try { File.AppendAllText(Path.Combine(Paths.Root, "error.log"), $"[{DateTime.Now:s}] {ex}\n\n"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static readonly System.Net.Http.HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    IEnumerable<INotchModule> CreateModules() =>
        [new Modules.MusicModule(), new Modules.WeatherModule(Http), new Modules.NotesModule(),
         new Modules.PomodoroModule(), new Modules.SystemModule(),
         new Modules.NotificationsModule(ChangeFromNotch), new Modules.ClipboardModule(),
         new Modules.LauncherModule(ChangeFromNotch), new Modules.ShelfModule(), new Modules.DevicesModule(),
         new Modules.CalendarModule(Http)];

    SettingsWindow? settingsWindow;

    void OpenSettings()
    {
        if (settingsWindow is null)
        {
            settingsWindow = new SettingsWindow(settings, SaveSettings, Http, () => notch?.HotkeyRegistered == true);
            settingsWindow.Closed += (_, _) => { settingsWindow = null; FlushSettings(); };
            settingsWindow.Show();
        }
        settingsWindow.Activate();
    }

    /// <summary>Aplica al instante; escribe a disco agrupado (arrastrar un deslizador no hace decenas de escrituras).</summary>
    public void SaveSettings(AppSettings s)
    {
        settings = s;
        notch?.ApplySettings(s);
        saveTimer.Stop();
        saveTimer.Start();
    }

    /// <summary>Cambio hecho desde la notch (ajustes rápidos, silenciar una app): se aplica y, si Ajustes está abierto, se refresca.</summary>
    void ChangeFromNotch(Func<AppSettings, AppSettings> change)
    {
        var next = change(settings);
        SaveSettings(next);
        settingsWindow?.Reload(next);
    }

    void FlushSettings()
    {
        if (!saveTimer.IsEnabled) return;
        saveTimer.Stop();
        try { JsonStore.Save(Paths.Settings, settings); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log(e); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        FlushSettings();
        updates.ApplyOnExit();
        signalWait?.Unregister(null);
        exitWait?.Unregister(null);
        exitSignal?.Dispose();
        openSettingsSignal?.Dispose();
        tray?.Dispose();
        notch?.Close();
        single?.Dispose();
        base.OnExit(e);
    }
}
