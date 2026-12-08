using System.Windows;
using Notch.Core;

namespace Notch;

/// <summary>Una sección de la notch (música, clima, notas…). Nuevos módulos solo implementan esto.</summary>
public interface INotchModule
{
    string Id { get; }
    string Title { get; }
    /// <summary>Glifo de Segoe MDL2 Assets para su pestaña.</summary>
    string Icon { get; }
    UIElement Compact { get; }
    UIElement Expanded { get; }
    bool HasCompactContent { get; }
    /// <summary>True si su vista compacta debe ganar a la de los módulos anteriores (p. ej. un temporizador en marcha).</summary>
    bool CompactUrgent => false;
    /// <summary>True mientras el usuario interactúa (p. ej. escribe una nota): la notch no se cierra.</summary>
    bool KeepsOpen { get; }
    /// <summary>Se dispara cuando cambia HasCompactContent.</summary>
    event Action? CompactChanged;
    /// <summary>Algo merece un vistazo (canción nueva, fin de Pomodoro, notificación): la notch cerrada crece un momento.</summary>
    event Action? Attention { add { } remove { } }
    void Start();
    void Stop();
    void OnSettingsChanged(AppSettings s) { }
    void OnExpandedChanged(bool expanded) { }
}
