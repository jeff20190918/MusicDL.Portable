using System.Drawing.Drawing2D;
using System.ComponentModel;

namespace MusicDL.Portable;

internal enum PlayerGlyph
{
    Play,
    Pause,
    Stop,
    Previous,
    Next,
    Search,
    Download,
    Trash,
    CheckAll,
    ClearSelection,
    Folder,
    Volume,
    Muted,
    Music,
    Info,
    Chat,
    Palette,
}

internal sealed class IconButton : Button
{
    private bool _hovered;
    private bool _pressedInside;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public PlayerGlyph Glyph { get; set; }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Primary { get; set; }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Outline { get; set; }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected { get; set; }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowGlyph { get; set; } = true;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 8;

    public IconButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
        MouseLeave += (_, _) => { _hovered = false; _pressedInside = false; Invalidate(); };
        MouseDown += (_, _) => { _pressedInside = true; Invalidate(); };
        MouseUp += (_, _) => { _pressedInside = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var surfaceColor = Parent?.BackColor ?? MainForm.CanvasColor;
        e.Graphics.Clear(surfaceColor);
        var foreground = !Enabled
            ? MainForm.SecondaryTextColor
            : Primary ? MainForm.SurfaceColor : MainForm.PrimaryTextColor;
        if (Primary)
        {
            var primaryBackground = !Enabled ? MainForm.CanvasColor : _pressedInside ? ControlPaint.Dark(MainForm.AccentColor) : MainForm.AccentColor;
            using var background = new SolidBrush(primaryBackground);
            if (Text.Length == 0)
                e.Graphics.FillEllipse(background, new Rectangle(2, 2, Width - 5, Height - 5));
            else
                e.Graphics.FillRoundedRectangle(background, new Rectangle(1, 1, Width - 3, Height - 3), 9);
        }
        else if (Selected)
        {
            var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            using var background = new SolidBrush(MainForm.SelectionColor);
            using var outline = new Pen(MainForm.AccentColor, 1.2F);
            e.Graphics.FillRoundedRectangle(background, bounds, 9);
            using var path = RoundedPath(bounds, 9);
            e.Graphics.DrawPath(outline, path);
            using var accent = new Pen(MainForm.AccentColor, 2.5F);
            e.Graphics.DrawLine(accent, bounds.Left + 12, bounds.Bottom - 3, bounds.Right - 12, bounds.Bottom - 3);
        }
        else if (Outline)
        {
            var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            using var background = new SolidBrush(_pressedInside ? MainForm.SelectionColor : MainForm.SurfaceColor);
            using var outline = new Pen(_hovered || Focused ? MainForm.AccentColor : MainForm.BorderColor);
            e.Graphics.FillRoundedRectangle(background, bounds, CornerRadius);
            using var path = RoundedPath(bounds, CornerRadius);
            e.Graphics.DrawPath(outline, path);
        }
        else if (_hovered || _pressedInside || Focused)
        {
            var hoverColor = MainForm.SelectionColor;
            var pressedColor = MainForm.BorderColor;
            using var background = new SolidBrush(_pressedInside ? pressedColor : hoverColor);
            e.Graphics.FillRoundedRectangle(background, new Rectangle(1, 1, Width - 3, Height - 3), 8);
        }

        var scale = Math.Max(1F, Font.Size / 10F);
        var size = Text.Length == 0
            ? Math.Min((int)Math.Round(25 * scale), Math.Min(Width, Height) - (int)Math.Round(12 * scale))
            : (int)Math.Round(19 * scale);
        var glyphBounds = Text.Length == 0
            ? new Rectangle((Width - size) / 2, (Height - size) / 2, size, size)
            : new Rectangle((int)Math.Round(13 * scale), (Height - size) / 2, size, size);
        if (ShowGlyph)
            DrawGlyph(e.Graphics, Glyph, glyphBounds, foreground);
        if (Text.Length > 0)
        {
            var textBounds = ShowGlyph
                ? new Rectangle(glyphBounds.Right + (int)Math.Round(8 * scale), 0, Width - glyphBounds.Right - (int)Math.Round(12 * scale), Height)
                : ClientRectangle;
            TextRenderer.DrawText(e.Graphics, Text.Replace("\r", " ").Replace("\n", " "), Font, textBounds, foreground,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        if (Focused && ShowFocusCues)
        {
            var focusBounds = new Rectangle(3, 3, Width - 7, Height - 7);
            ControlPaint.DrawFocusRectangle(e.Graphics, focusBounds, foreground, surfaceColor);
        }
    }

    private static GraphicsPath RoundedPath(Rectangle bounds, int radius)
    {
        var diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void DrawGlyph(Graphics graphics, PlayerGlyph glyph, Rectangle bounds, Color color)
    {
        using var pen = new Pen(color, Math.Max(1.8f, bounds.Width / 9f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(color);
        var x = bounds.X;
        var y = bounds.Y;
        var w = bounds.Width;
        var h = bounds.Height;
        switch (glyph)
        {
            case PlayerGlyph.Play:
                graphics.FillPolygon(fill, [new Point(x + w / 4, y + h / 8), new Point(x + w * 4 / 5, y + h / 2), new Point(x + w / 4, y + h * 7 / 8)]);
                break;
            case PlayerGlyph.Pause:
                graphics.FillRoundedRectangle(fill, new Rectangle(x + w / 4, y + h / 7, w / 6, h * 5 / 7), 2);
                graphics.FillRoundedRectangle(fill, new Rectangle(x + w * 3 / 5, y + h / 7, w / 6, h * 5 / 7), 2);
                break;
            case PlayerGlyph.Stop:
                graphics.FillRoundedRectangle(fill, new Rectangle(x + w / 4, y + h / 4, w / 2, h / 2), 2);
                break;
            case PlayerGlyph.Previous:
                graphics.DrawLine(pen, x + w / 4, y + h / 5, x + w / 4, y + h * 4 / 5);
                graphics.FillPolygon(fill, [new Point(x + w * 3 / 4, y + h / 6), new Point(x + w / 4, y + h / 2), new Point(x + w * 3 / 4, y + h * 5 / 6)]);
                break;
            case PlayerGlyph.Next:
                graphics.FillPolygon(fill, [new Point(x + w / 4, y + h / 6), new Point(x + w * 3 / 4, y + h / 2), new Point(x + w / 4, y + h * 5 / 6)]);
                graphics.DrawLine(pen, x + w * 3 / 4, y + h / 5, x + w * 3 / 4, y + h * 4 / 5);
                break;
            case PlayerGlyph.Search:
                graphics.DrawEllipse(pen, x + w / 10, y + h / 12, w * 3 / 5, h * 3 / 5);
                graphics.DrawLine(pen, x + w * 3 / 5, y + h * 3 / 5, x + w * 9 / 10, y + h * 9 / 10);
                break;
            case PlayerGlyph.Download:
                graphics.DrawLine(pen, x + w / 2, y + h / 8, x + w / 2, y + h * 5 / 8);
                graphics.DrawLine(pen, x + w / 4, y + h / 2, x + w / 2, y + h * 3 / 4);
                graphics.DrawLine(pen, x + w * 3 / 4, y + h / 2, x + w / 2, y + h * 3 / 4);
                graphics.DrawLine(pen, x + w / 6, y + h * 5 / 6, x + w * 5 / 6, y + h * 5 / 6);
                break;
            case PlayerGlyph.Trash:
                graphics.DrawLine(pen, x + w / 4, y + h / 4, x + w * 3 / 4, y + h / 4);
                graphics.DrawLine(pen, x + w * 2 / 5, y + h / 6, x + w * 3 / 5, y + h / 6);
                graphics.DrawLines(pen, [new Point(x + w / 3, y + h / 3), new Point(x + w * 3 / 8, y + h * 5 / 6), new Point(x + w * 5 / 8, y + h * 5 / 6), new Point(x + w * 2 / 3, y + h / 3)]);
                graphics.DrawLine(pen, x + w * 9 / 20, y + h * 2 / 5, x + w * 9 / 20, y + h * 3 / 4);
                graphics.DrawLine(pen, x + w * 11 / 20, y + h * 2 / 5, x + w * 11 / 20, y + h * 3 / 4);
                break;
            case PlayerGlyph.CheckAll:
                graphics.DrawRectangle(pen, x + w / 8, y + h / 8, w * 3 / 4, h * 3 / 4);
                graphics.DrawLines(pen, [new Point(x + w / 4, y + h / 2), new Point(x + w * 2 / 5, y + h * 2 / 3), new Point(x + w * 3 / 4, y + h / 3)]);
                break;
            case PlayerGlyph.ClearSelection:
                graphics.DrawRectangle(pen, x + w / 8, y + h / 8, w * 3 / 4, h * 3 / 4);
                graphics.DrawLine(pen, x + w / 4, y + h / 4, x + w * 3 / 4, y + h * 3 / 4);
                graphics.DrawLine(pen, x + w * 3 / 4, y + h / 4, x + w / 4, y + h * 3 / 4);
                break;
            case PlayerGlyph.Folder:
                graphics.DrawLines(pen, [new Point(x + w / 10, y + h / 4), new Point(x + w * 2 / 5, y + h / 4), new Point(x + w / 2, y + h * 2 / 5), new Point(x + w * 9 / 10, y + h * 2 / 5), new Point(x + w * 4 / 5, y + h * 4 / 5), new Point(x + w / 10, y + h * 4 / 5), new Point(x + w / 10, y + h / 4)]);
                break;
            case PlayerGlyph.Volume:
                graphics.DrawLines(pen, [new Point(x + w / 8, y + h * 2 / 5), new Point(x + w * 2 / 5, y + h * 2 / 5), new Point(x + w * 3 / 4, y + h / 6), new Point(x + w * 3 / 4, y + h * 5 / 6), new Point(x + w * 2 / 5, y + h * 3 / 5), new Point(x + w / 8, y + h * 3 / 5), new Point(x + w / 8, y + h * 2 / 5)]);
                graphics.DrawArc(pen, x + w * 3 / 5, y + h / 4, w * 3 / 10, h / 2, -65, 130);
                break;
            case PlayerGlyph.Muted:
                graphics.DrawLines(pen, [new Point(x + w / 8, y + h * 2 / 5), new Point(x + w * 2 / 5, y + h * 2 / 5), new Point(x + w * 3 / 4, y + h / 6), new Point(x + w * 3 / 4, y + h * 5 / 6), new Point(x + w * 2 / 5, y + h * 3 / 5), new Point(x + w / 8, y + h * 3 / 5), new Point(x + w / 8, y + h * 2 / 5)]);
                graphics.DrawLine(pen, x + w * 3 / 4, y + h / 4, x + w * 9 / 10, y + h * 3 / 4);
                graphics.DrawLine(pen, x + w * 9 / 10, y + h / 4, x + w * 3 / 4, y + h * 3 / 4);
                break;
            case PlayerGlyph.Music:
                graphics.DrawLine(pen, x + w * 3 / 5, y + h / 5, x + w * 3 / 5, y + h * 3 / 4);
                graphics.DrawLine(pen, x + w * 3 / 5, y + h / 5, x + w * 9 / 10, y + h / 10);
                graphics.DrawLine(pen, x + w * 9 / 10, y + h / 10, x + w * 9 / 10, y + h * 3 / 5);
                graphics.FillEllipse(fill, x + w / 5, y + h * 3 / 5, w / 3, h / 4);
                graphics.FillEllipse(fill, x + w * 3 / 5, y + h * 1 / 2, w / 3, h / 4);
                break;
            case PlayerGlyph.Info:
                graphics.DrawEllipse(pen, x + w / 10, y + h / 10, w * 4 / 5, h * 4 / 5);
                graphics.FillEllipse(fill, x + w * 9 / 20, y + h / 4, w / 10, h / 10);
                graphics.DrawLine(pen, x + w / 2, y + h * 9 / 20, x + w / 2, y + h * 3 / 4);
                break;
            case PlayerGlyph.Chat:
                using (var bubble = RoundedPath(new Rectangle(x + w / 10, y + h / 8, w * 4 / 5, h * 3 / 5), Math.Max(2, w / 6)))
                    graphics.DrawPath(pen, bubble);
                graphics.DrawLines(pen, [new Point(x + w / 3, y + h * 3 / 4), new Point(x + w / 4, y + h * 9 / 10), new Point(x + w / 2, y + h * 3 / 4)]);
                graphics.DrawLine(pen, x + w / 3, y + h / 3, x + w * 2 / 3, y + h / 3);
                graphics.DrawLine(pen, x + w / 3, y + h / 2, x + w * 3 / 5, y + h / 2);
                break;
            case PlayerGlyph.Palette:
                graphics.DrawEllipse(pen, x + w / 8, y + h / 8, w * 3 / 4, h * 3 / 4);
                graphics.FillEllipse(fill, x + w / 4, y + h / 4, Math.Max(2, w / 7), Math.Max(2, h / 7));
                graphics.FillEllipse(fill, x + w * 3 / 5, y + h / 4, Math.Max(2, w / 7), Math.Max(2, h / 7));
                graphics.FillEllipse(fill, x + w / 3, y + h * 3 / 5, Math.Max(2, w / 7), Math.Max(2, h / 7));
                break;
        }
    }

}

internal static class GraphicsExtensions
{
    public static void DrawRoundedRectangle(this Graphics graphics, Pen pen, Rectangle bounds, int radius)
    {
        using var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        graphics.DrawPath(pen, path);
    }

    public static void FillRoundedRectangle(this Graphics graphics, Brush brush, Rectangle bounds, int radius)
    {
        using var path = new GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        graphics.FillPath(brush, path);
    }
}
