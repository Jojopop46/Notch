namespace Notch.Core;

/// <summary>Color dominante y vivo de una carátula, para teñir la barra de la música.</summary>
public static class ArtColor
{
    /// <summary>Recibe píxeles BGRA; null si la imagen es gris, blanca o negra (se usa el acento del tema).</summary>
    public static (byte R, byte G, byte B)? Pick(ReadOnlySpan<byte> bgra)
    {
        const int Buckets = 12; // por tono, de 30° en 30°
        var weight = new double[Buckets];
        var sum = new double[Buckets, 3];
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            double b = bgra[i] / 255.0, g = bgra[i + 1] / 255.0, r = bgra[i + 2] / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            var sat = max == 0 ? 0 : (max - min) / max;
            if (max < 0.15 || sat < 0.25) continue; // casi negro o casi gris: no cuenta
            var w = sat * max;
            var k = (int)(Hue(r, g, b, max, min) / 360 * Buckets) % Buckets;
            weight[k] += w;
            sum[k, 0] += r * w; sum[k, 1] += g * w; sum[k, 2] += b * w;
        }
        var best = Array.IndexOf(weight, weight.Max());
        if (weight[best] == 0) return null;
        double R = sum[best, 0] / weight[best], G = sum[best, 1] / weight[best], B = sum[best, 2] / weight[best];
        var scale = 0.85 / Math.Max(R, Math.Max(G, B)); // que se vea sobre fondo oscuro
        if (scale < 1) scale = 1;
        return (To(R * scale), To(G * scale), To(B * scale));
    }

    static byte To(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);

    static double Hue(double r, double g, double b, double max, double min)
    {
        var d = max - min;
        if (d == 0) return 0;
        var h = max == r ? (g - b) / d % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return (h * 60 + 360) % 360;
    }
}
