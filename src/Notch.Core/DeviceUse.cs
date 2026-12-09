namespace Notch.Core;

/// <summary>Qué apps usan ahora el micrófono o la cámara, según el registro de privacidad de Windows
/// (CapabilityAccessManager\ConsentStore): una app está en uso mientras su hora de fin es anterior a la de inicio.</summary>
public static class DeviceUse
{
    /// <summary>Key: nombre de la subclave ("C:#ruta#app.exe" o el paquete de la Store). Tiempos en FILETIME.</summary>
    public record Entry(string Key, long Start, long Stop);

    public static IReadOnlyList<string> InUse(IEnumerable<Entry> entries) =>
        entries.Where(e => e.Start > 0 && e.Stop < e.Start)
            .OrderByDescending(e => e.Start)
            .Select(e => AppName(e.Key))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static string AppName(string key)
    {
        if (key.Contains('#')) return Path.GetFileNameWithoutExtension(key.Split('#')[^1]); // programa normal: "C:#ruta#app.exe"
        var name = key.Split('_')[0];                    // paquete: "Microsoft.WindowsCamera_8wekyb3d8bbwe"
        return name.Split('.')[^1];
    }
}
