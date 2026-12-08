namespace Notch.Core;

public static class ScreenPicker
{
    /// <summary>El monitor pedido si existe; si no (p. ej. se desconectó), el principal (que no siempre es el índice 0).</summary>
    public static int Pick(int requested, int screenCount, int primary) =>
        requested >= 0 && requested < screenCount ? requested : primary;
}
