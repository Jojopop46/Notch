namespace Notch.Core;

public static class Placement
{
    public static readonly string[] Edges = ["top", "bottom"];
    public static readonly string[] Aligns = ["left", "center", "right"];

    /// <summary>Borde izquierdo de la notch: alineada en la pantalla (izquierda, centro, derecha) más el desplazamiento, sin salirse de ella.</summary>
    public static double Left(double screenLeft, double screenWidth, double windowWidth, double offsetX, string align = "center")
    {
        var free = Math.Max(0, screenWidth - windowWidth);
        var start = align switch { "left" => 0, "right" => free, _ => free / 2 };
        return Math.Clamp(screenLeft + start + offsetX, screenLeft, screenLeft + free);
    }

    /// <summary>Dónde se pega la notch al soltarla tras arrastrarla: borde más cercano y tercio de la pantalla.</summary>
    public static (string Edge, string Align) Snap(double x, double y, double left, double top, double width, double height) =>
        (y < top + height / 2 ? "top" : "bottom",
         x < left + width / 3 ? "left" : x > left + width * 2 / 3 ? "right" : "center");
}
