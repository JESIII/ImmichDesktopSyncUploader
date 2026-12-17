using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ImmichUploader;

/// <summary>Rounded card container with a warm fill and hairline border.</summary>
public class CardPanel : Panel
{
    private Color _fill = UiPalette.Card;
    private Color _border = UiPalette.Border;
    private int _radius = 16;

    public CardPanel()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = UiPalette.Card;
        Padding = new Padding(20, 18, 20, 18);
    }

    public Color FillColor
    {
        get => _fill;
        set { _fill = value; BackColor = value; Invalidate(); }
    }

    public Color BorderColor
    {
        get => _border;
        set { _border = value; Invalidate(); }
    }

    public int Radius
    {
        get => _radius;
        set { _radius = value; Invalidate(); }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? UiPalette.Surface);
        var sf = UiDraw.Scale(this);
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1f), Math.Max(0, Height - 1f));
        UiDraw.DrawRound(g, rect, _radius * sf, _fill, _border, Math.Max(1f, sf));
    }
}

public enum ButtonKind
{
    Primary,
    Secondary,
    Ghost,
    Accent
}

/// <summary>Pill-shaped button with flat, intentional states.</summary>
public sealed class ThemedButton : Button
{
    private ButtonKind _kind = ButtonKind.Secondary;
    private bool _hover;
    private bool _down;

    public ThemedButton()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Height = 36;
        Width = 96;
        Font = UiFonts.Text(9.5f, semibold: true);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public ButtonKind Kind
    {
        get => _kind;
        set { _kind = value; Invalidate(); }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? UiPalette.Surface);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? UiPalette.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var sf = UiDraw.Scale(this);
        var rect = new Rectangle(0, 0, Width, Height);

        Color fill, border, text;
        switch (_kind)
        {
            case ButtonKind.Primary:
                fill = _down ? UiPalette.Dark : _hover ? UiPalette.DarkHover : UiPalette.Ink;
                border = Color.Transparent;
                text = UiPalette.OnDark;
                break;
            case ButtonKind.Accent:
                fill = _down ? UiPalette.AccentHover : _hover ? UiPalette.AccentHover : UiPalette.Accent;
                border = Color.Transparent;
                text = Color.White;
                break;
            case ButtonKind.Ghost:
                fill = _hover ? UiPalette.Inset : Color.Transparent;
                border = Color.Transparent;
                text = Enabled ? (_hover ? UiPalette.Ink : UiPalette.InkSoft) : UiPalette.Muted;
                break;
            default:
                fill = _down ? UiPalette.Inset : _hover ? UiPalette.CardHover : UiPalette.Card;
                border = UiPalette.Border;
                text = Enabled ? UiPalette.Ink : UiPalette.Muted;
                break;
        }

        if (!Enabled)
        {
            if (_kind == ButtonKind.Primary || _kind == ButtonKind.Accent)
            {
                fill = UiPalette.Inset;
                text = UiPalette.Muted;
            }
            else if (_kind == ButtonKind.Ghost)
            {
                text = UiPalette.Muted;
            }
        }

        if (fill != Color.Transparent || border != Color.Transparent)
        {
            var drawFill = fill == Color.Transparent ? (Parent?.BackColor ?? UiPalette.Surface) : fill;
            var drawBorder = border == Color.Transparent ? Color.FromArgb(0, 0, 0, 0) : border;
            UiDraw.DrawRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Height / 2f, drawFill, drawBorder, Math.Max(1f, sf));
        }

        var textRect = new Rectangle(4, 0, Math.Max(0, Width - 8), Height);
        TextRenderer.DrawText(g, Text, Font, textRect, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        if (Focused && ShowFocusCues)
        {
            var focusRect = new Rectangle(3, 3, Math.Max(0, Width - 7), Math.Max(0, Height - 7));
            using var path = UiDraw.RoundRect(focusRect, Math.Max(2f, Height / 2f - 2f));
            using var pen = new Pen(Color.FromArgb(130, UiPalette.Accent), 1f) { DashStyle = DashStyle.Dot };
            g.DrawPath(pen, path);
        }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
}

/// <summary>CheckBox drawn as a small toggle switch plus label.</summary>
public sealed class SwitchCheck : CheckBox
{
    private readonly Font _font = UiFonts.Text(9.5f);

    public SwitchCheck()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        AutoSize = false;
        Height = 28;
        BackColor = UiPalette.Card;
        Cursor = Cursors.Hand;
        Font = _font;
    }

    protected override void OnTextChanged(EventArgs e) { UpdateWidth(); base.OnTextChanged(e); }
    protected override void OnFontChanged(EventArgs e) { UpdateWidth(); base.OnFontChanged(e); }
    protected override void OnHandleCreated(EventArgs e) { UpdateWidth(); base.OnHandleCreated(e); }

    private void UpdateWidth()
    {
        if (string.IsNullOrEmpty(Text)) { Width = 44; return; }
        var size = TextRenderer.MeasureText(Text, Font);
        Width = (int)Math.Ceiling(40 * DeviceDpi / 96f + 10 + size.Width + 6);
        Height = Math.Max(Height, size.Height + 8);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var sf = DeviceDpi / 96f;
        float trackW = 34 * sf, trackH = 18 * sf;
        var trackRect = new RectangleF(1 * sf, (Height - trackH) / 2f, trackW, trackH);
        var on = Checked && Enabled;
        var trackColor = on ? UiPalette.Accent : UiPalette.SwitchOff;
        if (!Enabled) trackColor = Checked ? Color.FromArgb(220, 176, 163) : Color.FromArgb(228, 225, 218);
        UiDraw.FillRound(g, trackRect, trackH / 2f, trackColor);
        float knob = 13 * sf;
        float knobX = Checked ? trackRect.Right - knob - 2.5f * sf : trackRect.X + 2.5f * sf;
        using (var knobBrush = new SolidBrush(Color.FromArgb(252, 250, 246)))
            g.FillEllipse(knobBrush, knobX, trackRect.Y + (trackH - knob) / 2f, knob, knob);

        var textRect = new Rectangle((int)(trackW + 10 * sf), 0, Math.Max(0, Width - (int)(trackW + 10 * sf)), Height);
        TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? UiPalette.Ink : UiPalette.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(Color.FromArgb(150, UiPalette.Accent), 1f) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(pen, new Rectangle(1, 2, Width - 2, Height - 4));
        }
    }
}

public enum PillTone
{
    Neutral,
    Good,
    Accent,
    Warn,
    Bad
}

/// <summary>Rounded status pill with a coloured dot and tracked uppercase label.</summary>
public sealed class PillBadge : Control
{
    private string _badgeText = "READY";
    private PillTone _tone = PillTone.Good;
    private readonly Font _font = UiFonts.Mono(7.6f, semibold: true);

    public PillBadge()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = 28;
        Width = 92;
        TabStop = false;
        BackColor = UiPalette.Surface;
    }

    public string BadgeText => _badgeText;
    public PillTone Tone => _tone;

    public void SetBadge(string text, PillTone tone)
    {
        if (_badgeText == text && _tone == tone) return;
        _badgeText = text;
        _tone = tone;
        using var measureBitmap = new Bitmap(1, 1);
        using var g = Graphics.FromImage(measureBitmap);
        var logical = UiDraw.MeasureTracked(g, text, _font, 0.6f) + 14 + 6 + 6 + 14;
        var scale = DeviceDpi / 96f;
        Width = Math.Max((int)Math.Ceiling(58 * scale), (int)Math.Ceiling(logical * scale));
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Parent?.BackColor ?? BackColor);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var sf = DeviceDpi / 96f;
        var (bg, fg) = _tone switch
        {
            PillTone.Good => (UiPalette.GoodBg, UiPalette.Good),
            PillTone.Accent => (UiPalette.AccentSoft, UiPalette.AccentHover),
            PillTone.Warn => (UiPalette.WarnBg, UiPalette.Warn),
            PillTone.Bad => (UiPalette.BadBg, UiPalette.Bad),
            _ => (Color.FromArgb(231, 227, 218), UiPalette.Muted)
        };
        UiDraw.FillRound(g, new RectangleF(0, 0, Width, Height), Height / 2f, bg);
        var dot = 6 * sf;
        var dotX = 12 * sf;
        using (var brush = new SolidBrush(fg))
            g.FillEllipse(brush, dotX, (Height - dot) / 2f, dot, dot);
        var textX = dotX + dot + 7 * sf;
        var textY = (Height - _font.GetHeight(g)) / 2f;
        UiDraw.DrawTracked(g, _badgeText, _font, fg, textX, textY, 0.6f * sf);
    }
}

/// <summary>Metric card matching the dashboard's three top cards.</summary>
public sealed class StatCard : Control
{
    private string _label = "";
    private string _value = "";
    private string _unit = "";
    private string _footnote = "";
    private readonly Font _labelFont = UiFonts.Mono(7.4f, semibold: true);
    private readonly Font _valueFont = UiFonts.Mono(21f, semibold: true);
    private readonly Font _unitFont = UiFonts.Text(9.5f);
    private readonly Font _footnoteFont = UiFonts.Text(8.5f);

    public StatCard()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = UiPalette.Surface;
        Height = 112;
        TabStop = false;
    }

    public void SetData(string label, string value, string unit, string footnote)
    {
        _label = label;
        _value = value;
        _unit = unit;
        _footnote = footnote;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Parent?.BackColor ?? UiPalette.Surface);
        var sf = DeviceDpi / 96f;
        UiDraw.DrawRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 16 * sf, UiPalette.Card, UiPalette.Border, Math.Max(1f, sf));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var sf = DeviceDpi / 96f;
        var padX = 22 * sf;
        var labelY = 16 * sf;
        UiDraw.DrawTracked(g, _label, _labelFont, UiPalette.Muted, padX, labelY, 0.8f * sf);

        var valueY = 42 * sf;
        using (var valueBrush = new SolidBrush(UiPalette.Ink))
            g.DrawString(_value, _valueFont, valueBrush, padX - 1 * sf, valueY, StringFormat.GenericTypographic);
        var valueWidth = g.MeasureString(_value, _valueFont, 2000, StringFormat.GenericTypographic).Width;
        if (!string.IsNullOrEmpty(_unit))
        {
            var unitX = padX + valueWidth + 8 * sf;
            using var unitBrush = new SolidBrush(UiPalette.Muted);
            var unitY = valueY + _valueFont.GetHeight(g) - _unitFont.GetHeight(g) - 4 * sf;
            g.DrawString(_unit, _unitFont, unitBrush, unitX, unitY, StringFormat.GenericTypographic);
        }

        var footY = Height - 27 * sf;
        UiDraw.DrawEllipsis(g, _footnote, _footnoteFont, UiPalette.Muted,
            new Rectangle((int)padX, (int)footY, Math.Max(0, Width - (int)(padX * 2)), (int)(18 * sf)),
            TextFormatFlags.Left);
    }
}

/// <summary>Key/value rows with subtle separators, used in the Engine card.</summary>
public sealed class KeyValueList : Control
{
    private readonly List<(string Label, string Value)> _rows = new();
    private readonly Font _labelFont = UiFonts.Text(9.5f);
    private readonly Font _valueFont = UiFonts.Text(9.5f, semibold: true);

    public KeyValueList()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = UiPalette.Card;
        TabStop = false;
    }

    public void SetRows(IEnumerable<(string Label, string Value)> rows)
    {
        _rows.Clear();
        _rows.AddRange(rows);
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(BackColor);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var sf = DeviceDpi / 96f;
        float rowH = _rows.Count > 0
            ? Math.Max(32 * sf, (float)Height / _rows.Count)
            : 32 * sf;
        for (int i = 0; i < _rows.Count; i++)
        {
            var y = i * rowH;
            var rect = new Rectangle(0, (int)y, Width, (int)rowH);
            TextRenderer.DrawText(g, _rows[i].Label, _labelFont, rect, UiPalette.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            var valueRect = new Rectangle(Width / 3, (int)y, Width - Width / 3, (int)rowH);
            TextRenderer.DrawText(g, _rows[i].Value, _valueFont, valueRect, UiPalette.Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            if (i < _rows.Count - 1)
            {
                using var pen = new Pen(UiPalette.BorderSoft, Math.Max(1f, sf));
                g.DrawLine(pen, 0, (int)(y + rowH - 1), Width, (int)(y + rowH - 1));
            }
        }
    }
}

public sealed record ActivityEntry(DateTime Time, string Message);

/// <summary>Recent activity rows in the reference's list style.</summary>
public sealed class ActivityList : Control
{
    private readonly List<ActivityEntry> _entries = new();
    private readonly Font _mainFont = UiFonts.Text(9.8f);
    private readonly Font _subFont = UiFonts.Text(8.4f);
    private readonly Font _emptyFont = UiFonts.Text(9.5f);

    public int MaxRows { get; set; } = 5;
    public Color RowBackColor { get; set; } = UiPalette.Card;

    public ActivityList()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = UiPalette.Card;
        TabStop = false;
    }

    public void SetEntries(IEnumerable<ActivityEntry> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries);
        if (_entries.Count > 120) _entries.RemoveRange(0, _entries.Count - 120);
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(BackColor);

    private static (string Tag, string Body) SplitTag(string message)
    {
        var text = message.Trim();
        if (text.Length > 2 && text[0] == '[')
        {
            var close = text.IndexOf(']');
            if (close > 1 && close < 32)
                return (text.Substring(1, close - 1), text.Substring(close + 1).TrimStart());
        }
        return ("", text);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var sf = DeviceDpi / 96f;

        if (_entries.Count == 0)
        {
            TextRenderer.DrawText(g,
                "No activity yet. Start an upload or enable the watcher and updates will appear here.",
                _emptyFont, new Rectangle(0, (int)(8 * sf), Math.Max(0, Width - (int)(16 * sf)), Math.Max(24, Height - (int)(8 * sf))),
                UiPalette.Muted, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            return;
        }

        float rowH = 50 * sf;
        var maxByHeight = Math.Max(1, (int)(Height / rowH));
        var count = Math.Min(_entries.Count, Math.Min(MaxRows, maxByHeight));
        float iconSize = 30 * sf;
        float textX = 42 * sf;

        for (int i = 0; i < count; i++)
        {
            var entry = _entries[_entries.Count - 1 - i];
            var y = i * rowH;
            var iconRect = new RectangleF(0, y + 5 * sf, iconSize, iconSize);
            UiDraw.FillRound(g, iconRect, 9 * sf, UiPalette.Inset);
            var dot = 6 * sf;
            using (var dotBrush = new SolidBrush(i == 0 ? UiPalette.Accent : UiPalette.Muted))
                g.FillEllipse(dotBrush, iconRect.X + (iconSize - dot) / 2f, iconRect.Y + (iconSize - dot) / 2f, dot, dot);

            var (tag, body) = SplitTag(entry.Message);
            if (body.Length == 0) body = entry.Message;
            var mainRect = new Rectangle((int)textX, (int)(y + 5 * sf), Math.Max(0, Width - (int)textX), (int)(20 * sf));
            UiDraw.DrawEllipsis(g, body, _mainFont, UiPalette.Ink, mainRect);

            var sub = (tag.Length > 0 ? tag + "  ·  " : "") + entry.Time.ToString("HH:mm:ss");
            var subRect = new Rectangle((int)textX, (int)(y + 25 * sf), Math.Max(0, Width - (int)textX), (int)(17 * sf));
            UiDraw.DrawEllipsis(g, sub, _subFont, UiPalette.Muted, subRect);
        }
    }
}

/// <summary>Sidebar navigation entry with a line icon and selected pill state.</summary>
public sealed class NavButton : Control
{
    private readonly IconKind _icon;
    private bool _selected;
    private bool _hover;

    public NavButton(string text, IconKind icon)
    {
        Text = text;
        _icon = icon;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = 40;
        Width = 200;
        BackColor = UiPalette.Surface;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public bool Selected
    {
        get => _selected;
        set { _selected = value; Invalidate(); }
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Parent?.BackColor ?? UiPalette.Surface);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var sf = DeviceDpi / 96f;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        if (_selected)
            UiDraw.DrawRound(g, rect, 12 * sf, UiPalette.CardHover, UiPalette.BorderSoft, Math.Max(1f, sf));
        else if (_hover)
            UiDraw.FillRound(g, rect, 12 * sf, Color.FromArgb(246, 243, 236));

        var iconRect = new RectangleF(14 * sf, (Height - 18 * sf) / 2f, 18 * sf, 18 * sf);
        UiDraw.DrawIcon(g, _icon, iconRect, _selected ? UiPalette.Ink : UiPalette.Muted, 1.7f * sf);

        var font = _selected ? UiFonts.Text(10f, semibold: true) : UiFonts.Text(10f);
        using (font)
        {
            var textRect = new Rectangle((int)(42 * sf), 0, Math.Max(0, Width - (int)(50 * sf)), Height);
            TextRenderer.DrawText(g, Text, font, textRect, _selected ? UiPalette.Ink : UiPalette.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(Color.FromArgb(150, UiPalette.Accent), 1f) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(pen, 2, 2, Width - 5, Height - 5);
        }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
}

public enum WindowButtonKind
{
    Minimize,
    Maximize,
    Close
}

/// <summary>Borderless window caption buttons matching the reference chrome.</summary>
public sealed class WindowButton : Control
{
    private readonly WindowButtonKind _kind;
    private bool _hover;

    public WindowButton(WindowButtonKind kind)
    {
        _kind = kind;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Width = 42;
        Height = 34;
        BackColor = UiPalette.Surface;
        Cursor = Cursors.Hand;
        TabStop = false;
        AccessibleName = kind.ToString();
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Parent?.BackColor ?? UiPalette.Surface);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var sf = DeviceDpi / 96f;
        if (_hover)
        {
            var fill = _kind == WindowButtonKind.Close ? Color.FromArgb(240, 205, 197) : Color.FromArgb(230, 226, 217);
            UiDraw.FillRound(g, new RectangleF(2 * sf, 2 * sf, Width - 4 * sf, Height - 4 * sf), 8 * sf, fill);
        }
        var color = _kind == WindowButtonKind.Close && _hover ? Color.FromArgb(158, 45, 32) : UiPalette.InkSoft;
        using var pen = new Pen(color, 1.5f * sf) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var cx = Width / 2f;
        var cy = Height / 2f;
        var s = 5f * sf;
        switch (_kind)
        {
            case WindowButtonKind.Minimize:
                g.DrawLine(pen, cx - s, cy, cx + s, cy);
                break;
            case WindowButtonKind.Maximize:
                g.DrawRectangle(pen, cx - s, cy - s, s * 2, s * 2);
                break;
            default:
                g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s);
                g.DrawLine(pen, cx + s, cy - s, cx - s, cy + s);
                break;
        }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
}

/// <summary>Rounded border frame that hosts a borderless input control.</summary>
public sealed class FieldFrame : Panel
{
    private bool _focused;

    public FieldFrame()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = UiPalette.Card;
        Padding = new Padding(11, 6, 11, 6);
    }

    public bool FocusedState
    {
        get => _focused;
        set { _focused = value; Invalidate(); }
    }

    public Color FrameFill { get; set; } = Color.FromArgb(251, 249, 244);
    public int Radius { get; set; } = 10;

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? UiPalette.Card);
        var sf = DeviceDpi / 96f;
        var border = _focused ? UiPalette.Accent : UiPalette.Border;
        UiDraw.DrawRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Radius * sf, FrameFill, border, Math.Max(1f, sf));
    }
}

/// <summary>Small filled status dot for the sidebar card.</summary>
public sealed class StatusDot : Control
{
    private Color _color = UiPalette.Good;

    public StatusDot()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Width = 12;
        Height = 18;
        BackColor = Color.Transparent;
        TabStop = false;
    }

    public Color DotColor
    {
        get => _color;
        set { _color = value; Invalidate(); }
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var sf = DeviceDpi / 96f;
        var d = 8 * sf;
        using var brush = new SolidBrush(_color);
        g.FillEllipse(brush, (Width - d) / 2f, (Height - d) / 2f, d, d);
    }
}

/// <summary>Small factory helpers used across the hand-styled forms.</summary>
internal static class Ui
{
    public static ThemedButton Button(string text, ButtonKind kind, int width = 0, int height = 36)
    {
        var b = new ThemedButton { Text = text, Kind = kind, Height = height };
        if (width > 0) b.Width = width;
        else b.AutoSize = false;
        return b;
    }

    public static SwitchCheck Switch(string text, Color? backColor = null)
        => new() { Text = text, BackColor = backColor ?? UiPalette.Card };

    public static Label Label(string text, float size = 9.5f, bool semibold = false, Color? color = null, Color? backColor = null)
        => new()
        {
            Text = text,
            AutoSize = true,
            Font = UiFonts.Text(size, semibold),
            ForeColor = color ?? UiPalette.Ink,
            BackColor = backColor ?? UiPalette.Card,
            Margin = new Padding(0),
            UseMnemonic = false
        };

    public static Label MonoLabel(string text, float size = 8f, bool semibold = false, Color? color = null, Color? backColor = null)
        => new()
        {
            Text = text,
            AutoSize = true,
            Font = UiFonts.Mono(size, semibold),
            ForeColor = color ?? UiPalette.Muted,
            BackColor = backColor ?? UiPalette.Card,
            Margin = new Padding(0),
            UseMnemonic = false
        };

    public static FieldFrame WrapInput(Control input, int height = 38, int paddingTop = 6, int paddingSide = 11)
    {
        var frame = new FieldFrame
        {
            Height = height,
            Padding = new Padding(paddingSide, paddingTop, paddingSide, Math.Max(3, paddingTop - 2)),
            Margin = new Padding(0)
        };
        if (input is TextBox tb)
        {
            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = frame.FrameFill;
        }
        else if (input is ListBox lb)
        {
            lb.BorderStyle = BorderStyle.None;
            lb.BackColor = frame.FrameFill;
        }
        else
        {
            input.BackColor = frame.FrameFill;
        }
        if (input is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
        if (input is NumericUpDown num) num.BorderStyle = BorderStyle.FixedSingle;
        input.Dock = DockStyle.Fill;
        input.Enter += (_, _) => frame.FocusedState = true;
        input.Leave += (_, _) => frame.FocusedState = false;
        frame.Controls.Add(input);
        return frame;
    }

    public static TableLayoutPanel VerticalStack(int columns = 1)
    {
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = columns,
            RowCount = 0,
            BackColor = UiPalette.Surface,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        for (int i = 0; i < columns; i++)
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        return stack;
    }

    public static void AddStackRow(TableLayoutPanel stack, Control control, int bottomMargin = 12)
    {
        control.Margin = new Padding(0, 0, 0, bottomMargin);
        control.Dock = DockStyle.Top;
        var row = stack.RowCount++;
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.Controls.Add(control, 0, row);
    }
}
