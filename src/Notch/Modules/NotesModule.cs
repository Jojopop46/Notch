using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Notch.Core;

namespace Notch.Modules;

/// <summary>Notas rápidas: lista y editor. Se guardan solas al dejar de escribir.</summary>
sealed class NotesModule : INotchModule
{
    public string Id => "notes";
    public string Title => Strings.Notes;
    public string Icon => "";
    public UIElement Compact { get; } = new Border();
    public UIElement Expanded { get; }
    public bool HasCompactContent => false;
    public bool KeepsOpen => editor.IsKeyboardFocusWithin;
    public event Action? CompactChanged { add { } remove { } }

    readonly NotesStore store = new(Paths.Notes);
    readonly TextBlock title = Ui.Header(Strings.Notes.ToUpperInvariant());
    readonly StackPanel list = new();
    readonly ScrollViewer listView;
    readonly TextBox editor = new() { Style = (Style)Application.Current.Resources["NoteBox"] };
    readonly Grid editView;
    readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    Guid? editing;

    public NotesModule()
    {
        listView = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list };

        var back = Ui.IconButton("", "Volver", CloseEditor);
        var delete = Ui.IconButton("", "Borrar nota", DeleteCurrent);
        var editBar = new DockPanel { Children = { back, delete } };
        DockPanel.SetDock(back, Dock.Left);
        delete.HorizontalAlignment = HorizontalAlignment.Right;
        editView = new Grid { Visibility = Visibility.Collapsed };
        editView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        editView.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(editor, 1);
        editView.Children.Add(editBar);
        editView.Children.Add(editor);

        var add = Ui.IconButton("", Strings.NewNote, NewNote);
        add.Width = add.Height = 24;
        add.FontSize = 11;
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6), Children = { add, title } };
        DockPanel.SetDock(add, Dock.Right);
        title.VerticalAlignment = VerticalAlignment.Center;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(listView, 1);
        Grid.SetRow(editView, 1);
        root.Children.Add(head);
        root.Children.Add(listView);
        root.Children.Add(editView);
        Expanded = root;

        editor.TextChanged += (_, _) => { saveTimer.Stop(); saveTimer.Start(); };
        saveTimer.Tick += (_, _) => SaveNow();
        RenderList();
    }

    public void Start() { }
    public void Stop() { if (editing is not null) CloseEditor(); }

    // Al cerrarse la notch se guarda; una nota que quedó vacía se descarta en vez de quedar como "…".
    public void OnExpandedChanged(bool expanded)
    {
        if (expanded) return;
        if (editing is not null && string.IsNullOrWhiteSpace(editor.Text)) CloseEditor();
        else SaveNow();
    }

    void NewNote()
    {
        Note? n = null;
        if (Safe(() => n = store.Add(""))) Open(n!);
    }

    void Open(Note n)
    {
        editing = n.Id;
        editor.Text = n.Text;
        listView.Visibility = Visibility.Collapsed;
        editView.Visibility = Visibility.Visible;
        editor.Focus();
        editor.CaretIndex = editor.Text.Length;
    }

    void CloseEditor()
    {
        SaveNow();
        if (editing is Guid id && string.IsNullOrWhiteSpace(editor.Text)) Safe(() => store.Delete(id)); // nota vacía: no se guarda
        editing = null;
        editView.Visibility = Visibility.Collapsed;
        listView.Visibility = Visibility.Visible;
        RenderList();
    }

    void DeleteCurrent()
    {
        if (editing is Guid id) Safe(() => store.Delete(id));
        editing = null;
        editor.Text = "";
        CloseEditor();
    }

    void SaveNow()
    {
        saveTimer.Stop();
        if (editing is Guid id) Safe(() => store.Update(id, editor.Text));
    }

    // Si el disco falla, avisar en la propia notch: el texto sigue en el editor y se reintenta al seguir escribiendo.
    bool Safe(Action write)
    {
        try
        {
            write();
            title.Text = Strings.Notes.ToUpperInvariant();
            title.Foreground = Ui.Dim;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            title.Text = $"{Strings.Notes.ToUpperInvariant()} · {Strings.SaveFailed}";
            title.Foreground = Brushes.Orange;
            return false;
        }
    }

    void RenderList()
    {
        list.Children.Clear();
        if (store.All.Count == 0)
        {
            var empty = Ui.Text(Strings.NotesEmpty, 12, color: Ui.Dim);
            empty.TextWrapping = TextWrapping.Wrap;
            list.Children.Add(empty);
            return;
        }
        foreach (var n in store.All)
        {
            var firstLine = n.Text.Split('\n', 2)[0].Trim();
            var item = new Button
            {
                Style = null,
                Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
                BorderThickness = new Thickness(0),
                Foreground = Brushes.White,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 4),
                Cursor = System.Windows.Input.Cursors.Hand,
                Content = new StackPanel
                {
                    Children =
                    {
                        Ui.Text(firstLine.Length == 0 ? "…" : firstLine, 12),
                        Ui.Text(n.Modified.ToString("dd MMM HH:mm"), 10, color: Ui.Dim),
                    },
                },
                Template = FlatTemplate,
            };
            item.Click += (_, _) => Open(n);
            list.Children.Add(item);
        }
    }

    // Plantilla sin el cromado azul de Windows para los elementos de la lista.
    static readonly ControlTemplate FlatTemplate = BuildFlatTemplate();
    static ControlTemplate BuildFlatTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }
}
