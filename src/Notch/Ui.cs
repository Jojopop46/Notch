using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Notch;

/// <summary>Atajos para construir la interfaz de los módulos en código.</summary>
static class Ui
{
    public static readonly Brush Dim = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255));

    public static TextBlock Text(string text = "", double size = 13, FontWeight? weight = null, Brush? color = null) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight ?? FontWeights.Normal,
        Foreground = color ?? Brushes.White,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    public static TextBlock Header(string text) => Text(text, 11, FontWeights.SemiBold, Dim);

    /// <summary>Muestra de un tema predefinido: mini notch con su fondo y su acento. Se usa en Ajustes y en los ajustes rápidos.</summary>
    public static FrameworkElement PresetCard(Notch.Core.ThemePreset p, bool selected, Brush labelColor, Action onClick)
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
            Children = { preview, new TextBlock { Text = p.Name, FontSize = 11, Foreground = labelColor, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0), FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal } },
        };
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
}
