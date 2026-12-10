using System.Globalization;

namespace LifeOS.App.Services
{
    /// <summary>
    /// The app's colours for places that cannot use the app's style sheets (phone widgets).
    /// The numbers are the ones in css/system.css (dark) and css/native.css (light), and a chosen app colour is applied as in js/app-color.js.
    /// Colours are 0xAARRGGBB.
    /// </summary>
    public record WidgetPalette(int Surface, int Surface2, int Border, int Text, int Text2, int Primary, int OnPrimary, int Warn)
    {
        /// <param name="hex">"#rrggbb", or "" for the default green (a bright lime in the dark theme).</param>
        public static WidgetPalette For(bool dark, string? hex)
        {
            double h = dark ? 206 : 145, k = 1;
            int primary = dark ? Argb(0x9D, 0xEE, 0x4F) : Argb(0x0E, 0x7A, 0x43);
            int onPrimary = dark ? Argb(0x0B, 0x16, 0x02) : Argb(0xFF, 0xFF, 0xFF);

            if (TryParse(hex, out var r, out var g, out var b))
            {
                var (ch, cs, cl) = ToHsl(r, g, b);
                h = ch;
                k = Math.Min(1, cs / 50.0);
                double l;
                if (dark)
                {
                    // Light enough to read on the dark cards.
                    double card = Brightness(h, Math.Round(20 * k), 9);
                    l = Math.Max(55, Math.Min(cl, 72));
                    while (l < 92 && Contrast(Brightness(h, cs, l), card) < 5) l++;
                    bool darkText = Contrast(Brightness(h, cs, l), Brightness(h, Math.Round(60 * k), 7)) >= 4.5;
                    onPrimary = darkText ? Hsl(h, Math.Round(60 * k), 7) : Argb(0xFF, 0xFF, 0xFF);
                }
                else
                {
                    // Dark enough for white text on buttons and for links on white.
                    l = Math.Min(cl, 45);
                    while (l > 12 && Contrast(Brightness(h, cs, l), 1) < 5.2) l--;
                    onPrimary = Argb(0xFF, 0xFF, 0xFF);
                }
                primary = Hsl(h, cs, l);
            }

            return dark
                ? new WidgetPalette(Hsl(h, 24 * k, 8.2), Hsl(h, 23 * k, 11.8), Hsl(h, 21 * k, 20),
                    Hsl(h, 20 * k, 95), Hsl(h, 13 * k, 63), primary, onPrimary, Argb(0xFF, 0xC2, 0x47))
                : new WidgetPalette(Hsl(h, 0, 100), Hsl(h, 15.4 * k, 94.9), Hsl(h, 10.8 * k, 61.8),
                    Hsl(h, 27.3 * k, 8.6), Hsl(h, 10.3 * k, 36.3), primary, onPrimary, Argb(0x8A, 0x3B, 0x0A));
        }

        private static int Argb(int r, int g, int b) => unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;

        private static bool TryParse(string? hex, out int r, out int g, out int b)
        {
            r = g = b = 0;
            if (hex is not { Length: 7 } || hex[0] != '#' || !int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
            r = (v >> 16) & 255; g = (v >> 8) & 255; b = v & 255;
            return true;
        }

        private static (double H, double S, double L) ToHsl(int red, int green, int blue)
        {
            double r = red / 255.0, g = green / 255.0, b = blue / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, d = max - min, h = 0, s = 0;
            if (d > 0)
            {
                s = d / (1 - Math.Abs(2 * l - 1));
                h = max == r ? ((g - b) / d) % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
                h = (h * 60 + 360) % 360;
            }
            return (Math.Round(h), Math.Round(s * 100), Math.Round(l * 100));
        }

        private static double Channel(double h, double s, double l, int n)
        {
            double k = (n + h / 30) % 12;
            return l - s * Math.Min(l, 1 - l) * Math.Max(-1, Math.Min(k - 3, Math.Min(9 - k, 1)));
        }

        private static int Hsl(double h, double s, double l)
        {
            s /= 100; l /= 100;
            int Part(int n) => (int)Math.Round(Math.Clamp(Channel(h, s, l, n), 0, 1) * 255);
            return Argb(Part(0), Part(8), Part(4));
        }

        // Relative brightness (WCAG) of an hsl colour, for the contrast checks.
        private static double Brightness(double h, double s, double l)
        {
            s /= 100; l /= 100;
            double Part(int n)
            {
                double c = Channel(h, s, l, n);
                return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Part(0) + 0.7152 * Part(8) + 0.0722 * Part(4);
        }

        private static double Contrast(double a, double b) => (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }
}
