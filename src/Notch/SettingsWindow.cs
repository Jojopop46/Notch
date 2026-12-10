using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Notch.Core;

namespace Notch;

/// <summary>Ajustes: cada cambio se aplica a la notch al instante y se guarda.</summary>
public sealed class SettingsWindow : Window
{
    static readonly Dictionary<string, string> ModuleNames = new()
    {
        ["music"] = Strings.Music, ["weather"] = Strings.Weather, ["notes"] = Strings.Notes,
        ["pomodoro"] = Strings.Pomodoro, ["system"] = Strings.SystemStatus,
        ["notifications"] = Strings.Notifications, ["clipboard"] = Strings.Clipboard,
        ["launcher"] = Strings.Launcher, ["shelf"] = Strings.Shelf, ["devices"] = Strings.Devices,
        ["calendar"] = Strings.Calendar,
    };

    readonly Action<AppSettings> save;
    readonly WeatherService weather;
    readonly HttpClient http;
    AppSettings s;
    readonly TabControl tabs = new() { Margin = new Thickness(10) };
    bool loading;

    readonly Func<bool> hotkeyRegistered;

    public SettingsWindow(AppSettings settings, Action<AppSettings> save, HttpClient http, Func<bool> hotkeyRegistered)
    {
        s = settings;
        this.save = save;
        this.hotkeyRegistered = hotkeyRegistered;
        this.http = http;
        weather = new WeatherService(http, Paths.WeatherCache);
        Title = $"{App.AppName} — {Strings.Settings}";
        Width = 520;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/notch.ico"));
        Content = tabs;
        Build();
    }

    void Update(Func<AppSettings, AppSettings> change)
    {
        if (loading) return;
        s = change(s);
        save(s);
    }

    /// <summary>Los ajustes cambiaron desde la notch (ajustes rápidos): mostrar los nuevos valores.</summary>
    public void Reload(AppSettings settings) { s = settings; Build(); }

    void UpdateTheme(Func<Theme, Theme> change) => Update(x => x with { Theme = change(x.Theme) });

    void Build()
    {
        loading = true;
        var selected = tabs.SelectedIndex;
        tabs.Items.Clear();
        tabs.Items.Add(Tab(Strings.TabAppearance, AppearancePage()));
        tabs.Items.Add(Tab(Strings.TabPosition, PositionPage()));
        tabs.Items.Add(Tab(Strings.Modules, ModulesPage()));
        tabs.Items.Add(Tab(Strings.TabBehavior, BehaviorPage()));
        tabs.Items.Add(Tab(Strings.Weather, WeatherPage()));
        tabs.Items.Add(Tab(Strings.Calendar, CalendarPage()));
        tabs.Items.Add(Tab(Strings.TabThemes, ThemesPage()));
        tabs.SelectedIndex = Math.Max(0, selected);
        loading = false;
    }

    static TabItem Tab(string header, UIElement content) =>
        new() { Header = header, Content = new ScrollViewer { Content = content, Padding = new Thickness(14), VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };

    static FrameworkElement Row(string label, UIElement control)
    {
        var l = new Label { Content = label, Width = 170, VerticalAlignment = VerticalAlignment.Center, Target = control as UIElement };
        var d = new DockPanel { Margin = new Thickness(0, 4, 0, 4), Children = { l, control } };
        DockPanel.SetDock(l, Dock.Left);
        return d;
    }

    static FrameworkElement Slider(double min, double max, double value, double step, string format, Action<double> changed)
    {
        var text = new TextBlock { Width = 50, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right, Text = value.ToString(format) };
        var sl = new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = step, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        sl.ValueChanged += (_, e) => { text.Text = e.NewValue.ToString(format); changed(e.NewValue); };
        var d = new DockPanel { Children = { text, sl } };
        DockPanel.SetDock(text, Dock.Right);
        return d;
    }

    static FrameworkElement ColorBox(string value, Action<string> changed)
    {
        var swatch = new Border { Width = 22, Height = 22, Margin = new Thickness(6, 0, 0, 0), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
        var box = new TextBox { Text = value, VerticalContentAlignment = VerticalAlignment.Center };
        void Paint()
        {
            try
            {
                var c = (Color)ColorConverter.ConvertFromString(box.Text);
                swatch.Background = new SolidColorBrush(c);
                box.ClearValue(Border.BorderBrushProperty);
                changed(box.Text);
            }
            catch (Exception e) when (e is FormatException or NotSupportedException or ArgumentException)
            {
                box.BorderBrush = Brushes.Red; // se ignora hasta que sea un color válido
            }
        }
        Paint(); // un color inválido en settings.json no debe impedir abrir Ajustes
        box.TextChanged += (_, _) => Paint();
        var d = new DockPanel { Children = { swatch, box } };
        DockPanel.SetDock(swatch, Dock.Right);
        return d;
    }

    static CheckBox Check(string text, bool value, Action<bool> changed)
    {
        var c = new CheckBox { Content = text, IsChecked = value, Margin = new Thickness(0, 6, 0, 6) };
        c.Click += (_, _) => changed(c.IsChecked == true);
        return c;
    }

    UIElement AppearancePage()
    {
        var t = s.Theme;
        var fonts = new ComboBox { IsEditable = true, Text = t.FontFamily, ItemsSource = Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(n => n).ToList() };
        fonts.SelectionChanged += (_, _) => { if (fonts.SelectedItem is string f) UpdateTheme(x => x with { FontFamily = f }); };
        // También vale escribir el nombre a mano (se aplica al salir del campo).
        fonts.LostFocus += (_, _) =>
        {
            var typed = fonts.Text.Trim();
            if (typed.Length > 0 && typed != s.Theme.FontFamily) UpdateTheme(x => x with { FontFamily = typed });
        };
        return new StackPanel
        {
            Children =
            {
                Row(Strings.WidthCollapsed, Slider(200, 600, t.Width, 10, "0", v => UpdateTheme(x => x with { Width = v }))),
                Row(Strings.HeightCollapsed, Slider(24, 60, t.Height, 2, "0", v => UpdateTheme(x => x with { Height = v }))),
                Row(Strings.WidthExpanded, Slider(400, 1000, t.ExpandedWidth, 10, "0", v => UpdateTheme(x => x with { ExpandedWidth = v }))),
                Row(Strings.HeightExpanded, Slider(180, 500, t.ExpandedHeight, 10, "0", v => UpdateTheme(x => x with { ExpandedHeight = v }))),
                Row(Strings.CornerRadius, Slider(0, 40, t.CornerRadius, 1, "0", v => UpdateTheme(x => x with { CornerRadius = v }))),
                Row(Strings.BackgroundColor, ColorBox(t.Background, v => UpdateTheme(x => x with { Background = v }))),
                Row(Strings.Opacity, Slider(0.3, 1, t.Opacity, 0.05, "0.00", v => UpdateTheme(x => x with { Opacity = v }))),
                Row(Strings.AccentColor, ColorBox(t.Accent, v => UpdateTheme(x => x with { Accent = v }))),
                Row(Strings.TextColor, ColorBox(t.Foreground, v => UpdateTheme(x => x with { Foreground = v }))),
                Row(Strings.Font, fonts),
                Row(Strings.StyleShape, Choice(Theme.Shapes, [Strings.StyleShapeNotch, Strings.StyleShapeIsland, Strings.StyleShapeBar], t.Shape, v => UpdateTheme(x => x with { Shape = v }))),
                Check(Strings.StyleGlow, t.Glow, v => UpdateTheme(x => x with { Glow = v })),
                Row(Strings.AnimationMs, Slider(0, 800, t.AnimationMs, 20, "0", v => UpdateTheme(x => x with { AnimationMs = (int)v }))),
            },
        };
    }

    UIElement PositionPage()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        var monitor = new ComboBox
        {
            ItemsSource = screens.Select((sc, i) => $"{i + 1}: {sc.Bounds.Width}×{sc.Bounds.Height}{(sc.Primary ? " " + Strings.PrimaryMonitor : "")}").ToList(),
            SelectedIndex = ScreenPicker.Pick(s.MonitorIndex, screens.Length, NotchWindow.PrimaryIndex(screens)),
        };
        monitor.SelectionChanged += (_, _) => Update(x => x with { MonitorIndex = monitor.SelectedIndex });
        return new StackPanel
        {
            Children =
            {
                Row(Strings.Monitor, monitor),
                Row(Strings.PosEdge, Choice(Placement.Edges, [Strings.PosEdgeTop, Strings.PosEdgeBottom], s.Edge, v => Update(x => x with { Edge = v }))),
                Row(Strings.PosAlign, Choice(Placement.Aligns, [Strings.PosAlignLeft, Strings.PosAlignCenter, Strings.PosAlignRight], s.Align, v => Update(x => x with { Align = v }))),
                Row(Strings.OffsetX, Slider(-800, 800, s.OffsetX, 10, "0", v => Update(x => x with { OffsetX = v }))),
                new TextBlock { Foreground = Brushes.Gray, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap, Text = Strings.PosDragHint },
            },
        };
    }

    /// <summary>Lista desplegable de opciones con id interno y nombre para mostrar.</summary>
    static ComboBox Choice(string[] ids, string[] names, string current, Action<string> changed)
    {
        var box = new ComboBox { ItemsSource = names, SelectedIndex = Math.Max(0, Array.IndexOf(ids, current)) };
        box.SelectionChanged += (_, _) => changed(ids[box.SelectedIndex]);
        return box;
    }

    UIElement ModulesPage()
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = Strings.ModulesHint, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        // Orden: primero los activos en su orden, luego los inactivos.
        var order = s.Modules.Where(ModuleNames.ContainsKey).Concat(ModuleNames.Keys.Except(s.Modules)).ToList();
        for (var i = 0; i < order.Count; i++)
        {
            var id = order[i];
            var index = i;
            var check = Check(ModuleNames[id], s.Modules.Contains(id), on => Update(x => x with
            {
                Modules = on ? order.Where(m => m == id || x.Modules.Contains(m)).ToArray() : x.Modules.Where(m => m != id).ToArray(),
            }));
            var up = new Button { Content = "▲", Width = 28, Margin = new Thickness(4, 0, 0, 0), IsEnabled = index > 0, ToolTip = Strings.MoveUp };
            var down = new Button { Content = "▼", Width = 28, Margin = new Thickness(4, 0, 0, 0), IsEnabled = index < order.Count - 1, ToolTip = Strings.MoveDown };
            up.Click += (_, _) => Move(order, index, -1);
            down.Click += (_, _) => Move(order, index, +1);
            var row = new DockPanel { Children = { down, up, check } };
            DockPanel.SetDock(down, Dock.Right);
            DockPanel.SetDock(up, Dock.Right);
            panel.Children.Add(row);
        }

        var layouts = new (string Id, string Name)[]
        {
            ("auto", Strings.LayoutAutoLong),
            ("columns", Strings.LayoutColumnsLong),
            ("tabs", Strings.LayoutTabsLong),
        };
        var layout = new ComboBox
        {
            ItemsSource = layouts.Select(l => l.Name).ToList(),
            SelectedIndex = Math.Max(0, Array.FindIndex(layouts, l => l.Id == s.Layout)),
        };
        layout.SelectionChanged += (_, _) => Update(x => x with { Layout = layouts[layout.SelectedIndex].Id });
        panel.Children.Add(new Border { Height = 12 });
        panel.Children.Add(Row(Strings.Layout, layout));
        panel.Children.Add(Row(Strings.PomodoroWorkMin, Slider(5, 90, s.PomodoroWork, 5, "0", v => Update(x => x with { PomodoroWork = (int)v }))));
        panel.Children.Add(Row(Strings.PomodoroBreakMin, Slider(1, 30, s.PomodoroBreak, 1, "0", v => Update(x => x with { PomodoroBreak = (int)v }))));
        panel.Children.Add(Check(Strings.PomodoroAuto, s.PomodoroAuto, v => Update(x => x with { PomodoroAuto = v })));
        return panel;
    }

    void Move(List<string> order, int index, int delta)
    {
        (order[index], order[index + delta]) = (order[index + delta], order[index]);
        Update(x => x with { Modules = order.Where(x.Modules.Contains).ToArray() });
        Build();
    }

    UIElement BehaviorPage()
    {
        var hotkey = new TextBox { Text = s.Hotkey, VerticalContentAlignment = VerticalAlignment.Center };
        var hint = new TextBlock { Foreground = Brushes.Gray, Text = Strings.HotkeyHint, TextWrapping = TextWrapping.Wrap };
        hotkey.LostFocus += (_, _) =>
        {
            if (Win32.ParseHotkey(hotkey.Text) is null) { hint.Text = Strings.HotkeyInvalid; hint.Foreground = Brushes.Red; return; }
            Update(x => x with { Hotkey = hotkey.Text.Trim() });
            var ok = hotkeyRegistered();
            hint.Text = ok ? Strings.HotkeySaved : Strings.HotkeyBusy;
            hint.Foreground = ok ? Brushes.Gray : Brushes.Red;
        };
        var panel = new StackPanel
        {
            Children =
            {
                Check(Strings.OpenOnHover, s.OpenOnHover, v => Update(x => x with { OpenOnHover = v })),
                Row(Strings.Hotkey, hotkey),
                hint,
                Check(Strings.HideInFullscreen, s.HideInFullscreen, v => Update(x => x with { HideInFullscreen = v })),
                Check(Strings.StartWithWindows, Startup.IsEnabled(), v => { Startup.Set(v); Update(x => x with { StartWithWindows = v }); }),
                Check(Strings.PulseOnEvents, s.PulseOnEvents, v => Update(x => x with { PulseOnEvents = v })),
                new TextBlock { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 4), Text = Strings.MutedAppsTitle },
            },
        };
        if (s.MutedApps.Length == 0)
            panel.Children.Add(new TextBlock { Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Text = Strings.MutedAppsNone });
        foreach (var app in s.MutedApps)
        {
            var unmute = new Button { Content = Strings.Unmute, Padding = new Thickness(10, 1, 10, 1) };
            unmute.Click += (_, _) => { Update(x => x with { MutedApps = x.MutedApps.Where(a => a != app).ToArray() }); Build(); };
            DockPanel.SetDock(unmute, Dock.Right);
            panel.Children.Add(new DockPanel { Margin = new Thickness(0, 2, 0, 2), Children = { unmute, new TextBlock { Text = app, VerticalAlignment = VerticalAlignment.Center } } });
        }
        return panel;
    }

    UIElement WeatherPage()
    {
        var city = new TextBox { Text = s.City, VerticalContentAlignment = VerticalAlignment.Center };
        var status = new TextBlock { Margin = new Thickness(0, 6, 0, 6), TextWrapping = TextWrapping.Wrap, Text = string.IsNullOrEmpty(s.City) ? Strings.NoCitySet : string.Format(Strings.CurrentCity, s.City) };
        var search = new Button { Content = Strings.Search, Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(6, 0, 0, 0), IsDefault = false };
        search.Click += async (_, _) =>
        {
            search.IsEnabled = false;
            status.Foreground = Brushes.Gray;
            status.Text = Strings.Searching;
            (string Name, double Lat, double Lon)? found;
            try
            {
                found = string.IsNullOrWhiteSpace(city.Text) ? null : await weather.FindCityAsync(city.Text.Trim());
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                search.IsEnabled = true;
                status.Foreground = Brushes.Red;
                status.Text = Strings.NoConnection;
                return;
            }
            search.IsEnabled = true;
            if (found is null) { status.Foreground = Brushes.Red; status.Text = string.Format(Strings.CityKept, Strings.CityNotFound, s.City == "" ? Strings.NoCityName : s.City); return; }
            var (name, lat, lon) = found.Value;
            city.Text = name;
            status.Foreground = Brushes.Green;
            status.Text = string.Format(Strings.CurrentCity, name);
            Update(x => x with { City = name, Latitude = lat, Longitude = lon });
        };
        var cityRow = new DockPanel { Children = { search, city } };
        DockPanel.SetDock(search, Dock.Right);
        var c = new RadioButton { Content = "°C", IsChecked = !s.Fahrenheit, Margin = new Thickness(0, 0, 16, 0) };
        var f = new RadioButton { Content = "°F", IsChecked = s.Fahrenheit };
        c.Checked += (_, _) => Update(x => x with { Fahrenheit = false });
        f.Checked += (_, _) => Update(x => x with { Fahrenheit = true });
        return new StackPanel
        {
            Children =
            {
                Row(Strings.City, cityRow),
                status,
                Row(Strings.Units, new StackPanel { Orientation = Orientation.Horizontal, Children = { c, f } }),
                new TextBlock { Foreground = Brushes.Gray, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap, Text = Strings.WeatherSource },
            },
        };
    }

    UIElement CalendarPage()
    {
        var url = new PasswordBox { VerticalContentAlignment = VerticalAlignment.Center }; // no se muestra: es privada
        var connected = Secrets.Unprotect(s.CalendarSecret).Length > 0;
        var status = new TextBlock { Margin = new Thickness(0, 6, 0, 6), TextWrapping = TextWrapping.Wrap, Text = connected ? Strings.CalendarConnected : Strings.CalendarNone };
        var test = new Button { Content = Strings.CalendarSaveTest, Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(6, 0, 0, 0) };
        var remove = new Button { Content = Strings.CalendarRemove, Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(6, 0, 0, 0), IsEnabled = connected };
        void Show(string text, Brush color) { status.Text = text; status.Foreground = color; }

        test.Click += async (_, _) =>
        {
            if (CalendarFeed.NormalizeUrl(url.Password) is not { } address) { Show(Strings.CalendarBadUrl, Brushes.Red); return; }
            test.IsEnabled = false;
            Show(Strings.CalendarTesting, Brushes.Gray);
            try
            {
                var ics = await http.GetStringAsync(address);
                var count = (await Task.Run(() => CalendarFeed.Upcoming(ics, DateTime.Now, TimeSpan.FromDays(7), max: 500))).Count;
                // Se guarda solo si funcionó; y se activa el módulo para que se vea en la notch.
                Update(x => x with
                {
                    CalendarSecret = Secrets.Protect(address),
                    Modules = x.Modules.Contains("calendar") ? x.Modules : [.. x.Modules, "calendar"],
                });
                url.Clear();
                remove.IsEnabled = true;
                Show(string.Format(Strings.CalendarOkCount, count), Brushes.Green);
            }
            catch (HttpRequestException ex) when (ex.StatusCode is not null) { Show(Strings.CalendarRejected, Brushes.Red); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { Show(Strings.NoConnection, Brushes.Red); }
            catch (FormatException) { Show(Strings.CalendarNotIcs, Brushes.Red); }
            finally { test.IsEnabled = true; }
        };
        remove.Click += (_, _) =>
        {
            Update(x => x with { CalendarSecret = "" });
            remove.IsEnabled = false;
            Show(Strings.CalendarNone, Brushes.Gray);
        };

        var urlRow = new DockPanel { Children = { remove, test, url } };
        DockPanel.SetDock(remove, Dock.Right);
        DockPanel.SetDock(test, Dock.Right);
        return new StackPanel
        {
            Children =
            {
                new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10), Text = Strings.CalendarHelp },
                Row(Strings.CalendarUrl, urlRow),
                status,
                new TextBlock { Foreground = Brushes.Gray, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap, Text = Strings.CalendarPrivacy },
            },
        };
    }

    UIElement ThemesPage()
    {
        var status = new TextBlock { Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap };
        var export = new Button { Content = Strings.ExportTheme, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 8, 0) };
        var import = new Button { Content = Strings.ImportTheme, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 8, 0) };
        var reset = new Button { Content = Strings.ResetTheme, Padding = new Thickness(12, 4, 12, 4) };
        export.Click += (_, _) =>
        {
            var d = new SaveFileDialog { Filter = Strings.ThemeFileFilter, FileName = Strings.ThemeFileName, InitialDirectory = Paths.Themes };
            if (d.ShowDialog(this) != true) return;
            ThemeFile.Export(d.FileName, s.Theme);
            status.Foreground = Brushes.Green;
            status.Text = string.Format(Strings.ThemeSaved, d.FileName);
        };
        import.Click += (_, _) =>
        {
            var d = new OpenFileDialog { Filter = Strings.ThemeFileFilter, InitialDirectory = Paths.Themes };
            if (d.ShowDialog(this) != true) return;
            try
            {
                var t = ThemeFile.Import(d.FileName);
                _ = ColorConverter.ConvertFromString(t.Background); // valida colores antes de aplicar
                _ = ColorConverter.ConvertFromString(t.Accent);
                Update(x => x with { Theme = t });
                Build();
                status.Foreground = Brushes.Green;
                status.Text = string.Format(Strings.ThemeApplied, Path.GetFileName(d.FileName));
            }
            catch (Exception ex) when (ex is InvalidDataException or FormatException or IOException)
            {
                status.Foreground = Brushes.Red;
                status.Text = string.Format(Strings.ThemeNotChanged, Strings.InvalidTheme);
            }
        };
        reset.Click += (_, _) => { Update(x => x with { Theme = Theme.Default }); Build(); };
        var gallery = new WrapPanel { Margin = new Thickness(0, 6, 0, 16) };
        foreach (var p in ThemePreset.All)
            gallery.Children.Add(Ui.PresetCard(p, p.Matches(s.Theme), Brushes.Black, () => { Update(x => x with { Theme = p.Apply(x.Theme) }); Build(); }));
        return new StackPanel
        {
            Children =
            {
                new TextBlock { FontWeight = FontWeights.SemiBold, Text = Strings.Gallery },
                gallery,
                new TextBlock { TextWrapping = TextWrapping.Wrap, Text = Strings.ThemesHint },
                new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0), Children = { export, import, reset } },
                status,
            },
        };
    }
}
