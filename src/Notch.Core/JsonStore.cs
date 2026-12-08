using System.Text.Json;

namespace Notch.Core;

public static class JsonStore
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>Devuelve fallback si el archivo no existe o está dañado (el dañado se guarda como *.bad.json).</summary>
    public static T Load<T>(string path, T fallback)
    {
        if (!File.Exists(path)) return fallback;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? fallback;
        }
        catch (JsonException)
        {
            File.Copy(path, Path.ChangeExtension(path, ".bad.json"), overwrite: true);
            return fallback;
        }
    }

    /// <summary>Guardado atómico: un corte a mitad de escritura no deja el archivo vacío.</summary>
    public static void Save<T>(string path, T value)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
        File.Move(tmp, path, overwrite: true);
    }
}
