namespace Notch.Core;

public static class Placement
{
    /// <summary>Borde izquierdo de la notch (en DIPs): centrada en la pantalla más el desplazamiento, sin salirse de ella.</summary>
    public static double Left(double screenLeft, double screenWidth, double windowWidth, double offsetX)
    {
        var max = screenLeft + Math.Max(0, screenWidth - windowWidth);
        return Math.Clamp(screenLeft + (screenWidth - windowWidth) / 2 + offsetX, screenLeft, max);
    }
}
