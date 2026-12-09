using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Notch.Core;

namespace Notch.Modules;

/// <summary>Los últimos textos copiados, para volver a copiarlos con un clic. Solo en memoria.</summary>
sealed class ClipboardModule : INotchModule
{
    public string Id => "clipboard";
    public string Title => Strings.Clipboard;
    public string Icon => "";
    public UIElement Compact { get; } = new Border();
    public UIElement Expanded { get; }
    public bool HasCompactContent => false;
    public bool KeepsOpen => false;
    public event Action? CompactChanged { add { } remove { } }

    const int WM_CLIPBOARDUPDATE = 0x031D;
    [DllImport("user32.dll", SetLastError = true)] static extern bool AddClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError = true)] static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    readonly ClipboardHistory history = new();
    readonly StackPanel list = new();
    HwndSource? listener;

    public ClipboardModule()
    {
        var clear = Ui.IconButton("", Strings.ClearAll, () => { history.Clear(); Render(); });
        clear.Width = clear.Height = 24;
        clear.FontSize = 11;
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6), Children = { clear, Ui.Header(Strings.Clipboard.ToUpperInvariant()) } };
        DockPanel.SetDock(clear, Dock.Right);
        var root = new DockPanel { Children = { head, new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list } } };
        DockPanel.SetDock(head, Dock.Top);
        Expanded = root;
        Render();
    }

    // Ventana invisible solo para recibir el aviso de Windows de "cambió el portapapeles".
    public void Start()
    {
        if (listener is not null) return;
        listener = new HwndSource(new HwndSourceParameters("NotchClipboard") { ParentWindow = new IntPtr(-3) }); // HWND_MESSAGE
        listener.AddHook(Hook);
        AddClipboardFormatListener(listener.Handle);
    }

    public void Stop()
    {
        if (listener is null) return;
        RemoveClipboardFormatListener(listener.Handle);
        listener.Dispose();
        listener = null;
    }

    IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == WM_CLIPBOARDUPDATE) Application.Current.Dispatcher.BeginInvoke(Capture);
        return IntPtr.Zero;
    }

    void Capture()
    {
        try
        {
            // Los gestores de contraseñas marcan lo que copian para que nadie lo guarde: se respeta.
            if (Clipboard.ContainsData("ExcludeClipboardContentFromMonitorProcessing") || !Clipboard.ContainsText()) return;
            if (history.Add(Clipboard.GetText())) Render();
        }
        catch (COMException) { } // otra app tiene abierto el portapapeles: este cambio se pierde
    }

    void Render()
    {
        list.Children.Clear();
        if (history.Items.Count == 0)
        {
            var empty = Ui.Text(Strings.ClipboardEmpty, 12, dim: true);
            empty.TextWrapping = TextWrapping.Wrap;
            list.Children.Add(empty);
            return;
        }
        foreach (var text in history.Items)
        {
            var preview = Ui.Text(string.Join(' ', text.Split((char[])['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)), 12);
            preview.TextTrimming = TextTrimming.CharacterEllipsis;
            var item = Ui.ListItem(preview, () => Copy(text));
            item.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            item.ToolTip = Strings.CopyAgain;
            list.Children.Add(item);
        }
    }

    static void Copy(string text)
    {
        try { Clipboard.SetDataObject(text, true); }
        catch (COMException) { } // portapapeles ocupado: el usuario puede volver a pulsar
    }
}
