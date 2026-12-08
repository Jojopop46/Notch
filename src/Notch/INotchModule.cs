using System.Windows;
using Notch.Core;

namespace Notch;

/// <summary>Una sección de la notch (música, clima, notas…). Nuevos módulos solo implementan esto.</summary>
public interface INotchModule
{
    string Id { get; }
    string Title { get; }
    UIElement Compact { get; }
    UIElement Expanded { get; }
    bool HasCompactContent { get; }
    /// <summary>True mientras el usuario interactúa (p. ej. escribe una nota): la notch no se cierra.</summary>
    bool KeepsOpen { get; }
    /// <summary>Se dispara cuando cambia HasCompactContent.</summary>
    event Action? CompactChanged;
    void Start();
    void Stop();
    void OnSettingsChanged(AppSettings s) { }
    void OnExpandedChanged(bool expanded) { }
}
