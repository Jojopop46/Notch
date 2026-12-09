using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Notch;

/// <summary>Atajos para construir la interfaz de los módulos en código.</summary>
static class Ui
{
    /// <summary>Crea los pinceles del color de texto del tema en los recursos de la notch. Los elementos los
    /// toman por nombre (SetResourceReference/DynamicResource): WPF congela los pinceles compartidos y no se podrían recolorear.</summary>
    public static void SetForeground(ResourceDictionary r, Color c)
    {
        static SolidColorBrush B(Color c, byte a) => new(Color.FromArgb(a, c.R, c.G, c.B));
        (r["Fg"], r["Dim"], r["Faint"], r["Soft"], r["Strong"]) = (B(c, 255), B(c, 170), B(c, 26), B(c, 51), B(c, 85));
    }

    /// <summary>Pinta la propiedad con un pincel del tema ("Fg", "Dim", "Faint", "Soft"); se actualiza solo al cambiar de tema.</summary>
    public static T Themed<T>(this T e, DependencyProperty p, string key) where T : FrameworkElement { e.SetResourceReference(p, key); return e; }

    /// <summary>Sin color, el texto hereda el del tema; dim: true usa la versión atenuada.</summary>
    public static TextBlock Text(string text = "", double size = 13, FontWeight? weight = null, Brush? color = null, bool dim = false)
    {
        var t = new TextBlock { Text = text, FontSize = size, FontWeight = weight ?? FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis };
        if (color is not null) t.Foreground = color;
        else if (dim) t.Themed(TextBlock.ForegroundProperty, "Dim");
        return t;
    }

    public static TextBlock Header(string text) => Text(text, 11, FontWeights.SemiBold, dim: true);

    /// <summary>Muestra de un tema predefinido: mini notch con su fondo y su acento. Se usa en Ajustes y en los ajustes rápidos.</summary>
    public static FrameworkElement PresetCard(Notch.Core.ThemePreset p, bool selected, Brush? labelColor, Action onClick)
    {
        static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        var preview = new Border
        {
            Width = 64, Height = 22,
            CornerRadius = new CornerRadius(0, 0, 9, 9),
            Background = new SolidColorBrush(C(p.Background)) { Opacity = p.Opacity },
            BorderBrush = selected ? new SolidColorBrush(C(p.Accent)) : new SolidColorBrush(Color.FromArgb(60, 128, 128, 128)),
            BorderThickness = new Thickness(selected ? 2 : 1),
            Child = new Border { Width = 18, Height = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(C(p.Accent)) },
        };
        var card = new StackPanel
        {
            Margin = new Thickness(0, 0, 10, 8),
            Cursor = System.Windows.Input.Cursors.Hand,
            Background = Brushes.Transparent, // para que todo el recuadro reciba el clic
            ToolTip = p.Name,
        };
        var label = Text(p.Name, 11, selected ? FontWeights.SemiBold : null, labelColor, dim: labelColor is null);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.Margin = new Thickness(0, 3, 0, 0);
        card.Children.Add(preview);
        card.Children.Add(label);
        System.Windows.Automation.AutomationProperties.SetName(card, p.Name);
        card.MouseLeftButtonUp += (_, _) => onClick();
        return card;
    }

    public static Button IconButton(string glyph, string tooltip, Action onClick)
    {
        var b = new Button
        {
            Content = glyph,
            ToolTip = tooltip,
            Style = (Style)Application.Current.Resources["IconButton"],
        };
        System.Windows.Automation.AutomationProperties.SetName(b, tooltip);
        b.Click += (_, _) => onClick();
        return b;
    }

    // Plantilla sin el cromado azul de Windows para los elementos de la lista.
    public static readonly ControlTemplate FlatTemplate = BuildFlatTemplate();
    static ControlTemplate BuildFlatTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }

    /// <summary>Elemento de lista plano con el fondo suave del tema.</summary>
    public static Button ListItem(object content, Action onClick)
    {
        var b = new Button
        {
            BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 4),
            Cursor = System.Windows.Input.Cursors.Hand, Content = content, Template = FlatTemplate,
        };
        b.Themed(Control.BackgroundProperty, "Faint").Themed(Control.ForegroundProperty, "Fg");
        b.Click += (_, _) => onClick();
        return b;
    }
}
