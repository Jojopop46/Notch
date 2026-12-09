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
    public bool KeepsOpen => editor.IsKeyboardFocusWithin || search.IsKeyboardFocusWithin;
    public event Action? CompactChanged { add { } remove { } }

    readonly NotesStore store = new(Paths.Notes);
    readonly TextBlock title = Ui.Header(Strings.Notes.ToUpperInvariant());
    readonly StackPanel list = new();
    readonly ScrollViewer listView;
    readonly TextBox editor = new() { Style = (Style)Application.Current.Resources["NoteBox"] };
    readonly TextBox search = new() { Style = (Style)Application.Current.Resources["NoteBox"], AcceptsReturn = false, Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed };
    readonly Button pin;
    readonly Grid editView;
    readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    Guid? editing;

    public NotesModule()
    {
        listView = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list };

        var back = Ui.IconButton("", Strings.Back, CloseEditor);
        var delete = Ui.IconButton("\uE74D", Strings.DeleteNote, DeleteCurrent);
        pin = Ui.IconButton("\uE718", Strings.Pin, TogglePin);
        var task = Ui.IconButton("\uE73A", Strings.AddTask, AddTask);
        var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { pin, task, delete } };
        var editBar = new DockPanel { Children = { back, tools } };
        DockPanel.SetDock(back, Dock.Left);
        editView = new Grid { Visibility = Visibility.Collapsed };
        editView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        editView.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(editor, 1);
        editView.Children.Add(editBar);
        editView.Children.Add(editor);

        var add = Ui.IconButton("", Strings.NewNote, NewNote);
        Small(add);
        var find = Small(Ui.IconButton("\uE721", Strings.SearchNotes, ToggleSearch));
        var export = Small(Ui.IconButton("\uEDE1", Strings.ExportNotes, Export));
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6), Children = { add, export, find, title } };
        DockPanel.SetDock(add, Dock.Right);
        DockPanel.SetDock(export, Dock.Right);
        DockPanel.SetDock(find, Dock.Right);
        search.ToolTip = Strings.SearchNotes;
        search.TextChanged += (_, _) => RenderList();
        search.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) ToggleSearch(); };
        title.VerticalAlignment = VerticalAlignment.Center;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(search, 1);
        Grid.SetRow(listView, 2);
        Grid.SetRow(editView, 2);
        root.Children.Add(head);
        root.Children.Add(search);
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

    static readonly FontFamily IconFont = new("Segoe MDL2 Assets");

    static Button Small(Button b) { b.Width = b.Height = 24; b.FontSize = 11; return b; }

    void ToggleSearch()
    {
        var show = search.Visibility != Visibility.Visible;
        search.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        search.Text = "";
        if (show) { if (editing is not null) CloseEditor(); search.Focus(); }
    }

    void TogglePin()
    {
        if (editing is not Guid id) return;
        var pinned = !(store.All.FirstOrDefault(n => n.Id == id)?.Pinned ?? false);
        if (Safe(() => store.SetPinned(id, pinned))) ShowPin(pinned);
    }

    void ShowPin(bool pinned)
    {
        pin.Content = pinned ? "\uE77A" : "\uE718";
        pin.ToolTip = pinned ? Strings.Unpin : Strings.Pin;
    }

    // Pone "[ ] " al inicio de la línea del cursor (si no es ya una tarea).
    void AddTask()
    {
        var caret = editor.CaretIndex;
        var start = caret == 0 ? 0 : editor.Text.LastIndexOf('\n', caret - 1) + 1;
        if (NoteTasks.Parse(editor.Text[start..].Split('\n')[0]).Count == 0)
        {
            editor.Text = editor.Text.Insert(start, "[ ] ");
            caret += 4;
        }
        editor.Focus();
        editor.CaretIndex = caret;
    }

    void Export()
    {
        var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Strings.NotesExportFile);
        SaveNow();
        if (Safe(() => File.WriteAllText(file, store.ExportText())))
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{file}\"");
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
        ShowPin(n.Pinned);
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
            title.Themed(TextBlock.ForegroundProperty, "Dim");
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
        var notes = store.Search(search.Text);
        if (notes.Count == 0)
        {
            var empty = Ui.Text(store.All.Count == 0 ? Strings.NotesEmpty : Strings.NoResults, 12, dim: true);
            empty.TextWrapping = TextWrapping.Wrap;
            list.Children.Add(empty);
            return;
        }
        foreach (var n in notes)
        {
            var firstLine = n.Text.Split('\n', 2)[0].Trim();
            if (NoteTasks.Parse(firstLine).Count > 0) firstLine = firstLine[3..].Trim();
            var body = new StackPanel();
            var line = Ui.Text(firstLine.Length == 0 ? "…" : firstLine, 12);
            line.TextTrimming = TextTrimming.CharacterEllipsis;
            if (n.Pinned) line.Inlines.InsertBefore(line.Inlines.FirstInline, new System.Windows.Documents.Run("  ") { FontFamily = IconFont, FontSize = 10 });
            body.Children.Add(line);
            foreach (var t in NoteTasks.Parse(n.Text).Where(t => t.Line > 0).Take(5))
            {
                var box = new CheckBox { IsChecked = t.Done, Content = t.Label, FontSize = 11, Margin = new Thickness(0, 2, 0, 0) };
                box.Themed(Control.ForegroundProperty, "Fg");
                box.Click += (_, e) =>
                {
                    e.Handled = true; // si no, el clic sube a la nota y abre el editor con el texto anterior
                    Safe(() => store.Update(n.Id, NoteTasks.Toggle(n.Text, t.Line)));
                    RenderList();
                };
                body.Children.Add(box);
            }
            body.Children.Add(Ui.Text(n.Modified.ToString("dd MMM HH:mm"), 10, dim: true));
            var item = new Button
            {
                Style = null,
                BorderThickness = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 4),
                Cursor = System.Windows.Input.Cursors.Hand,
                Content = body,
                Template = FlatTemplate,
            };
            item.Themed(Control.BackgroundProperty, "Faint").Themed(Control.ForegroundProperty, "Fg");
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
