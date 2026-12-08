using System.Windows;
using System.Windows.Controls;
using Notch.Core;

namespace Notch;

/// <summary>Ajustes rápidos dentro de la notch: tema, módulos y distribución. Lo demás, en la ventana de Ajustes.</summary>
sealed class QuickSettings : StackPanel
{
    public QuickSettings(AppSettings s, IEnumerable<INotchModule> modules, Action<Func<AppSettings, AppSettings>> change, Action openFull)
    {
        var more = new Button { Style = (Style)Application.Current.Resources["TabButton"], Content = Ui.Text("Todos los ajustes…", 11), Margin = new Thickness(0) };
        more.Click += (_, _) => openFull();
        DockPanel.SetDock(more, Dock.Right);
        Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 6), Children = { more, Ui.Header("AJUSTES RÁPIDOS") } });

        Children.Add(Label("Tema"));
        var themes = new WrapPanel();
        foreach (var p in ThemePreset.All)
            themes.Children.Add(Ui.PresetCard(p, p.Matches(s.Theme), Ui.Dim, () => change(x => x with { Theme = p.Apply(x.Theme) })));
        Children.Add(themes);

        Children.Add(Label("Módulos"));
        var chips = new WrapPanel();
        foreach (var m in modules)
        {
            var on = s.Modules.Contains(m.Id);
            chips.Children.Add(Chip(m.Title, on, () => change(x => x with
            {
                // Al activar uno se añade al final; nunca se quedan todos apagados.
                Modules = on ? (x.Modules.Length > 1 ? x.Modules.Where(id => id != m.Id).ToArray() : x.Modules) : [.. x.Modules, m.Id],
            })));
        }
        Children.Add(chips);

        Children.Add(Label("Distribución"));
        var layouts = new WrapPanel();
        foreach (var (id, name) in new[] { ("auto", "Automática"), ("columns", "Columnas"), ("tabs", "Pestañas") })
            layouts.Children.Add(Chip(name, s.Layout == id, () => change(x => x with { Layout = id })));
        Children.Add(layouts);
    }

    static TextBlock Label(string text)
    {
        var t = Ui.Text(text, 11, color: Ui.Dim);
        t.Margin = new Thickness(0, 4, 0, 4);
        return t;
    }

    static Button Chip(string text, bool selected, Action onClick)
    {
        var b = new Button
        {
            Style = (Style)Application.Current.Resources["TabButton"],
            Tag = selected ? "selected" : null,
            Content = Ui.Text(text, 11),
            Margin = new Thickness(0, 0, 6, 4),
        };
        System.Windows.Automation.AutomationProperties.SetName(b, text);
        b.Click += (_, _) => onClick();
        return b;
    }
}
