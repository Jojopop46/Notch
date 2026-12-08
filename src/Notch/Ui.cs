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
