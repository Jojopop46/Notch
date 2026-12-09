using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Notch;

/// <summary>Cuadros de archivo con su icono de Windows, para el lanzador y la bandeja.</summary>
static class FileTiles
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFO
    {
        public IntPtr hIcon; public int iIcon; public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO info, uint size, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    /// <summary>Icono grande de Windows del archivo, carpeta o acceso directo; null si ya no existe.</summary>
    public static ImageSource? Icon(string path)
    {
        var info = new SHFILEINFO();
        if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), 0x100) == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null; // SHGFI_ICON
        try
        {
            var img = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            img.Freeze();
            return img;
        }
        finally { DestroyIcon(info.hIcon); }
    }

    public static string Name(string path)
    {
        var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (trimmed.Length <= 2) return path; // raíz de una unidad: "C:\"
        return Directory.Exists(path) ? Path.GetFileName(trimmed) : Path.GetFileNameWithoutExtension(path);
    }

    public static void Open(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException) { } // se movió o se borró
    }

    /// <summary>Rutas de archivos arrastrados, o vacío si lo arrastrado no son archivos.</summary>
    public static string[] Dropped(IDataObject data) =>
        data.GetDataPresent(DataFormats.FileDrop) ? (string[])data.GetData(DataFormats.FileDrop) : [];

    /// <summary>Acepta archivos arrastrados sobre el panel y se los pasa a onDrop.</summary>
    public static void AcceptFiles(FrameworkElement panel, DragDropEffects effect, Action<string[]> onDrop)
    {
        panel.AllowDrop = true;
        panel.DragOver += (_, e) =>
        {
            // Si el origen no permite el efecto preferido (p. ej. solo "copiar"), se acepta como copia: solo se guarda la ruta.
            e.Effects = Dropped(e.Data).Length == 0 ? DragDropEffects.None
                : e.AllowedEffects.HasFlag(effect) ? effect : e.AllowedEffects & DragDropEffects.Copy;
            e.Handled = true;
        };
        panel.Drop += (_, e) => { var files = Dropped(e.Data); if (files.Length > 0) onDrop(files); e.Handled = true; };
    }

    /// <summary>Un cuadro: clic abre; clic derecho, quitar. Con dragOut se puede arrastrar el archivo fuera.</summary>
    public static FrameworkElement Tile(string path, string removeTip, Action remove, bool dragOut)
    {
        var name = Ui.Text(Name(path), 11);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.HorizontalAlignment = HorizontalAlignment.Center;
        var tile = new Border
        {
            Width = 64, Padding = new Thickness(4, 6, 4, 4), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(8),
            Cursor = Cursors.Hand, ToolTip = path,
            Child = new StackPanel { Children = { new Image { Source = Icon(path), Width = 32, Height = 32 }, name } },
            ContextMenu = new ContextMenu { Items = { MenuItem(removeTip, remove) } },
        }.Themed(Border.BackgroundProperty, "Faint");

        Point? down = null;
        tile.MouseLeftButtonDown += (_, e) => { down = e.GetPosition(tile); e.Handled = true; };
        tile.MouseLeftButtonUp += (_, _) => { if (down is not null) Open(path); down = null; };
        tile.MouseLeave += (_, e) =>
        {
            // Salir del cuadro con el botón pulsado inicia el arrastre hacia otra app.
            if (!dragOut || down is null || e.LeftButton != MouseButtonState.Pressed) { down = null; return; }
            down = null;
            DragDrop.DoDragDrop(tile, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
        };
        return tile;
    }

    static MenuItem MenuItem(string header, Action click)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => click();
        return item;
    }
}
