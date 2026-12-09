using System.Windows;
using System.Windows.Controls;

namespace Notch.Modules;

/// <summary>Bandeja temporal: arrastra archivos a la notch y luego sácalos hacia otra app o carpeta.
/// Guarda solo la ruta (no copia el archivo) y se vacía al cerrar Notch.</summary>
sealed class ShelfModule : INotchModule
{
    public string Id => "shelf";
    public string Title => Strings.Shelf;
    public string Icon => "";
    public UIElement Compact { get; }
    public UIElement Expanded { get; }
    public bool HasCompactContent => files.Count > 0;
    public bool KeepsOpen => false;
    public event Action? CompactChanged;

    readonly List<string> files = [];
    readonly WrapPanel tiles = new();
    readonly TextBlock compactText = Ui.Text(size: 13);

    public ShelfModule()
    {
        Compact = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Text = Icon, FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 13, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }, compactText },
        };
        var clear = Ui.IconButton("", Strings.ClearAll, () => Change(files.Clear));
        clear.Width = clear.Height = 24;
        clear.FontSize = 11;
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8), Children = { clear, Ui.Header(Strings.Shelf.ToUpperInvariant()) } };
        DockPanel.SetDock(clear, Dock.Right);
        var panel = new DockPanel { Background = System.Windows.Media.Brushes.Transparent, Children = { head, new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = tiles } } };
        DockPanel.SetDock(head, Dock.Top);
        FileTiles.AcceptFiles(panel, DragDropEffects.Copy, dropped =>
            Change(() => files.AddRange(dropped.Where(d => !files.Contains(d, StringComparer.OrdinalIgnoreCase)))));
        Expanded = panel;
        Render();
    }

    public void Start() { }
    public void Stop() { }

    void Change(Action edit)
    {
        var had = HasCompactContent;
        edit();
        Render();
        if (had != HasCompactContent) CompactChanged?.Invoke();
    }

    void Render()
    {
        compactText.Text = files.Count == 1 ? FileTiles.Name(files[0]) : $"{files.Count} · {Strings.Shelf}";
        tiles.Children.Clear();
        if (files.Count == 0)
        {
            var empty = Ui.Text(Strings.ShelfEmpty, 12, dim: true);
            empty.TextWrapping = TextWrapping.Wrap;
            tiles.Children.Add(empty);
            return;
        }
        foreach (var f in files.ToList())
            tiles.Children.Add(FileTiles.Tile(f, Strings.RemoveFromShelf, () => Change(() => files.Remove(f)), dragOut: true));
    }
}
