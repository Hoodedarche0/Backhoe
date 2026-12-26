// The two smaller windows: Health check and Crew code.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// A window of dirt with a sheet of job notes on it. Each note has a lamp, a heading and a line or two of text.
class NotesWindow : Form
{
    protected class Row { public string First, Second; public bool Good; }

    protected readonly Notes notes;
    List<Row> rows = new List<Row>();

    protected NotesWindow(string title, string heading, string whenEmpty, int width, int height, Rectangle sheet)
    {
        Text = title;
        Font = Ui.Body;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(Ui.S(width), Ui.S(height));
        DoubleBuffered = true;
        KeyPreview = true;
        KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        notes = new Notes(heading, whenEmpty, sheet, 66);
        notes.List.DrawItem += DrawRow;
        Controls.Add(notes);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var dirt = new LinearGradientBrush(new Rectangle(0, 0, 1, ClientSize.Height + 1), Color.FromArgb(150, 78, 41), Color.FromArgb(92, 45, 28), 90f))
            e.Graphics.FillRectangle(dirt, ClientRectangle);
    }

    protected Label Say(string text, Rectangle place)
    {
        var l = new Label { Text = text, Bounds = place, Font = Ui.Body, ForeColor = Ui.Dust, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        Controls.Add(l);
        return l;
    }

    protected void Fill(IEnumerable<Row> newRows, int select)
    {
        rows = newRows.ToList();
        notes.List.BeginUpdate();
        notes.List.Items.Clear();
        foreach (Row r in rows) notes.List.Items.Add((r.Good ? "" : "Problem: ") + r.First + " " + r.Second);    // read out by screen readers
        if (select >= 0 && select < rows.Count) notes.List.SelectedIndex = select;
        notes.List.EndUpdate();
        notes.List.Visible = rows.Count > 0;
        notes.Empty.Visible = rows.Count == 0;
    }

    void DrawRow(object o, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= rows.Count) return;
        Row r = rows[e.Index];
        Graphics g = e.Graphics;
        bool picked = (e.State & DrawItemState.Selected) != 0;
        using (var b = new SolidBrush(picked ? Ui.Marker : Ui.Paper)) g.FillRectangle(b, e.Bounds);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int d = Ui.S(14), x = e.Bounds.X + Ui.S(44), width = e.Bounds.Right - x - Ui.S(8);
        using (var b = new SolidBrush(r.Good ? Ui.Grass : Ui.Rust)) g.FillEllipse(b, e.Bounds.X + Ui.S(15), e.Bounds.Y + Ui.S(r.Second == "" ? 26 : 13), d, d);
        g.SmoothingMode = SmoothingMode.Default;
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        Ui.Text(g, r.First, Ui.NoteTitle, new Rectangle(x, e.Bounds.Y + (r.Second == "" ? 0 : Ui.S(7)), width, r.Second == "" ? e.Bounds.Height : Ui.S(22)), Ui.Ink, flags);
        TextRenderer.DrawText(g, r.Second, Ui.Small, new Rectangle(x, e.Bounds.Y + Ui.S(28), width, Ui.S(36)), picked || !r.Good ? Ui.Ink : Ui.FadedInk,
                              TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        using (var rule = new Pen(Color.FromArgb(214, 194, 142))) g.DrawLine(rule, e.Bounds.X, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        if ((e.State & DrawItemState.Focus) != 0 && (e.State & DrawItemState.NoFocusRect) == 0) ControlPaint.DrawFocusRectangle(g, e.Bounds);
    }
}

class HealthWindow : NotesWindow
{
    readonly Func<List<HealthItem>> check;
    readonly JobButton fix;
    readonly Lamp summary = new Lamp();
    List<HealthItem> items;

    public HealthWindow(Func<List<HealthItem>> check) : base("Health check", "What Backhoe found", "", 620, 500, Ui.R(20, 68, 580, 350))
    {
        this.check = check;
        summary.Bounds = Ui.R(20, 16, 576, 40);
        fix = new JobButton("", Look.Yellow) { Bounds = Ui.R(20, 430, 576, 52) };
        fix.Click += delegate { FixSelected(); };
        notes.List.SelectedIndexChanged += delegate { ShowButton(); };
        Controls.AddRange(new Control[] { summary, fix });
        Refill();
    }

    void Refill()
    {
        items = check();
        int bad = items.Count(i => !i.Good);
        summary.Show(bad == 0 ? "All good. Backhoe is ready." : bad == 1 ? "One thing needs a look." : bad + " things need a look.", bad > 0);
        Fill(items.Select(i => new Row { First = i.Text, Second = i.More ?? "", Good = i.Good }), items.FindIndex(i => !i.Good));
        ShowButton();
    }

    HealthItem Picked { get { int i = notes.List.SelectedIndex; return i >= 0 && i < items.Count ? items[i] : null; } }

    void ShowButton()
    {
        HealthItem i = Picked;
        bool can = i != null && i.Fix != null;
        fix.Text = can ? i.FixText : items.Any(x => !x.Good) && (i == null || i.Good) ? "Pick a red note to fix it" : i != null && !i.Good ? "This one needs you" : "Nothing to fix";
        fix.Enabled = can;
    }

    void FixSelected()
    {
        HealthItem i = Picked;
        if (i == null || i.Fix == null) return;
        try { i.Fix(); }
        catch (Exception e) { MessageBox.Show(this, "That did not work. Nothing was lost.\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        Refill();
    }
}

class CrewWindow : NotesWindow
{
    readonly ModStore store;
    readonly TextBox mine, theirs;
    readonly Lamp summary = new Lamp();

    public CrewWindow(ModStore store) : base("Crew code", "Compared with your friend", "Paste a friend's code above, then click Compare.", 620, 640, Ui.R(20, 316, 580, 310))
    {
        this.store = store;
        Say("Send this code to your friends. It lists the mods you have on, and their settings.", Ui.R(20, 10, 580, 28));
        mine = Box(Ui.R(20, 40, 430, 52), true);
        mine.Text = CrewCode.Make(CrewCodeOf(store));
        mine.AccessibleName = "Your crew code";
        var copy = new JobButton("&Copy", Look.Yellow) { Bounds = Ui.R(462, 40, 138, 52) };
        copy.Click += delegate
        {
            try { Clipboard.SetText(mine.Text); summary.Show("Copied. Paste it in your chat.", false); }
            catch (System.Runtime.InteropServices.ExternalException) { summary.Show("Another program is using the clipboard. Try again.", true); }
        };
        Say("Got a code from a friend? Paste it here to see what is different.", Ui.R(20, 108, 580, 28));
        theirs = Box(Ui.R(20, 138, 430, 52), false);
        theirs.AccessibleName = "A friend's crew code";
        var compare = new JobButton("C&ompare", Look.Dark) { Bounds = Ui.R(462, 138, 138, 52) };
        compare.Click += delegate { Compare(); };
        summary.Bounds = Ui.R(20, 262, 576, 40);
        summary.Show("Nothing is downloaded or changed by a code.", false);
        Say("For co-op, everyone needs the same mods that say so, such as Big Crew.", Ui.R(20, 200, 580, 24));
        Say("Mods like Drill Depth only matter to the person using them.", Ui.R(20, 224, 580, 24));
        Controls.AddRange(new Control[] { copy, compare, summary });
        Fill(new Row[0], -1);
    }

    static TextBox NewBox() { return new TextBox { Multiline = true, BorderStyle = BorderStyle.FixedSingle, ScrollBars = ScrollBars.None }; }

    TextBox Box(Rectangle place, bool locked)
    {
        TextBox t = NewBox();
        t.Bounds = place;
        t.ReadOnly = locked;
        t.MaxLength = 13000;
        t.BackColor = Ui.Paper;
        t.ForeColor = Ui.Ink;
        t.Font = Ui.Small;
        t.Enter += delegate { BeginInvoke((Action)t.SelectAll); };
        Controls.Add(t);
        return t;
    }

    public static IEnumerable<CrewMod> CrewCodeOf(ModStore store)
    {
        return store.List().Where(m => m.Works).Select(m => new CrewMod { Folder = m.Folder, Name = m.Name, Version = m.Version, Settings = store.Settings(m.Folder) });
    }

    public void Paste(string code) { theirs.Text = code; Compare(); }

    void Compare()
    {
        List<CrewMod> crew = CrewCode.Read(theirs.Text);
        if (crew == null)
        {
            summary.Show(theirs.Text.Trim() == "" ? "Paste a friend's code first." : "That is not a whole crew code. Copy it again.", true);
            Fill(new Row[0], -1);
            return;
        }
        List<CrewLine> lines = CrewCode.Compare(crew, store.List(), store.Settings);
        int bad = lines.Count(l => !l.Good);
        summary.Show(crew.Count == 0 ? "Your friend has no mods on." : bad == 0 ? "You match. Ready to play together." : bad == 1 ? "One mod is different." : bad + " mods are different.", bad > 0);
        Fill(lines.Select(l => new Row { First = l.What, Second = l.Why, Good = l.Good }), -1);
    }
}
