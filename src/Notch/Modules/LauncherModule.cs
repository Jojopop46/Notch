using System.Windows;
using System.Windows.Controls;
using Notch.Core;

namespace Notch.Modules;

/// <summary>Apps, accesos directos y carpetas favoritas: se añaden arrastrándolos a la notch.</summary>
sealed class LauncherModule(Action<Func<AppSettings, AppSettings>> changeSettings) : INotchModule
{
    public string Id => "launcher";
    public string Title => Strings.Launcher;
    public string Icon => "";
    public UIElement Compact { get; } = new Border();
    public UIElement Expanded => root ??= Build();
    public bool HasCompactContent => false;
    public bool KeepsOpen => false;
    public event Action? CompactChanged { add { } remove { } }

    readonly WrapPanel tiles = new();
    DockPanel? root;
    string[] paths = [];

    DockPanel Build()
    {
        var head = Ui.Header(Strings.Launcher.ToUpperInvariant());
        head.Margin = new Thickness(0, 0, 0, 8);
        var panel = new DockPanel { Background = System.Windows.Media.Brushes.Transparent, Children = { head, new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = tiles } } };
        DockPanel.SetDock(head, Dock.Top);
        FileTiles.AcceptFiles(panel, DragDropEffects.Link, files =>
            changeSettings(s => s with { Launchers = [.. s.Launchers, .. files.Where(f => !s.Launchers.Contains(f, StringComparer.OrdinalIgnoreCase))] }));
        Render();
        return panel;
    }

    public void Start() { }
    public void Stop() { }

    public void OnSettingsChanged(AppSettings s)
    {
        if (paths.SequenceEqual(s.Launchers)) return;
        paths = s.Launchers;
        Render();
    }

    void Render()
    {
        tiles.Children.Clear();
        if (paths.Length == 0)
        {
            var empty = Ui.Text(Strings.LauncherEmpty, 12, dim: true);
            empty.TextWrapping = TextWrapping.Wrap;
            tiles.Children.Add(empty);
            return;
        }
        foreach (var p in paths)
            tiles.Children.Add(FileTiles.Tile(p, Strings.RemoveFromLauncher,
                () => changeSettings(s => s with { Launchers = s.Launchers.Where(x => x != p).ToArray() }), dragOut: false));
    }
}
