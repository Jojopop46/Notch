using System.IO;
using Velopack;
using Velopack.Sources;

namespace Notch;

/// <summary>Busca actualizaciones al arrancar y cada 24 h; las descarga en segundo plano y las aplica al salir.</summary>
sealed class Updates
{
    // Dónde se publican las versiones. Vacío = actualizaciones desactivadas. Acepta:
    //   "https://github.com/usuario/notch"  → GitHub Releases
    //   "https://mi-sitio.com/notch"        → cualquier web con el contenido de dist\releases
    //   @"\\servidor\notch" o "C:\..."      → una carpeta (red local o pruebas)
    public const string RepoUrl = "https://github.com/Jojopop46/Notch";

    static IUpdateSource CreateSource(string url) =>
        url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase) ? new GithubSource(url, null, prerelease: false)
        : url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? new SimpleWebSource(url)
        : new SimpleFileSource(new DirectoryInfo(url));

    readonly UpdateManager? manager;
    readonly System.Windows.Threading.DispatcherTimer timer = new() { Interval = TimeSpan.FromHours(24) };
    UpdateInfo? ready;

    /// <summary>Se dispara con el número de versión cuando hay una actualización descargada y lista.</summary>
    public event Action<string>? Ready;

    public bool Enabled => manager is not null;
    public string CurrentVersion => manager?.CurrentVersion?.ToString() ?? "dev";

    public Updates()
    {
        if (RepoUrl.Length == 0) return;
        var m = new UpdateManager(CreateSource(RepoUrl));
        if (!m.IsInstalled) return; // ejecutando desde el código o desde el .zip portátil sin instalar
        manager = m;
        timer.Tick += async (_, _) => await CheckAsync();
    }

    public async Task CheckAsync()
    {
        if (manager is null || ready is not null) return;
        timer.Start();
        try
        {
            var info = await manager.CheckForUpdatesAsync();
            if (info is null) return;
            await manager.DownloadUpdatesAsync(info);
            ready = info;
            Ready?.Invoke(info.TargetFullRelease.Version.ToString());
        }
        catch (Exception) { } // sin red o GitHub caído: se reintenta en el siguiente ciclo
    }

    /// <summary>Reinicia la app en la versión nueva (desde el menú de la bandeja).</summary>
    public void RestartNow()
    {
        if (manager is not null && ready is not null) manager.ApplyUpdatesAndRestart(ready);
    }

    /// <summary>Al salir normalmente, deja que la actualización se instale sola.</summary>
    public void ApplyOnExit()
    {
        if (manager is not null && ready is not null) manager.WaitExitThenApplyUpdates(ready, silent: true, restart: false);
    }
}
