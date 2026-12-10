using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Notch.Core;
using Screen = System.Windows.Forms.Screen;

namespace Notch;

/// <summary>La notch: píldora compacta en un borde de la pantalla que se expande con hover o atajo; se puede arrastrar a otro sitio.</summary>
public sealed class NotchWindow : Window
{
    const int HotkeyId = 0x4E43;

    readonly IReadOnlyDictionary<string, INotchModule> all;
    const double GlowSpace = 18, IslandGap = 8;
    readonly Border shell = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, ClipToBounds = true };
    // Lleva la sombra: en el propio shell la recortaría ClipToBounds.
    readonly Grid frame = new();
    double barWidth; // forma "barra": ancho del monitor en DIPs
    ((int X, int Y) Cursor, (int X, int Y) Window)? grab; // al pulsar: para arrastrarla
    bool dragging;
    readonly Grid compactHost = new();
    // Margen derecho extra: ahí va el botón de Ajustes.
    readonly Grid expandedHost = new() { Margin = new Thickness(16, 10, 44, 14) };
    readonly Grid expandedLayer = new() { Opacity = 0, IsHitTestVisible = false };
    readonly ContentControl quickHost = new() { Margin = new Thickness(16, 10, 44, 14), Visibility = Visibility.Collapsed };
    bool quickOpen;
    readonly TextBlock clock = new() { FontSize = 14, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    readonly DispatcherTimer collapseTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly DispatcherTimer watchTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly DispatcherTimer pulseEnd = new() { Interval = TimeSpan.FromSeconds(2.5) };
    List<INotchModule> active = [];
    AppSettings s;
    HwndSource? source;
    bool expanded, paused;
    DateTime lastDrag;

    public event Action<string>? HotkeyFailed;
    public event Action? SettingsRequested;
    public event Action<Func<AppSettings, AppSettings>>? SettingsChangeRequested;

    public NotchWindow(AppSettings settings, IReadOnlyDictionary<string, INotchModule> modules)
    {
        s = settings;
        all = modules;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Ui.SetForeground(Resources, Colors.White);
        this.Themed(ForegroundProperty, "Fg");

        var settingsButton = Ui.IconButton("", Strings.QuickSettings, () => ShowQuick(!quickOpen));
        settingsButton.HorizontalAlignment = HorizontalAlignment.Right;
        settingsButton.VerticalAlignment = VerticalAlignment.Top;
        settingsButton.Margin = new Thickness(0, 8, 10, 0);
        expandedLayer.Children.Add(expandedHost);
        expandedLayer.Children.Add(quickHost);
        expandedLayer.Children.Add(settingsButton);
        shell.Child = new Grid { Children = { compactHost, expandedLayer } };
        frame.Children.Add(shell);
        Content = frame;

        shell.MouseEnter += (_, _) => { collapseTimer.Stop(); if (s.OpenOnHover) Expand(); };
        shell.MouseLeave += (_, _) => collapseTimer.Start();
        // Arrastrar archivos encima la abre (bandeja, lanzador); durante el arrastre no llegan eventos de mouse,
        // así que se recuerda el último paso para no cerrarla a mitad.
        shell.AllowDrop = true;
        shell.PreviewDragOver += (_, _) => { lastDrag = DateTime.Now; collapseTimer.Start(); if (!expanded) Expand(); };
        // Pulsar y mover la arrastra; soltarla la pega al borde y tercio más cercanos.
        // Un clic sin mover también abre: es la vía que queda si el hover está apagado y el atajo ocupado.
        shell.MouseLeftButtonDown += (_, _) => { if (source is null) return; grab = (Win32.CursorPos(), Win32.WindowPos(source.Handle)); shell.CaptureMouse(); };
        shell.MouseMove += (_, e) => DragNotch(e);
        shell.MouseLeftButtonUp += (_, _) => DropNotch();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        Deactivated += (_, _) => collapseTimer.Start();
        collapseTimer.Tick += (_, _) =>
        {
            if (shell.IsMouseOver || DateTime.Now - lastDrag < TimeSpan.FromSeconds(1) || active.Any(m => m.KeepsOpen)) return; // reintenta en el siguiente tick
            collapseTimer.Stop();
            Collapse();
        };
        pulseEnd.Tick += (_, _) => { pulseEnd.Stop(); if (!expanded) SetShellSize(false, animate: true); };
        watchTimer.Tick += (_, _) =>
        {
            clock.Text = DateTime.Now.ToString("HH:mm");
            UpdateVisibility();
        };

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Win32.MakeToolWindow(hwnd);
            source = HwndSource.FromHwnd(hwnd);
            source.AddHook(WndProc);
            RegisterHotkey();
        };
        Loaded += (_, _) => { ApplySettings(s); watchTimer.Start(); clock.Text = DateTime.Now.ToString("HH:mm"); };
        Closed += (_, _) =>
        {
            // Al salir, un tick pendiente haría Show() sobre la ventana cerrada (quedaba en error.log).
            closed = true;
            watchTimer.Stop();
            collapseTimer.Stop();
            pulseEnd.Stop();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            if (source is not null) Win32.UnregisterHotKey(source.Handle, HotkeyId);
            foreach (var m in active) m.Stop();
        };
    }

    bool built;

    public void ApplySettings(AppSettings settings)
    {
        var hotkeyChanged = settings.Hotkey != s.Hotkey;
        // Mover un deslizador de Ajustes llega aquí en cada paso: los módulos solo se rearman si cambió la lista o la distribución.
        var modulesChanged = !built || !settings.Modules.SequenceEqual(s.Modules) || settings.Layout != s.Layout;
        built = true;
        s = settings;
        var t = s.Theme;

        FontFamily = new FontFamily(t.FontFamily);
        var bg = new SolidColorBrush(ParseColor(t.Background, Colors.Black)) { Opacity = t.Opacity };
        shell.Background = bg;
        Ui.SetForeground(Resources, ParseColor(t.Foreground, Colors.White));
        var accent = ParseColor(t.Accent, Color.FromRgb(0x4F, 0x8C, 0xFF));
        Resources["Accent"] = new SolidColorBrush(accent);

        // Forma y borde: la notch y la barra se pegan al borde (sin línea en ese lado); la isla flota.
        var bottom = s.Edge == "bottom";
        shell.VerticalAlignment = bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        shell.HorizontalAlignment = t.Shape == "bar" ? HorizontalAlignment.Center
            : s.Align switch { "left" => HorizontalAlignment.Left, "right" => HorizontalAlignment.Right, _ => HorizontalAlignment.Center };
        shell.BorderBrush = t.Glow ? new SolidColorBrush(accent) { Opacity = 0.7 } : null;
        shell.BorderThickness = !t.Glow ? new Thickness(0) : t.Shape == "island" ? new Thickness(1) : bottom ? new Thickness(1, 1, 1, 0) : new Thickness(1, 0, 1, 1);
        frame.Effect = t.Glow ? new DropShadowEffect { Color = accent, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.8 } : null;
        var side = t.Glow ? GlowSpace : 0;
        var gap = t.Shape == "island" ? IslandGap : 0;
        frame.Margin = bottom ? new Thickness(side, side, side, gap) : new Thickness(side, gap, side, side);

        // Módulos: se arrancan/paran según la lista y el orden de los ajustes.
        if (modulesChanged)
        {
            var wanted = s.Modules.Where(all.ContainsKey).Distinct().Select(id => all[id]).ToList();
            foreach (var m in active.Except(wanted)) { m.Stop(); m.CompactChanged -= RefreshCompact; m.Attention -= Pulse; }
            foreach (var m in wanted.Except(active)) { m.Start(); m.CompactChanged += RefreshCompact; m.Attention += Pulse; }
            active = wanted;
        }
        foreach (var m in active) m.OnSettingsChanged(s);
        if (modulesChanged) BuildExpanded();
        if (quickOpen) ShowQuick(true); // refleja lo recién elegido
        RefreshCompact();

        PlaceOnScreen();
        SetShellSize(expanded, animate: false);
        if (hotkeyChanged) RegisterHotkey();
        UpdateVisibility();
    }

    // Monitor conectado/desconectado, dock, cambio de resolución: recolocar.
    void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(PlaceOnScreen);

    // Un color mal escrito a mano en settings.json no debe dejar la notch sin dibujar.
    static Color ParseColor(string text, Color fallback)
    {
        try { return (Color)ColorConverter.ConvertFromString(text); }
        catch (Exception e) when (e is FormatException or NotSupportedException or ArgumentException) { return fallback; }
    }

    public void SetPaused(bool p) { paused = p; UpdateVisibility(); }

    public void Expand()
    {
        if (expanded) return;
        expanded = true;
        if (quickOpen) ShowQuick(false); // se abre siempre en los módulos
        foreach (var m in active) m.OnExpandedChanged(true);
        SetShellSize(true, animate: true);
    }

    public void Collapse()
    {
        if (!expanded) return;
        expanded = false;
        foreach (var m in active) m.OnExpandedChanged(false);
        SetShellSize(false, animate: true);
    }

    void ShowQuick(bool open)
    {
        quickOpen = open;
        quickHost.Content = open
            ? new QuickSettings(s, all.Values, change => SettingsChangeRequested?.Invoke(change), () => { Collapse(); SettingsRequested?.Invoke(); })
            : null;
        quickHost.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        expandedHost.Visibility = open ? Visibility.Hidden : Visibility.Visible;
    }

    void BuildExpanded()
    {
        expandedHost.Children.Clear();
        expandedHost.ColumnDefinitions.Clear();
        expandedHost.RowDefinitions.Clear();
        if (NotchLayout.UseTabs(s.Layout, active.Count)) { BuildTabs(); return; }
        for (var i = 0; i < active.Count; i++)
        {
            if (i > 0)
            {
                expandedHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
                var sep = new Border { Margin = new Thickness(0, 6, 0, 6) }.Themed(Border.BackgroundProperty, "Soft");
                Grid.SetColumn(sep, expandedHost.ColumnDefinitions.Count - 1);
                expandedHost.Children.Add(sep);
            }
            expandedHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var view = active[i].Expanded;
            (LogicalTreeHelper.GetParent(view) as Panel)?.Children.Remove(view);
            if (view is FrameworkElement fe) fe.Margin = new Thickness(i == 0 ? 0 : 12, 0, i == active.Count - 1 ? 0 : 12, 0);
            Grid.SetColumn(view, expandedHost.ColumnDefinitions.Count - 1);
            expandedHost.Children.Add(view);
        }
    }

    string? selectedTab; // se recuerda mientras la app está abierta

    /// <summary>Un módulo a la vez, con una fila de pestañas arriba (para cuando no caben en columnas).</summary>
    void BuildTabs()
    {
        if (active.Count == 0) return;
        var selected = active.FirstOrDefault(m => m.Id == selectedTab) ?? active[0];
        selectedTab = selected.Id;

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        foreach (var m in active)
        {
            var tab = new Button
            {
                Style = (Style)Application.Current.Resources["TabButton"],
                Tag = m == selected ? "selected" : null,
                ToolTip = m.Title,
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new TextBlock { Text = m.Icon, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = m.Title, FontSize = 12, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center },
                    },
                },
            };
            System.Windows.Automation.AutomationProperties.SetName(tab, m.Title);
            tab.Click += (_, _) => { selectedTab = m.Id; BuildExpanded(); };
            bar.Children.Add(tab);
        }

        expandedHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        expandedHost.RowDefinitions.Add(new RowDefinition());
        expandedHost.Children.Add(bar);
        var view = selected.Expanded;
        (LogicalTreeHelper.GetParent(view) as Panel)?.Children.Remove(view);
        if (view is FrameworkElement fe) fe.Margin = new Thickness(0);
        Grid.SetRow(view, 1);
        expandedHost.Children.Add(view);
    }

    void RefreshCompact()
    {
        var first = active.FirstOrDefault(m => m.CompactUrgent) ?? active.FirstOrDefault(m => m.HasCompactContent);
        UIElement content = first?.Compact ?? clock;
        if (compactHost.Children.Count == 1 && compactHost.Children[0] == content) return;
        compactHost.Children.Clear();
        (LogicalTreeHelper.GetParent(content) as Panel)?.Children.Remove(content);
        compactHost.Children.Add(content);
    }

    void SetShellSize(bool big, bool animate)
    {
        var t = s.Theme;
        var (w, h) = big ? (t.ExpandedWidth, t.ExpandedHeight) : (CompactWidth, t.Height);
        var r = t.CornerRadius;
        shell.CornerRadius = t.Shape == "island" ? new CornerRadius(r)
            : t.Shape == "bar" && !big ? new CornerRadius(0)
            : s.Edge == "bottom" ? new CornerRadius(r, r, 0, 0) : new CornerRadius(0, 0, r, r);
        var d = animate ? TimeSpan.FromMilliseconds(t.AnimationMs) : TimeSpan.Zero;
        AnimateShell(w, h, d);
        compactHost.BeginAnimation(OpacityProperty, new DoubleAnimation(big ? 0 : 1, d));
        expandedLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(big ? 1 : 0, d));
        compactHost.IsHitTestVisible = !big;
        expandedLayer.IsHitTestVisible = big;
    }

    void AnimateShell(double w, double h, TimeSpan d)
    {
        // La animación necesita un valor de partida; Width/Height empiezan en NaN (auto).
        if (double.IsNaN(shell.Width)) { shell.Width = w; shell.Height = h; }
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        shell.BeginAnimation(WidthProperty, new DoubleAnimation(w, d) { EasingFunction = ease });
        shell.BeginAnimation(HeightProperty, new DoubleAnimation(h, d) { EasingFunction = ease });
    }

    /// <summary>Efecto "Dynamic Island": la notch cerrada crece un momento para que se note el aviso.</summary>
    void Pulse()
    {
        if (expanded || !s.PulseOnEvents || Visibility != Visibility.Visible) return;
        var t = s.Theme;
        AnimateShell(Math.Min(CompactWidth + 120, Width - frame.Margin.Left - frame.Margin.Right), t.Height + 10, TimeSpan.FromMilliseconds(Math.Max(t.AnimationMs, 150)));
        pulseEnd.Stop();
        pulseEnd.Start();
    }

    double CompactWidth => s.Theme.Shape == "bar" ? barWidth : s.Theme.Width;

    void PlaceOnScreen()
    {
        var screens = Screen.AllScreens;
        var screen = screens[ScreenPicker.Pick(s.MonitorIndex, screens.Length, PrimaryIndex(screens))];
        var b = screen.Bounds; // píxeles reales: la app es "por monitor" (app.manifest)
        // Tamaño y desplazamiento en la escala del monitor de destino, no la del monitor donde está ahora.
        var scale = Win32.ScaleAt(b.Left + b.Width / 2, b.Top + b.Height / 2);
        var t = s.Theme;
        var (mx, my) = (frame.Margin.Left + frame.Margin.Right, frame.Margin.Top + frame.Margin.Bottom);
        var oldBar = barWidth;
        barWidth = b.Width / scale - mx;
        Width = Math.Max(CompactWidth, t.ExpandedWidth) + mx;
        Height = Math.Max(t.Height + 10, t.ExpandedHeight) + my; // +10: el pulso de aviso
        if (t.Shape == "bar" && oldBar != barWidth) SetShellSize(expanded, animate: false); // otro monitor u otra resolución
        if (source is null) return; // aún sin ventana: ApplySettings la coloca en Loaded
        var left = t.Shape == "bar" ? b.Left : Placement.Left(b.Left, b.Width, Width * scale, s.OffsetX * scale, s.Align);
        // Abajo se queda sobre la barra de tareas (área de trabajo); arriba, pegada al borde como siempre.
        var top = s.Edge == "bottom" ? screen.WorkingArea.Bottom - (int)Math.Round(Height * scale) : b.Top;
        Win32.MoveTo(source.Handle, (int)Math.Round(left), top);
    }

    void DragNotch(MouseEventArgs e)
    {
        if (grab is not { } g || e.LeftButton != MouseButtonState.Pressed || source is null) return;
        var c = Win32.CursorPos();
        if (!dragging && Math.Abs(c.X - g.Cursor.X) + Math.Abs(c.Y - g.Cursor.Y) < 12) return; // un clic con pulso tembloroso no es arrastre
        if (!dragging) { dragging = true; Collapse(); shell.Cursor = Cursors.SizeAll; }
        Win32.MoveTo(source.Handle, g.Window.X + c.X - g.Cursor.X, g.Window.Y + c.Y - g.Cursor.Y);
    }

    void DropNotch()
    {
        var wasDragging = dragging;
        (grab, dragging, shell.Cursor) = (null, false, null);
        shell.ReleaseMouseCapture();
        if (!wasDragging) { if (!expanded) { Expand(); collapseTimer.Start(); } return; }
        var (x, y) = Win32.CursorPos();
        var screens = Screen.AllScreens;
        var screen = Screen.FromPoint(new System.Drawing.Point(x, y));
        var b = screen.Bounds;
        var (edge, align) = Placement.Snap(x, y, b.Left, b.Top, b.Width, b.Height);
        var index = Math.Max(0, Array.FindIndex(screens, sc => sc.DeviceName == screen.DeviceName));
        SettingsChangeRequested?.Invoke(x => x with { Edge = edge, Align = align, MonitorIndex = index, OffsetX = 0 });
        PlaceOnScreen(); // si cayó en el mismo sitio, los ajustes no cambian: volver a colocarla igual
    }

    // Al pasar a un monitor con otra escala WPF redimensiona la ventana: hay que volver a centrarla.
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(PlaceOnScreen);
    }

    public static int PrimaryIndex(Screen[] screens) => Math.Max(0, Array.FindIndex(screens, x => x.Primary));

    public bool HotkeyRegistered { get; private set; }

    bool closed;

    void UpdateVisibility()
    {
        if (closed) return;
        var hide = paused || (s.HideInFullscreen && source is not null && Win32.IsFullscreenAppRunning(source.Handle));
        if (hide && IsVisible) { Collapse(); collapseTimer.Stop(); Hide(); } // nunca reaparecer abierta
        else if (!hide && !IsVisible) Show();
    }

    void RegisterHotkey()
    {
        if (source is null) return;
        Win32.UnregisterHotKey(source.Handle, HotkeyId);
        var parsed = Win32.ParseHotkey(s.Hotkey);
        HotkeyRegistered = parsed is not null && Win32.RegisterHotKey(source.Handle, HotkeyId, parsed.Value.Mods, parsed.Value.Vk);
        if (!HotkeyRegistered) HotkeyFailed?.Invoke(s.Hotkey);
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == Win32.WM_HOTKEY && w.ToInt32() == HotkeyId)
        {
            handled = true;
            if (!IsVisible) return IntPtr.Zero; // oculta (pausa o pantalla completa): abrirla la dejaría atascada abierta
            if (expanded) Collapse();
            else { Expand(); Activate(); }
        }
        return IntPtr.Zero;
    }
}
