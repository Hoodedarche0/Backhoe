// The smaller windows: Health check, Discover, Share my mods, Presets, a mod's settings, and what is new.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// A small window of dirt. Escape closes it.
class DirtWindow : Form
{
    protected DirtWindow(string title, int width, int height)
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
}

// With a sheet of job notes on it. Each note has a lamp, a heading and a line or two of text.
class NotesWindow : DirtWindow
{
    protected class Row { public string First, Second, Side = ""; public bool Good; }

    protected readonly Notes notes;
    List<Row> rows = new List<Row>();

    protected NotesWindow(string title, string heading, string whenEmpty, int width, int height, Rectangle sheet) : base(title, width, height)
    {
        notes = new Notes(heading, whenEmpty, sheet, 66);
        notes.List.DrawItem += DrawRow;
        Controls.Add(notes);
    }

    protected void Fill(IEnumerable<Row> newRows, int select)
    {
        rows = newRows.ToList();
        notes.List.BeginUpdate();
        notes.List.Items.Clear();
        foreach (Row r in rows) notes.List.Items.Add((r.Good ? "" : "Problem: ") + r.First + " " + r.Second + " " + r.Side);    // read out by screen readers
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
        int side = r.Side == "" ? 0 : TextRenderer.MeasureText(g, r.Side, Ui.Small, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width + Ui.S(6);
        if (side > 0) TextRenderer.DrawText(g, r.Side, Ui.Small, new Rectangle(x, e.Bounds.Y + Ui.S(7), width, Ui.S(22)), picked ? Ui.Ink : Ui.FadedInk, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        Ui.Text(g, r.First, Ui.NoteTitle, new Rectangle(x, e.Bounds.Y + (r.Second == "" ? 0 : Ui.S(7)), width - side, r.Second == "" ? e.Bounds.Height : Ui.S(22)), Ui.Ink, flags);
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
    readonly Action<string> report;

    public HealthWindow(Func<List<HealthItem>> check, Action<string> report) : base("Health check", "What Backhoe found", "", 620, 530, Ui.R(20, 68, 580, 350))
    {
        this.check = check;
        this.report = report;
        summary.Bounds = Ui.R(20, 16, 576, 40);
        fix = new JobButton("", Look.Yellow) { Bounds = Ui.R(20, 430, 576, 52) };
        fix.Click += delegate { FixSelected(); };
        notes.List.SelectedIndexChanged += delegate { ShowButton(); };
        var ask = new JobButton("Still stuck? Make a &report to send", Look.Quiet) { Bounds = Ui.R(20, 490, 576, 30) };
        ask.Click += delegate { MakeReport(); };
        Controls.AddRange(new Control[] { summary, fix, ask });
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

    void MakeReport()
    {
        string zip;
        using (var d = new SaveFileDialog { Title = "Save the report", Filter = "Zip (*.zip)|*.zip", FileName = "Backhoe report " + DateTime.Now.ToString("yyyy-MM-dd HH-mm", System.Globalization.CultureInfo.InvariantCulture) + ".zip", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            zip = d.FileName;
        }
        try { report(zip); }
        catch (Exception e) { MessageBox.Show(this, "The report could not be made.\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        if (MessageBox.Show(this, "The report is saved. Nothing was sent.\n\nIt holds your versions, your list of mods, this health check and the logs of the two loaders. Backhoe took out your Windows name and Steam ID, but look inside before you share it.\n\nOpen Backhoe's page to ask for help? Anyone can read what you write there.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            Process.Start("explorer.exe", "/select,\"" + zip + "\"");
            Process.Start(new ProcessStartInfo(Report.Page) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception) { MessageBox.Show(this, "The page could not be opened.\n\n" + Report.Page, Text, MessageBoxButtons.OK, MessageBoxIcon.Information); }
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

// Mods by anyone who asked for a place in the list. See Catalog.cs.
class DiscoverWindow : NotesWindow
{
    readonly ModStore store;
    readonly TextBox find;
    readonly ComboBox kind;
    readonly JobButton go, page;
    readonly Lamp about = new Lamp();
    List<CatalogMod> all, shown = new List<CatalogMod>();
    List<ModInfo> here = new List<ModInfo>();
    Dictionary<string, long> downloads = new Dictionary<string, long>();
    public CatalogMod Wanted;       // the mod to add, once this window has closed

    public DiscoverWindow(ModStore store, List<CatalogMod> list) : base("Discover", "Mods for Dirt Town", "Nothing found. Try another word.", 620, 660, Ui.R(20, 116, 580, 404))
    {
        this.store = store;
        about.Bounds = Ui.R(20, 16, 576, 40);
        Say("Search:", Ui.R(20, 70, 70, 32));
        find = new TextBox { Bounds = Ui.R(92, 72, 318, 30), Font = Ui.NoteHeading, BackColor = Ui.Paper, ForeColor = Ui.Ink, MaxLength = 60, AccessibleName = "Search" };
        kind = new ComboBox { Bounds = Ui.R(422, 72, 178, 30), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = Ui.NoteHeading, BackColor = Ui.Paper, ForeColor = Ui.Ink, AccessibleName = "Kind of mod" };
        go = new JobButton("", Look.Yellow) { Bounds = Ui.R(20, 532, 380, 52) };
        page = new JobButton("Open its &page", Look.Dark) { Bounds = Ui.R(412, 532, 188, 52) };
        var ask = new JobButton("Made a mod? Ask for a &place in this list", Look.Quiet) { Bounds = Ui.R(20, 590, 580, 30) };
        go.Click += delegate { Go(); };
        page.Click += delegate { if (Picked != null) Open(Picked.Page); };
        ask.Click += delegate { Open(Catalog.AskForAPlace); };
        notes.List.SelectedIndexChanged += delegate { ShowButton(); };
        notes.List.DoubleClick += delegate { if (go.Enabled && MyCopy == null) Go(); };
        Controls.AddRange(new Control[] { about, find, kind, go, page, ask });
        Say("Huge thanks to veilednet and Strxggle. Backhoe would not be possible without them.", Ui.R(20, 624, 590, 28));
        AcceptButton = go;
        Take(list);
        find.TextChanged += delegate { Refill(); };
        kind.SelectedIndexChanged += delegate { Refill(); };
        LookAgain();
        Refill();
    }

    void LookAgain() { try { here = store.List(); } catch (System.IO.IOException) { } catch (UnauthorizedAccessException) { } }

    void Take(List<CatalogMod> list)
    {
        all = list;
        string keep = kind.SelectedIndex > 0 ? (string)kind.SelectedItem : "";
        kind.Items.Clear();
        kind.Items.Add("All kinds");
        foreach (string t in all.SelectMany(m => m.Tags).Distinct().OrderBy(t => t)) kind.Items.Add(t);
        kind.SelectedIndex = Math.Max(0, kind.Items.IndexOf(keep));
    }

    // The list from GitHub, when it is there.
    public void Use(List<CatalogMod> list)
    {
        if (IsDisposed || list.Select(Print).SequenceEqual(all.Select(Print))) return;
        Take(list);
        Refill();
    }
    static string Print(CatalogMod m) { return m.Id + m.Name + m.By + m.About + m.Page + m.File + m.Sha256 + string.Join(",", m.Tags); }

    public void Use(Dictionary<string, long> counts) { if (IsDisposed) return; downloads = counts; Refill(); }

    CatalogMod Picked { get { int i = notes.List.SelectedIndex; return i >= 0 && i < shown.Count ? shown[i] : null; } }
    ModInfo MyCopy { get { return Picked == null ? null : Picked.Mine(here); } }

    string Side(CatalogMod m)
    {
        long n;
        string count = downloads.TryGetValue(m.Id, out n) && n > 0 ? n.ToString("N0") + (n == 1 ? " download" : " downloads") : "";
        return string.Join("   ", new[] { string.Join(", ", m.Tags), count }.Where(x => x != ""));
    }

    void Refill()
    {
        CatalogMod keep = Picked;
        shown = Catalog.Search(all, find.Text, kind.SelectedIndex > 0 ? (string)kind.SelectedItem : "");
        Fill(shown.Select(m =>
        {
            ModInfo mine = m.Mine(here);
            return new Row { First = m.Name, Side = Side(m), Second = (mine == null ? "" : mine.Works ? "You have it. " : "You have it, turned off. ") + m.About + (m.By == "" ? "" : " By " + m.By + ".") + (m.Loader ? " Runs through the other loader." : ""), Good = true };
        }), shown.Count == 0 ? -1 : Math.Max(0, keep == null ? 0 : shown.FindIndex(m => m.Id == keep.Id)));
        ShowButton();
    }

    void ShowButton()
    {
        CatalogMod m = Picked;
        ModInfo mine = MyCopy;
        page.Enabled = m != null;
        go.Enabled = m != null && (mine == null || mine.CanSwitch);
        go.Text = m == null ? "Pick a mod" : mine != null ? (!mine.CanSwitch ? "You have it" : mine.Works ? "&Turn it off" : "&Turn it on") : m.CanAdd ? "&Add " + m.Name.Replace("&", "&&") : "&Get it from its page";
        about.Show(m == null ? "Pick a mod, then add it." : mine != null ? "You have this one." : m.CanAdd ? "Backhoe can add this one for you." : "Download its .zip there, then drop it on Backhoe.", false);
    }

    void Go()
    {
        CatalogMod m = Picked;
        ModInfo mine = MyCopy;
        if (m == null) return;
        if (mine != null)
        {
            try { store.Switch(mine, !mine.Works); }
            catch (Exception e) { MessageBox.Show(this, "The mod could not be switched.\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            LookAgain();
            Refill();
            return;
        }
        if (!m.CanAdd) { Open(m.Page); return; }
        Wanted = m;
        Close();
    }

    void Open(string link)
    {
        try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); }
        catch (Exception e) { MessageBox.Show(this, "The page could not be opened.\n\n" + link + "\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}

class CrewWindow : NotesWindow
{
    readonly ModStore store;
    readonly string build;
    readonly TextBox theirs;
    readonly Lamp summary = new Lamp();
    readonly JobButton get, match;
    List<CrewLine> lines = new List<CrewLine>();
    public List<string> Wanted;      // folders of mods to fetch, once this window has closed

    public CrewWindow(ModStore store, string build) : base("Share my mods", "Compared with your friend", "Paste a friend's crew code above, then click Compare.", 620, 640, Ui.R(20, 300, 580, 326))
    {
        this.store = store;
        this.build = build;
        Say("Send your friends the mods you have on:", Ui.R(20, 10, 580, 28));
        var code = new JobButton("Copy &crew code", Look.Yellow) { Bounds = Ui.R(20, 40, 186, 52) };
        var list = new JobButton("Copy &list", Look.Dark) { Bounds = Ui.R(217, 40, 186, 52) };
        var save = new JobButton("&Save list", Look.Dark) { Bounds = Ui.R(414, 40, 186, 52) };
        code.Click += delegate { Copy(CrewCode.Make(store.Now()), "Crew code copied. Paste it in your chat."); };
        list.Click += delegate { Copy(CrewCode.List(store.List(), build), "List copied. Paste it in your chat."); };
        save.Click += delegate { Save(); };
        Say("The code is for Backhoe to compare. The list has names, versions and links to read.", Ui.R(20, 94, 590, 28));
        Say("Got a crew code from a friend? Paste it here to see what is different:", Ui.R(20, 136, 580, 28));
        theirs = new TextBox { Multiline = true, BorderStyle = BorderStyle.FixedSingle, Bounds = Ui.R(20, 166, 430, 52), MaxLength = 13000, BackColor = Ui.Paper, ForeColor = Ui.Ink, Font = Ui.Small, AccessibleName = "A friend's crew code" };
        theirs.Enter += delegate { BeginInvoke((Action)theirs.SelectAll); };
        var compare = new JobButton("C&ompare", Look.Dark) { Bounds = Ui.R(462, 166, 138, 52) };
        compare.Click += delegate { Compare(); };
        get = new JobButton("&Get", Look.Yellow) { Bounds = Ui.R(462, 240, 138, 44), Visible = false };
        match = new JobButton("&Use their settings", Look.Yellow) { Bounds = Ui.R(400, 240, 200, 44), Visible = false };
        match.Click += delegate { Match(); };
        get.Click += delegate
        {
            Wanted = lines.Where(l => l.Get && ModUpdates.IsKnown(l.Folder)).Select(l => l.Folder).ToList();
            Close();
        };
        summary.Bounds = Ui.R(20, 241, 576, 40);
        summary.Show("Comparing changes nothing.", false);
        Controls.AddRange(new Control[] { code, list, save, theirs, compare, get, match, summary });
        Fill(new Row[0], -1);
    }

    void Copy(string text, string done)
    {
        try { Clipboard.SetText(text); summary.Show(done, false); }
        catch (System.Runtime.InteropServices.ExternalException) { summary.Show("Another program is using the clipboard. Try again.", true); }
    }

    void Save()
    {
        using (var d = new SaveFileDialog { Title = "Save the list of your mods", Filter = "Text (*.txt)|*.txt", FileName = "Dirt Town mods.txt", AddExtension = true })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try { System.IO.File.WriteAllText(d.FileName, CrewCode.List(store.List(), build)); summary.Show("List saved.", false); }
            catch (Exception e) { MessageBox.Show(this, "The list could not be saved.\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }

    void Match()
    {
        List<CrewLine> change = lines.Where(l => l.Change.Count > 0).ToList();
        string ask = "Use your friend's settings?\n\n" + string.Join("\n", change.Select(l => l.What + ": " + ModSettings.Say(store.Settings(l.Folder), l.Change))) + "\n\nThey count the next time the game starts.";
        if (MessageBox.Show(this, ask, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { foreach (CrewLine l in change) ModSettings.Save(System.IO.Path.Combine(store.ModsFolder, l.Folder), l.Change); }
        catch (Exception e) { MessageBox.Show(this, "The settings could not be saved.\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        Compare();
    }

    public void Paste(string code) { theirs.Text = code; Compare(); }

    void Compare()
    {
        List<CrewMod> crew = CrewCode.Read(theirs.Text);
        lines = crew == null ? new List<CrewLine>() : CrewCode.Compare(crew, store.List(), store.Settings);
        int bad = lines.Count(l => !l.Good), can = lines.Count(l => l.Get && ModUpdates.IsKnown(l.Folder));
        get.Visible = can > 0;
        get.Text = can > 1 ? "&Get " + can : "&Get it";
        int settings = lines.Sum(l => l.Different);
        bool copy = lines.Any(l => l.Change.Count > 0);
        match.Visible = copy;
        match.Left = Ui.S(can > 0 ? 252 : 400);
        summary.Width = Ui.S(can > 0 && copy ? 222 : copy ? 370 : can > 0 ? 432 : 576);
        if (crew == null) summary.Show(theirs.Text.Trim() == "" ? "Paste a friend's code first." : "That is not a whole crew code. Copy it again.", true);
        else summary.Show(crew.Count == 0 ? "Your friend has no mods on." : bad == 0 && settings > 0 ? settings == 1 ? "Same mods. One setting differs." : "Same mods. " + settings + " settings differ." : bad == 0 ? "You match. Ready to play together." : bad == 1 ? "One mod is different." : bad + " mods are different.", bad > 0);
        Fill(lines.Select(l => new Row { First = l.What, Second = l.Why, Good = l.Good }), -1);
    }
}

// Sets of mods to switch between.
class PresetWindow : NotesWindow
{
    readonly PresetStore presets;
    readonly TextBox name;
    readonly Lamp summary = new Lamp();
    readonly JobButton use, delete;
    List<Preset> items = new List<Preset>();

    public PresetWindow(PresetStore presets, bool playing) : base("Presets", "Your presets", "No presets yet. Give this set of mods a name above, then save it.", 620, 560, Ui.R(20, 150, 580, 326))
    {
        this.presets = presets;
        Say("Save the mods that are on now, with their settings:", Ui.R(20, 10, 580, 28));
        name = new TextBox { BorderStyle = BorderStyle.FixedSingle, Bounds = Ui.R(20, 46, 370, 34), MaxLength = 40, BackColor = Ui.Paper, ForeColor = Ui.Ink, Font = Ui.NoteHeading, AccessibleName = "Name for the preset" };
        var save = new JobButton("&Save", Look.Yellow) { Bounds = Ui.R(402, 40, 198, 46) };
        save.Click += delegate { Save(); };
        summary.Bounds = Ui.R(20, 98, 576, 40);
        summary.Show(playing ? "Dirt Town is running. A preset counts the next time it starts." : "A preset counts the next time the game starts.", playing);
        use = new JobButton("&Use this preset", Look.Yellow) { Bounds = Ui.R(20, 490, 380, 54) };
        delete = new JobButton("&Delete", Look.Dark) { Bounds = Ui.R(412, 490, 188, 54) };
        use.Click += delegate { Use(); };
        delete.Click += delegate { Delete(); };
        notes.List.SelectedIndexChanged += delegate { use.Enabled = delete.Enabled = Picked != null; };
        notes.List.DoubleClick += delegate { Use(); };
        Controls.AddRange(new Control[] { name, save, summary, use, delete });
        AcceptButton = save;
        Refill(null);
    }

    Preset Picked { get { int i = notes.List.SelectedIndex; return i >= 0 && i < items.Count ? items[i] : null; } }

    void Refill(string pick)
    {
        try { items = presets.List(); }
        catch (Exception e) { items = new List<Preset>(); summary.Show("The presets could not be read: " + e.Message, true); }
        Fill(items.Select(p => new Row { First = p.Name, Second = Describe(p), Good = true }), Math.Max(0, items.FindIndex(p => p.Name.Equals(pick ?? "", StringComparison.OrdinalIgnoreCase))));
        use.Enabled = delete.Enabled = Picked != null;
    }

    string Describe(Preset p)
    {
        PresetPlan plan = presets.Plan(p.Mods);
        return (plan.Nothing && plan.Missing.Count == 0 ? "In use now. " : "") + (p.Mods.Count == 0 ? "No mods" : string.Join(", ", p.Mods.Select(presets.Say))) +
               (plan.Missing.Count > 0 ? ". Not installed: " + string.Join(", ", plan.Missing) : "");
    }

    void Save()
    {
        string n = name.Text.Trim(), wrong = PresetStore.Problem(n);
        if (wrong != null) { summary.Show(wrong, true); name.Focus(); return; }
        if (presets.Has(n) && MessageBox.Show(this, "Replace the preset \"" + n + "\" with the mods that are on now?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { presets.Save(n); }
        catch (Exception e) { MessageBox.Show(this, "The preset could not be saved.\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        name.Text = "";
        summary.Show("Saved.", false);
        Refill(n);
    }

    void Use()
    {
        Preset p = Picked;
        if (p == null) return;
        PresetPlan plan = presets.Plan(p.Mods);
        if (plan.Nothing) { summary.Show(plan.Missing.Count > 0 ? "Nothing to change. Some of its mods are not installed." : "That one is in use already.", plan.Missing.Count > 0); return; }
        if (MessageBox.Show(this, "Use \"" + p.Name + "\"?\n\n" + string.Join("\n", plan.Words), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { presets.Use(p.Mods); summary.Show("Done. It counts the next time the game starts.", false); }
        catch (Exception e) { MessageBox.Show(this, "The preset could not be used, so your mods were put back as they were.\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        Refill(p.Name);
    }

    void Delete()
    {
        Preset p = Picked;
        if (p == null || MessageBox.Show(this, "Delete the preset \"" + p.Name + "\"?\n\nYour mods stay as they are. The preset goes to the Recycle Bin.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try { presets.Delete(p.Name); summary.Show("Deleted.", false); }
        catch (Exception e) { MessageBox.Show(this, "The preset could not be deleted.\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        Refill(null);
    }
}

// What an update changes, before it is installed. The answer is OK or Cancel.
class NewsWindow : DirtWindow
{
    public NewsWindow(string question, string more, string news, string verb) : base("What is new", 620, 560)
    {
        var top = new Lamp { Bounds = Ui.R(20, 16, 576, 40) };
        top.Show(question, false);
        Say(more, Ui.R(20, 60, 580, 44));
        var paper = new Panel { Bounds = Ui.R(20, 110, 580, 366), BackColor = Ui.Paper, Padding = new Padding(Ui.S(16), Ui.S(12), Ui.S(4), Ui.S(12)) };
        var text = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, BackColor = Ui.Paper, ForeColor = Ui.Ink, Font = Ui.Body, Text = news, AccessibleName = "What is new" };
        paper.Controls.Add(text);
        var yes = new JobButton("&" + verb, Look.Yellow) { Bounds = Ui.R(20, 490, 380, 54) };
        var no = new JobButton("&Not now", Look.Dark) { Bounds = Ui.R(412, 490, 188, 54) };
        yes.Click += delegate { DialogResult = DialogResult.OK; };
        no.Click += delegate { DialogResult = DialogResult.Cancel; };
        Controls.AddRange(new Control[] { yes, no, top, paper });
        AcceptButton = yes;
        Shown += delegate { yes.Focus(); text.Select(0, 0); };
    }
}

// One line per setting: what it is, what it means, and a box or switch to change it.
class SettingsWindow : DirtWindow
{
    readonly string folder;
    readonly List<Setting> settings;
    public Action<Dictionary<string, string>> Keep;     // for settings that are not in a config.ini
    readonly Dictionary<Setting, Control> boxes = new Dictionary<Setting, Control>();
    const int RowHeight = 84, MostRows = 5;

    static int SheetHeight(int count) { return 24 + RowHeight * Math.Min(count, MostRows); }

    public SettingsWindow(ModInfo mod, string folder, List<Setting> settings, bool playing, string top = null, string otherText = null, Action<Form> other = null) : base(mod.Name + " settings", 620, 68 + SheetHeight(settings.Count) + 116)
    {
        this.folder = folder;
        this.settings = settings;
        var lamp = new Lamp { Bounds = Ui.R(20, 16, 580, 40) };
        lamp.Show(top ?? (playing ? "Dirt Town is running. Changes count the next time it starts." : "Changes count the next time the game starts."), playing && top == null);
        Controls.Add(lamp);

        int sheet = SheetHeight(settings.Count);
        var paper = new Panel { Bounds = Ui.R(20, 68, 580, sheet), BackColor = Ui.Paper, AutoScroll = true };
        int width = 580 - (settings.Count > MostRows ? 20 : 0);
        for (int i = 0; i < settings.Count; i++)
        {
            Setting s = settings[i];
            int y = 12 + i * RowHeight;
            paper.Controls.Add(new Label { Text = s.Label, Bounds = Ui.R(18, y + 4, width - 200, 24), Font = Ui.NoteTitle, ForeColor = Ui.Ink, UseMnemonic = false, AutoEllipsis = true });
            string range = s.Kind == SettingKind.Number && s.Min > -1000000 && s.Max < 1000000 ? s.Min + " to " + s.Max + ". " : "";
            paper.Controls.Add(new Label { Text = range + s.Help, Bounds = Ui.R(18, y + 30, width - 200, 50), Font = Ui.Small, ForeColor = Ui.FadedInk, UseMnemonic = false, AutoEllipsis = true });
            Control box = Box(s);
            box.Bounds = Ui.R(width - 162, y + 20, 144, 36);
            box.AccessibleName = s.Label;
            box.AccessibleDescription = range + s.Help;
            paper.Controls.Add(box);
            boxes[s] = box;
            Put(s, s.Value);
        }
        Controls.Add(paper);

        int below = 68 + sheet + 14;
        var save = new JobButton("&Save", Look.Yellow) { Bounds = Ui.R(20, below, 284, 54) };
        var cancel = new JobButton("&Cancel", Look.Dark) { Bounds = Ui.R(316, below, 284, 54) };
        save.Click += delegate { Save(); };
        cancel.Click += delegate { Close(); };
        var normal = new JobButton("&Back to the mod's own settings", Look.Quiet) { Bounds = Ui.R(20, below + 62, 300, 32), Visible = settings.Any(s => s.Default != null) };
        normal.Click += delegate { foreach (Setting s in settings) if (s.Default != null) Put(s, s.Default); };
        Controls.AddRange(new Control[] { save, cancel, normal });
        if (other != null)
        {
            var more = new JobButton(otherText, Look.Quiet) { Bounds = Ui.R(320, below + 62, 280, 32), TextAlign = ContentAlignment.MiddleRight };
            more.Click += delegate { other(this); };
            Controls.Add(more);
        }
        AcceptButton = save;
    }

    static Control Box(Setting s)
    {
        if (s.Kind == SettingKind.Switch) return new CheckBox { Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter, FlatStyle = FlatStyle.Flat, Font = Ui.BodyBold, ForeColor = Ui.Ink };
        if (s.Kind == SettingKind.Text) return new TextBox { Font = Ui.NoteHeading, MaxLength = s.Most, ForeColor = Ui.Ink };
        return new NumericUpDown { Font = Ui.NoteHeading, Minimum = s.Min, Maximum = s.Max, TextAlign = HorizontalAlignment.Center, ForeColor = Ui.Ink };
    }

    void Put(Setting s, string value)
    {
        Control c = boxes[s];
        int n;
        bool number = int.TryParse(value, out n);
        var check = c as CheckBox;
        var spin = c as NumericUpDown;
        if (check != null)
        {
            check.CheckedChanged -= ShowSwitch;
            check.CheckedChanged += ShowSwitch;
            check.Checked = number && n != 0;
            ShowSwitch(check, null);
        }
        else if (spin != null) spin.Value = Math.Max(s.Min, Math.Min(s.Max, number ? n : Math.Max(s.Min, 0)));
        else c.Text = value;
    }

    static void ShowSwitch(object o, EventArgs e)
    {
        var c = (CheckBox)o;
        c.Text = c.Checked ? "On" : "Off";
        c.BackColor = c.FlatAppearance.CheckedBackColor = c.FlatAppearance.MouseOverBackColor = c.Checked ? Color.FromArgb(122, 200, 82) : Color.FromArgb(205, 195, 170);
    }

    string Get(Setting s)
    {
        var check = boxes[s] as CheckBox;
        var spin = boxes[s] as NumericUpDown;
        return check != null ? (check.Checked ? "1" : "0") : spin != null ? ((int)spin.Value).ToString(System.Globalization.CultureInfo.InvariantCulture) : boxes[s].Text.Trim();
    }

    void Save()
    {
        try
        {
            var changed = settings.Where(s => Get(s) != s.Value).ToDictionary(s => s.Key, s => Get(s));
            if (changed.Count > 0) { if (Keep != null) Keep(changed); else ModSettings.Save(folder, changed); }
            Close();
        }
        catch (Exception e) { MessageBox.Show(this, "The settings could not be saved. Nothing was changed.\n\n" + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
