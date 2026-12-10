using System.Text.Json;

namespace Notch.Core;

public record Theme(
    double Width, double Height,
    double ExpandedWidth, double ExpandedHeight,
    double CornerRadius, string Background, double Opacity,
    string Accent, string FontFamily, int AnimationMs,
    string Foreground = "#FFFFFF", // opcional: los temas de antes no lo tienen
    string Shape = "notch", bool Glow = false)
{
    /// <summary>notch: pegada al borde; island: píldora flotante; bar: barra de lado a lado.</summary>
    public static readonly string[] Shapes = ["notch", "island", "bar"];

    public static Theme Default { get; } =
        new(360, 36, 680, 250, 18, "#000000", 1.0, "#4F8CFF", "Segoe UI Variable", 220);

    /// <summary>Corrige valores que dejarían la notch invisible o harían fallar WPF (ceros, negativos, nulos).</summary>
    public Theme Sanitize()
    {
        var d = Default;
        static double Pos(double v, double min, double fallback) => double.IsFinite(v) && v >= min ? v : fallback;
        return new Theme(
            Pos(Width, 100, d.Width), Pos(Height, 16, d.Height),
            Pos(ExpandedWidth, 200, d.ExpandedWidth), Pos(ExpandedHeight, 100, d.ExpandedHeight),
            double.IsFinite(CornerRadius) ? Math.Clamp(CornerRadius, 0, 100) : d.CornerRadius,
            string.IsNullOrWhiteSpace(Background) ? d.Background : Background,
            double.IsFinite(Opacity) && Opacity > 0 ? Math.Min(Opacity, 1) : d.Opacity,
            string.IsNullOrWhiteSpace(Accent) ? d.Accent : Accent,
            string.IsNullOrWhiteSpace(FontFamily) ? d.FontFamily : FontFamily,
            Math.Clamp(AnimationMs, 0, 2000),
            string.IsNullOrWhiteSpace(Foreground) ? d.Foreground : Foreground,
            Shapes.Contains(Shape) ? Shape : d.Shape, Glow);
    }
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
            return (JsonSerializer.Deserialize<Theme>(File.ReadAllText(path), Strict)
                ?? throw new InvalidDataException("Tema vacío")).Sanitize();
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("Tema no válido", e);
        }
    }
}
