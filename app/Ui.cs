// The look of the window: colours, sizes and the few controls it draws itself.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class Ui
{
    public static readonly Color Paint = Color.FromArgb(242, 174, 28), PaintEdge = Color.FromArgb(184, 122, 6);     // machine yellow
    public static readonly Color Rubber = Color.FromArgb(43, 40, 38), RubberEdge = Color.FromArgb(24, 22, 21);
    public static readonly Color Paper = Color.FromArgb(246, 231, 184), Ink = Color.FromArgb(48, 38, 22), FadedInk = Color.FromArgb(104, 84, 50);
    public static readonly Color Grass = Color.FromArgb(52, 122, 48), Rust = Color.FromArgb(158, 38, 20), Marker = Color.FromArgb(255, 205, 84);
    public static readonly Color Dust = Color.FromArgb(255, 240, 214);

    public static float Scale = 1;
    public static int S(float v) { return (int)Math.Round(v * Scale); }
    public static Rectangle R(float x, float y, float w, float h) { return new Rectangle(S(x), S(y), S(w), S(h)); }

    public static Font Body, BodyBold, Small, ButtonFont, NoteTitle, NoteHeading, TitleFont, SubTitle;
    public static void MakeFonts()
    {
        Body = Make("Segoe UI", 14, FontStyle.Regular);
        BodyBold = Make("Segoe UI", 14, FontStyle.Bold);
        Small = Make("Segoe UI", 13, FontStyle.Regular);
        ButtonFont = Make("Segoe UI", 18, FontStyle.Bold);
        NoteTitle = Make("Courier New", 15, FontStyle.Bold);       // the paper job notes
        NoteHeading = Make("Courier New", 18, FontStyle.Bold);
        TitleFont = Make("Segoe UI Black", 38, FontStyle.Regular);
        SubTitle = Make("Segoe UI", 16, FontStyle.Bold);
    }
    static Font Make(string name, float px, FontStyle style) { return new Font(name, px * Scale, style, GraphicsUnit.Pixel); }

    public static GraphicsPath Round(Rectangle r, int radius)
    {
        int d = Math.Max(2, radius * 2);
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    public static void Fill(Graphics g, Rectangle r, int radius, Color c)
    {
        using (GraphicsPath p = Round(r, radius)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
    }
    public static void Text(Graphics g, string text, Font f, Rectangle r, Color c, TextFormatFlags flags)
    {
        TextRenderer.DrawText(g, text, f, r, c, flags | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
    public static Color Mix(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    // An off-road wheel, the same one the loader in the picture has.
    public static void Wheel(Graphics g, float cx, float cy, float r, float degrees, bool lit)
    {
        Color rim = lit ? Paint : Color.FromArgb(168, 156, 134), hub = lit ? PaintEdge : Color.FromArgb(128, 118, 100);
        GraphicsState before = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(cx, cy);
        g.RotateTransform(degrees);
        using (var tyre = new SolidBrush(lit ? Rubber : Color.FromArgb(92, 86, 78)))
        {
            for (int i = 0; i < 12; i++) { g.FillRectangle(tyre, -r * .13f, -r * 1.1f, r * .26f, r * .3f); g.RotateTransform(30); }
            g.FillEllipse(tyre, -r, -r, r * 2, r * 2);
        }
        using (var b = new SolidBrush(rim)) g.FillEllipse(b, -r * .58f, -r * .58f, r * 1.16f, r * 1.16f);
        using (var b = new SolidBrush(hub)) g.FillEllipse(b, -r * .4f, -r * .4f, r * .8f, r * .8f);
        using (var b = new SolidBrush(rim))
            for (int i = 0; i < 5; i++) { g.FillEllipse(b, -r * .07f, -r * .33f, r * .14f, r * .14f); g.RotateTransform(72); }
        g.Restore(before);
    }
}

enum Look { Yellow, Dark, Quiet }

// A painted steel button. Quiet is plain underlined text for the least important things.
class JobButton : Button
{
    readonly Look look;
    bool over, down;

    public JobButton(string text, Look look)
    {
        this.look = look;
        Text = text;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Font = look == Look.Quiet ? Ui.Body : Ui.ButtonFont;
    }
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        OnPaintBackground(e);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        TextFormatFlags flags = ShowKeyboardCues ? TextFormatFlags.Default : TextFormatFlags.HidePrefix;
        var all = new Rectangle(0, 0, Width - 1, Height - 1);
        if (look == Look.Quiet)
        {
            Color c = Enabled ? (over ? Ui.Marker : Ui.Dust) : Color.FromArgb(170, 140, 122);
            using (var f = new Font(Font, Font.Style | FontStyle.Underline)) Ui.Text(g, Text, f, all, c, flags | (TextAlign == ContentAlignment.MiddleRight ? TextFormatFlags.Right : TextFormatFlags.Left));
        }
        else
        {
            bool yellow = look == Look.Yellow;
            Color face = yellow ? Ui.Paint : Ui.Rubber, edge = yellow ? Ui.PaintEdge : Ui.RubberEdge, ink = yellow ? Color.FromArgb(32, 24, 8) : Color.White;
            if (!Enabled) { face = Color.FromArgb(134, 112, 98); edge = Color.FromArgb(104, 84, 72); ink = Color.FromArgb(222, 208, 196); }
            else if (over) face = Ui.Mix(face, Color.White, yellow ? .22f : .12f);
            int lip = Ui.S(5), sink = down && Enabled ? Ui.S(3) : 0;
            Ui.Fill(g, all, Ui.S(8), edge);
            var top = new Rectangle(all.X, all.Y + sink, all.Width, all.Height - lip);
            Ui.Fill(g, top, Ui.S(8), face);
            Ui.Text(g, Text, Font, top, ink, flags | TextFormatFlags.HorizontalCenter);
        }
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(look == Look.Yellow ? Ui.Ink : Color.White, Math.Max(1, Ui.S(2))) { DashStyle = DashStyle.Dash })
            using (GraphicsPath p = Ui.Round(Rectangle.Inflate(all, -Ui.S(5), -Ui.S(look == Look.Quiet ? 1 : 7)), Ui.S(4))) g.DrawPath(pen, p);
    }
}

// One pocket of the tool belt. The two together are the tabs.
class BeltSlot : RadioButton
{
    readonly bool cube;
    public BeltSlot(string text, bool cube)
    {
        this.cube = cube;
        Text = text;
        Font = Ui.ButtonFont;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        Appearance = Appearance.Button;
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        OnPaintBackground(e);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var all = new Rectangle(0, 0, Width - 1, Height - 1);
        if (Checked) Ui.Fill(g, all, Ui.S(7), Color.White);
        Color ink = Checked ? Ui.Rubber : Color.White;
        int side = Ui.S(20), x = Ui.S(24), y = (Height - side) / 2;
        using (var pen = new Pen(ink, Math.Max(1.5f, Ui.S(2))) { LineJoin = LineJoin.Round })
        {
            if (cube)
            {
                Func<float, float, PointF> P = (a, b) => new PointF(x + side * a, y + side * b);
                g.DrawPolygon(pen, new[] { P(.5f, 0), P(1, .24f), P(1, .76f), P(.5f, 1), P(0, .76f), P(0, .24f) });
                g.DrawLines(pen, new[] { P(0, .24f), P(.5f, .5f), P(1, .24f) });
                g.DrawLine(pen, P(.5f, .5f), P(.5f, 1));
            }
            else
            {
                // a crate with something going into it
                g.DrawLines(pen, new[] { new PointF(x, y + side * .5f), new PointF(x, y + side), new PointF(x + side, y + side), new PointF(x + side, y + side * .5f) });
                g.DrawLine(pen, x + side * .5f, y, x + side * .5f, y + side * .68f);
                g.DrawLines(pen, new[] { new PointF(x + side * .24f, y + side * .42f), new PointF(x + side * .5f, y + side * .7f), new PointF(x + side * .76f, y + side * .42f) });
            }
        }
        Ui.Text(g, Text, Font, new Rectangle(x + side + Ui.S(10), 0, Width - x - side - Ui.S(10), Height), ink, ShowKeyboardCues ? TextFormatFlags.Left : TextFormatFlags.Left | TextFormatFlags.HidePrefix);
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(ink, 1) { DashStyle = DashStyle.Dash }) g.DrawRectangle(pen, Rectangle.Inflate(all, -Ui.S(4), -Ui.S(4)));
    }
}

class Belt : Panel
{
    public Belt() { DoubleBuffered = true; BackColor = Color.Transparent; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var all = new Rectangle(0, 0, Width - 1, Height - 1);
        Ui.Fill(e.Graphics, all, Ui.S(10), Ui.Rubber);
        using (var stitch = new Pen(Color.FromArgb(120, 112, 104), Math.Max(1, Ui.S(1))) { DashPattern = new[] { 5f, 4f } })
        using (GraphicsPath p = Ui.Round(Rectangle.Inflate(all, -Ui.S(3), -Ui.S(3)), Ui.S(8))) e.Graphics.DrawPath(stitch, p);
    }
}

// A warning lamp and one line of text, like a dashboard.
class Lamp : Control
{
    bool warn;
    public Lamp()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        Font = Ui.BodyBold;
        AccessibleRole = AccessibleRole.StaticText;
    }
    public void Show(string text, bool warning)
    {
        if (Text == text && warn == warning) return;
        warn = warning;
        Text = AccessibleName = text;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Ui.Fill(g, new Rectangle(0, 0, Width - 1, Height - 1), Ui.S(8), Ui.Rubber);
        Color c = warn ? Color.FromArgb(255, 176, 32) : Color.FromArgb(122, 214, 92);
        int d = Ui.S(14), x = Ui.S(16), y = (Height - d) / 2;
        using (var b = new SolidBrush(Color.FromArgb(60, c))) g.FillEllipse(b, x - Ui.S(4), y - Ui.S(4), d + Ui.S(8), d + Ui.S(8));
        using (var b = new SolidBrush(c)) g.FillEllipse(b, x, y, d, d);
        Ui.Text(g, Text, Font, new Rectangle(x + d + Ui.S(14), 0, Width - x - d - Ui.S(24), Height), Color.White, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
    }
}

// A sheet of job notes with a heading, holding a list.
class Notes : Panel
{
    string heading;
    public string Heading { set { heading = value; List.AccessibleName = value; Invalidate(); } }
    public readonly ListBox List = new ListBox();
    public readonly Label Empty = new Label();

    public Notes(string heading, string whenEmpty, Rectangle place, int rowHeight)
    {
        this.heading = heading;
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Bounds = place;
        int pad = Ui.S(14), top = Ui.S(44);
        var inside = new Rectangle(pad, top, Width - pad * 2, Height - top - Ui.S(14));
        List.Bounds = inside;
        List.BorderStyle = BorderStyle.None;
        List.BackColor = Ui.Paper;
        List.ForeColor = Ui.Ink;
        List.IntegralHeight = false;
        List.DrawMode = DrawMode.OwnerDrawFixed;
        List.ItemHeight = Ui.S(rowHeight);
        List.AccessibleName = heading;
        Empty.Bounds = inside;
        Empty.Text = whenEmpty;
        Empty.Font = Ui.Body;
        Empty.ForeColor = Ui.Ink;
        Empty.BackColor = Ui.Paper;
        Empty.TextAlign = ContentAlignment.MiddleCenter;
        Controls.Add(Empty);
        Controls.Add(List);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var sheet = new Rectangle(0, 0, Width - Ui.S(4), Height - Ui.S(5));
        using (var b = new SolidBrush(Color.FromArgb(90, 20, 8, 2))) g.FillRectangle(b, sheet.X + Ui.S(4), sheet.Y + Ui.S(5), sheet.Width, sheet.Height);
        using (var b = new SolidBrush(Ui.Paper)) g.FillRectangle(b, sheet);
        Ui.Text(g, heading, Ui.NoteHeading, new Rectangle(Ui.S(14), Ui.S(8), sheet.Width - Ui.S(28), Ui.S(26)), Ui.Ink, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        using (var pen = new Pen(Ui.Ink, Math.Max(1, Ui.S(2)))) g.DrawLine(pen, Ui.S(16), Ui.S(37), sheet.Width - Ui.S(16), Ui.S(37));
    }
}
