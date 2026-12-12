// Icon drawing + .ico reading. Draw() matches New-IconPng in Add-ClaudeAccount.ps1,
// so the preview in the exe looks like the icon the script will save.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;

class Swatch
{
    public readonly Color Top, Bottom;
    public readonly string Accent;
    public Swatch(string top, string bottom, string accent)
    {
        Top = ColorTranslator.FromHtml(top); Bottom = ColorTranslator.FromHtml(bottom); Accent = accent;
    }
}

static class IconArt
{
    // Same palette (and order) as Add-ClaudeAccount.ps1: [icon top, icon bottom, console accent]
    public static readonly Swatch[] Palette = {
        new Swatch("#4A8DFF", "#1F5FD6", "Cyan"),      // blue
        new Swatch("#F08A5D", "#C8553D", "Yellow"),    // orange
        new Swatch("#3CC47C", "#1E8F55", "Green"),     // green
        new Swatch("#B06CF0", "#7B3FC4", "Magenta"),   // purple
        new Swatch("#F25C7A", "#C2304F", "Red"),       // pink/red
        new Swatch("#2BC0C9", "#168C94", "DarkCyan")   // teal
    };

    public static readonly string[] Accents = {
        "Cyan", "Yellow", "Green", "Magenta", "Red", "Blue", "White", "DarkCyan", "DarkYellow", "DarkGreen", "DarkMagenta" };

    public static bool IsAccent(string s)
    {
        return s != null && Array.Exists(Accents, a => a.Equals(s, StringComparison.OrdinalIgnoreCase));
    }

    // The script picks a default colour from the sum of the name's characters.
    public static int DefaultSwatch(string lowerName)
    {
        int sum = 0;
        foreach (char c in lowerName) sum += c;
        return sum % Palette.Length;
    }

    static int Distance(Color a, Color b)
    {
        return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
    }

    public static int NearestSwatch(Color bottom)
    {
        int best = 0;
        for (int i = 1; i < Palette.Length; i++)
            if (Distance(bottom, Palette[i].Bottom) < Distance(bottom, Palette[best].Bottom)) best = i;
        return best;
    }

    // Index of the palette swatch these colours came from, or -1.
    public static int MatchSwatch(Color top, Color bottom, int tolerance)
    {
        for (int i = 0; i < Palette.Length; i++)
            if (Distance(top, Palette[i].Top) <= tolerance && Distance(bottom, Palette[i].Bottom) <= tolerance) return i;
        return -1;
    }

    public static Color Lighter(Color c)
    {
        return Color.FromArgb(Math.Min(255, c.R + 40), Math.Min(255, c.G + 40), Math.Min(255, c.B + 40));
    }

    public static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

    public static bool TryParse(string hex, out Color c)
    {
        c = Color.Empty;
        if (string.IsNullOrEmpty(hex)) return false;
        try { c = ColorTranslator.FromHtml(hex); return true; } catch { return false; }
    }

    // Rounded square with a vertical gradient and a white letter.
    public static Bitmap Draw(int s, string letter, Color top, Color bottom)
    {
        var bmp = new Bitmap(s, s);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            int r = (int)Math.Round(s * 0.22), d = Math.Max(2, r * 2), w = s - 1;
            using (var path = new GraphicsPath())
            {
                path.AddArc(0, 0, d, d, 180, 90); path.AddArc(w - d, 0, d, d, 270, 90);
                path.AddArc(w - d, w - d, d, d, 0, 90); path.AddArc(0, w - d, d, d, 90, 90); path.CloseFigure();
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, s, s), top, bottom, 90f))
                    g.FillPath(brush, path);
            }
            if (!string.IsNullOrEmpty(letter))
            {
                using (var font = new Font("Segoe UI", (float)(s * 0.62), FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(letter, font, Brushes.White, new RectangleF(0, (float)(s * 0.02), s, s), fmt);
            }
        }
        return bmp;
    }

    // Reads one size from an .ico file (PNG or classic frames) without keeping the file open.
    public static Bitmap LoadIco(string path, int want)
    {
        try
        {
            byte[] data = File.ReadAllBytes(path);
            int count = BitConverter.ToUInt16(data, 4);
            int best = -1, bestSize = 0;
            for (int i = 0; i < count; i++)
            {
                int w = data[6 + 16 * i]; if (w == 0) w = 256;
                bool better = best < 0
                    || (bestSize < want && w > bestSize)            // still too small: take a bigger one
                    || (w >= want && w < bestSize);                 // big enough: take the closest
                if (better) { best = i; bestSize = w; }
            }
            if (best < 0) return null;
            int len = BitConverter.ToInt32(data, 6 + 16 * best + 8);
            int pos = BitConverter.ToInt32(data, 6 + 16 * best + 12);
            Bitmap img;
            if (len > 8 && data[pos] == 0x89 && data[pos + 1] == (byte)'P' && data[pos + 2] == (byte)'N' && data[pos + 3] == (byte)'G')
            {
                using (var ms = new MemoryStream(data, pos, len))
                using (var raw = Image.FromStream(ms)) img = new Bitmap(raw);
            }
            else
            {
                using (var ms = new MemoryStream(data))
                using (var ic = new Icon(ms, want, want)) img = ic.ToBitmap();
            }
            if (img.Width == want && img.Height == want) return img;
            var scaled = new Bitmap(want, want);
            using (var g = Graphics.FromImage(scaled))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(img, 0, 0, want, want);
            }
            img.Dispose();
            return scaled;
        }
        catch { return null; }
    }

    // Reads the gradient colours back out of a kit icon: first and last solid pixel of the middle column
    // (older icons have a transparent margin, so don't assume the shape touches the edge).
    public static bool TrySample(string icoPath, out Color top, out Color bottom)
    {
        top = bottom = Color.Empty;
        using (var bmp = LoadIco(icoPath, 256))
        {
            if (bmp == null) return false;
            int x = bmp.Width / 2, y1 = 0, y2 = bmp.Height - 1;
            while (y1 < y2 && bmp.GetPixel(x, y1).A < 250) y1++;
            while (y2 > y1 && bmp.GetPixel(x, y2).A < 250) y2--;
            if (y2 - y1 < bmp.Height / 2) return false;
            Color t = bmp.GetPixel(x, Math.Min(y1 + 3, y2)), b = bmp.GetPixel(x, Math.Max(y2 - 3, y1));
            top = Color.FromArgb(t.R, t.G, t.B); bottom = Color.FromArgb(b.R, b.G, b.B);
            return true;
        }
    }
}
