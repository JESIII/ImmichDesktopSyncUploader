using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ImmichUploader;

/// <summary>Warm-paper palette and typography derived from the reference desktop app.</summary>
internal static class UiPalette
{
    public static readonly Color Canvas = Color.FromArgb(230, 227, 219);
    public static readonly Color Surface = Color.FromArgb(241, 239, 232);
    public static readonly Color Card = Color.FromArgb(247, 245, 239);
    public static readonly Color CardHover = Color.FromArgb(251, 250, 245);
    public static readonly Color Inset = Color.FromArgb(236, 233, 225);
    public static readonly Color Border = Color.FromArgb(218, 214, 204);
    public static readonly Color BorderSoft = Color.FromArgb(229, 225, 216);
    public static readonly Color Ink = Color.FromArgb(30, 29, 26);
    public static readonly Color InkSoft = Color.FromArgb(74, 71, 64);
    public static readonly Color Muted = Color.FromArgb(136, 132, 122);
    public static readonly Color Accent = Color.FromArgb(226, 92, 59);
    public static readonly Color AccentHover = Color.FromArgb(208, 78, 47);
    public static readonly Color AccentSoft = Color.FromArgb(246, 228, 220);
    public static readonly Color Good = Color.FromArgb(43, 124, 87);
    public static readonly Color GoodBg = Color.FromArgb(221, 237, 226);
    public static readonly Color Warn = Color.FromArgb(147, 99, 27);
    public static readonly Color WarnBg = Color.FromArgb(243, 232, 211);
    public static readonly Color Bad = Color.FromArgb(179, 63, 49);
    public static readonly Color BadBg = Color.FromArgb(245, 222, 218);
    public static readonly Color Dark = Color.FromArgb(28, 27, 24);
    public static readonly Color DarkHover = Color.FromArgb(48, 45, 40);
    public static readonly Color OnDark = Color.FromArgb(248, 246, 240);
    public static readonly Color SwitchOff = Color.FromArgb(212, 207, 197);
}

internal static class UiFonts
{
    private static readonly HashSet<string> Installed = LoadInstalled();

    private static HashSet<string> LoadInstalled()
    {
        try
        {
            using var collection = new InstalledFontCollection();
            return new HashSet<string>(collection.Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static string Pick(string preferred, string fallback)
    {
        if (Installed.Contains(preferred)) return preferred;
        return Installed.Contains(fallback) ? fallback : "Segoe UI";
    }

    public static Font Display(float size, bool semibold = true)
    {
        var family = semibold
            ? Pick("Segoe UI Variable Display Semibold", "Segoe UI Semibold")
            : Pick("Segoe UI Variable Display", "Segoe UI");
        return new Font(family, size, semibold && !family.Contains("Semibold", StringComparison.OrdinalIgnoreCase) ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
    }

    public static Font Text(float size, bool semibold = false)
    {
        var family = semibold
            ? Pick("Segoe UI Variable Text Semibold", "Segoe UI Semibold")
            : Pick("Segoe UI Variable Text", "Segoe UI");
        return new Font(family, size, semibold && !family.Contains("Semibold", StringComparison.OrdinalIgnoreCase) ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
    }

    public static Font Mono(float size, bool semibold = false)
    {
        var family = semibold
            ? Pick("Cascadia Mono SemiBold", "Consolas")
            : Pick("Cascadia Mono", "Consolas");
        return new Font(family, size, semibold && !family.Contains("SemiBold", StringComparison.OrdinalIgnoreCase) ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
    }
}

internal static class UiDraw
{
    public static float Scale(Control control) => control.DeviceDpi / 96f;

    /// <summary>System DPI factor that works before any window handle exists.</summary>
    public static float SystemDpiScale()
    {
        try
        {
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            return g.DpiX / 96f;
        }
        catch
        {
            return 1f;
        }
    }

    public static GraphicsPath RoundRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
        if (r <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }
        var d = r * 2f;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRound(Graphics g, RectangleF rect, float radius, Color color)
    {
        using var path = RoundRect(rect, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void DrawRound(Graphics g, RectangleF rect, float radius, Color fill, Color border, float borderWidth = 1f)
    {
        using var path = RoundRect(rect, radius);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (border.A > 0)
        {
            using var pen = new Pen(border, borderWidth);
            g.DrawPath(pen, path);
        }
    }

    /// <summary>Uppercase labels drawn with letter spacing, like the reference's metric captions.</summary>
    public static float DrawTracked(Graphics g, string text, Font font, Color color, float x, float y, float tracking)
    {
        var format = StringFormat.GenericTypographic;
        format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
        using var brush = new SolidBrush(color);
        var cursor = x;
        foreach (var ch in text.ToUpperInvariant())
        {
            var s = ch.ToString();
            g.DrawString(s, font, brush, cursor, y, format);
            cursor += g.MeasureString(s, font, 1000, format).Width + tracking;
        }
        return cursor - x;
    }

    public static float MeasureTracked(Graphics g, string text, Font font, float tracking)
    {
        var format = StringFormat.GenericTypographic;
        var width = 0f;
        foreach (var ch in text.ToUpperInvariant())
            width += g.MeasureString(ch.ToString(), font, 1000, format).Width + tracking;
        return Math.Max(0f, width - tracking);
    }

    /// <summary>Draw one line clipped with an ellipsis inside a width.</summary>
    public static void DrawEllipsis(Graphics g, string text, Font font, Color color, Rectangle bounds, TextFormatFlags flags = TextFormatFlags.Left)
    {
        TextRenderer.DrawText(g, text, font, bounds, color,
            flags | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
    }

    public static void DrawIcon(Graphics g, IconKind kind, RectangleF r, Color color, float stroke)
    {
        using var pen = new Pen(color, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        float cx = r.X + r.Width / 2f;
        float cy = r.Y + r.Height / 2f;
        float w = r.Width;
        float h = r.Height;

        switch (kind)
        {
            case IconKind.Home:
            {
                using var path = new GraphicsPath();
                path.AddLines(new[]
                {
                    new PointF(cx, r.Y + h * 0.12f),
                    new PointF(r.X + w * 0.12f, cy - h * 0.02f),
                    new PointF(r.X + w * 0.24f, cy - h * 0.02f),
                    new PointF(r.X + w * 0.24f, r.Y + h * 0.84f),
                    new PointF(r.X + w * 0.76f, r.Y + h * 0.84f),
                    new PointF(r.X + w * 0.76f, cy - h * 0.02f),
                    new PointF(r.X + w * 0.88f, cy - h * 0.02f),
                    new PointF(cx, r.Y + h * 0.12f)
                });
                g.DrawPath(pen, path);
                break;
            }
            case IconKind.Activity:
            {
                g.DrawEllipse(pen, r.X + w * 0.12f, r.Y + h * 0.12f, w * 0.76f, h * 0.76f);
                g.DrawLines(pen, new[]
                {
                    new PointF(cx, r.Y + h * 0.28f),
                    new PointF(cx, cy),
                    new PointF(r.X + w * 0.68f, cy + h * 0.12f)
                });
                break;
            }
            case IconKind.Server:
            {
                g.DrawRoundedRect(pen, new RectangleF(r.X + w * 0.1f, r.Y + h * 0.14f, w * 0.8f, h * 0.28f), h * 0.08f);
                g.DrawRoundedRect(pen, new RectangleF(r.X + w * 0.1f, r.Y + h * 0.58f, w * 0.8f, h * 0.28f), h * 0.08f);
                using var dot = new SolidBrush(color);
                g.FillEllipse(dot, r.X + w * 0.24f, r.Y + h * 0.24f, w * 0.09f, h * 0.09f);
                g.FillEllipse(dot, r.X + w * 0.24f, r.Y + h * 0.68f, w * 0.09f, h * 0.09f);
                break;
            }
            case IconKind.Folder:
            {
                using var path = new GraphicsPath();
                path.AddLines(new[]
                {
                    new PointF(r.X + w * 0.1f, r.Y + h * 0.28f),
                    new PointF(r.X + w * 0.4f, r.Y + h * 0.28f),
                    new PointF(r.X + w * 0.48f, r.Y + h * 0.38f),
                    new PointF(r.X + w * 0.9f, r.Y + h * 0.38f),
                    new PointF(r.X + w * 0.9f, r.Y + h * 0.8f),
                    new PointF(r.X + w * 0.1f, r.Y + h * 0.8f)
                });
                path.CloseFigure();
                g.DrawPath(pen, path);
                break;
            }
            case IconKind.Sliders:
            {
                for (int i = 0; i < 3; i++)
                {
                    float y = r.Y + h * (0.24f + i * 0.26f);
                    g.DrawLine(pen, r.X + w * 0.12f, y, r.X + w * 0.88f, y);
                }
                using var dot = new SolidBrush(UiPalette.Card);
                g.FillEllipse(dot, cx - w * 0.13f, r.Y + h * 0.15f, w * 0.18f, h * 0.18f);
                g.DrawEllipse(pen, cx - w * 0.13f, r.Y + h * 0.15f, w * 0.18f, h * 0.18f);
                g.FillEllipse(dot, r.X + w * 0.14f, r.Y + h * 0.41f, w * 0.18f, h * 0.18f);
                g.DrawEllipse(pen, r.X + w * 0.14f, r.Y + h * 0.41f, w * 0.18f, h * 0.18f);
                g.FillEllipse(dot, r.X + w * 0.52f, r.Y + h * 0.67f, w * 0.18f, h * 0.18f);
                g.DrawEllipse(pen, r.X + w * 0.52f, r.Y + h * 0.67f, w * 0.18f, h * 0.18f);
                break;
            }
            case IconKind.Calendar:
            {
                g.DrawRoundedRect(pen, new RectangleF(r.X + w * 0.12f, r.Y + h * 0.2f, w * 0.76f, h * 0.68f), h * 0.1f);
                g.DrawLine(pen, r.X + w * 0.12f, r.Y + h * 0.4f, r.X + w * 0.88f, r.Y + h * 0.4f);
                g.DrawLine(pen, r.X + w * 0.34f, r.Y + h * 0.1f, r.X + w * 0.34f, r.Y + h * 0.28f);
                g.DrawLine(pen, r.X + w * 0.66f, r.Y + h * 0.1f, r.X + w * 0.66f, r.Y + h * 0.28f);
                break;
            }
            case IconKind.Startup:
            {
                g.DrawArc(pen, r.X + w * 0.14f, r.Y + h * 0.14f, w * 0.72f, h * 0.72f, -55, 290);
                g.DrawLine(pen, cx, r.Y + h * 0.12f, cx, r.Y + h * 0.5f);
                break;
            }
            case IconKind.Logs:
            {
                g.DrawRoundedRect(pen, new RectangleF(r.X + w * 0.2f, r.Y + h * 0.1f, w * 0.6f, h * 0.8f), h * 0.08f);
                g.DrawLine(pen, r.X + w * 0.34f, r.Y + h * 0.32f, r.X + w * 0.66f, r.Y + h * 0.32f);
                g.DrawLine(pen, r.X + w * 0.34f, r.Y + h * 0.5f, r.X + w * 0.66f, r.Y + h * 0.5f);
                g.DrawLine(pen, r.X + w * 0.34f, r.Y + h * 0.68f, r.X + w * 0.56f, r.Y + h * 0.68f);
                break;
            }
            case IconKind.Quit:
            {
                g.DrawLine(pen, r.X + w * 0.16f, r.Y + h * 0.16f, r.X + w * 0.84f, r.Y + h * 0.84f);
                g.DrawLine(pen, r.X + w * 0.84f, r.Y + h * 0.16f, r.X + w * 0.16f, r.Y + h * 0.84f);
                break;
            }
        }
    }

    public static void DrawRoundedRect(this Graphics g, Pen pen, RectangleF rect, float radius)
    {
        using var path = RoundRect(rect, radius);
        g.DrawPath(pen, path);
    }
}

public enum IconKind
{
    Home,
    Activity,
    Server,
    Folder,
    Sliders,
    Calendar,
    Startup,
    Logs,
    Quit
}
