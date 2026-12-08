namespace Notch.Core;

public static class ScreenPicker
{
    /// <summary>El monitor pedido si existe; si no (p. ej. se desconectó), el principal.</summary>
    public static int Pick(int requested, int screenCount) =>
        requested >= 0 && requested < screenCount ? requested : 0;
}
