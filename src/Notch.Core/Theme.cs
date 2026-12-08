using System.Text.Json;

namespace Notch.Core;

public record Theme(
    double Width, double Height,
    double ExpandedWidth, double ExpandedHeight,
    double CornerRadius, string Background, double Opacity,
    string Accent, string FontFamily, int AnimationMs)
{
    public static Theme Default { get; } =
        new(360, 36, 520, 260, 18, "#000000", 0.92, "#4F8CFF", "Segoe UI Variable", 220);
}

public static class ThemeFile
{
    static readonly JsonSerializerOptions Strict = new()
    {
        WriteIndented = true,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    public static void Export(string path, Theme theme) =>
        File.WriteAllText(path, JsonSerializer.Serialize(theme, Strict));

    /// <summary>Lee un tema compartido; lanza InvalidDataException si no es válido.</summary>
    public static Theme Import(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<Theme>(File.ReadAllText(path), Strict)
                ?? throw new InvalidDataException("Tema vacío");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("Tema no válido", e);
        }
    }
}
