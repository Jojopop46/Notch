namespace Notch.Core;

/// <summary>Un estilo listo para usar: solo cambia el aspecto, no los tamaños ni la fuente que eligió el usuario.</summary>
public sealed record ThemePreset(string Name, string Background, double Opacity, string Accent, double CornerRadius, string Foreground = "#FFFFFF")
{
    public static IReadOnlyList<ThemePreset> All { get; } =
    [
        new("Oscuro", "#000000", 1.0, "#4F8CFF", 18),
        new("Translúcido", "#1C1C1C", 0.8, "#7FD1FF", 22),
        new("Neón", "#0B0B1A", 1.0, "#FF2FD6", 14),
        new("Medianoche", "#0F172A", 0.95, "#38BDF8", 20),
        new("Bosque", "#0D1F17", 0.95, "#34D399", 20),
        new("Atardecer", "#1F0F0A", 0.95, "#FB923C", 20),
        new("Claro", "#F3F3F3", 0.97, "#0067C0", 20, "#1B1B1B"),
    ];

    public Theme Apply(Theme t) => t with { Background = Background, Opacity = Opacity, Accent = Accent, CornerRadius = CornerRadius, Foreground = Foreground };

    public bool Matches(Theme t) =>
        string.Equals(t.Background, Background, StringComparison.OrdinalIgnoreCase) && t.Opacity == Opacity
        && string.Equals(t.Accent, Accent, StringComparison.OrdinalIgnoreCase) && t.CornerRadius == CornerRadius
        && string.Equals(t.Foreground, Foreground, StringComparison.OrdinalIgnoreCase);
}
