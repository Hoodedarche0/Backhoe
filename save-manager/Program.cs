// Save Manager for Dirt Town: one window, one button to back up, one to restore.
//
// For tests and scripts:  --backup | --restore <backup name> | --delete <backup name> | --screenshot <file.png>
// Exit codes: 0 done, 1 refused or failed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("Dirt Town Save Manager")]
[assembly: AssemblyProduct("Mod Loader for Dirt Town")]
[assembly: AssemblyCompany("Corwin Pebblewick")]
[assembly: AssemblyVersion("0.5.0.0")]

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        bool first;
        using (var one = new Mutex(true, "DirtTownSaveManager", out first))
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (!first)
            {
                if (args.Length == 0) MessageBox.Show("Save Manager is already open.", MainWindow.Title);
                return 1;
            }
            var store = new SaveStore();
            try
            {
                store.Recover();
                if (args.Length > 0) return Command(store, args);
            }
            catch (Exception e)
            {
                if (args.Length > 0) { Console.Error.WriteLine(e.Message); return 1; }
                MessageBox.Show("An earlier restore could not be finished yet. Close other programs and try again.\n\n" + e.Message,
                                MainWindow.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }
            Application.Run(new MainWindow(store));
            GC.KeepAlive(one);
            return 0;
        }
    }

    static int Command(SaveStore store, string[] args)
    {
        if (args[0] == "--backup") { store.MakeBackup(); return 0; }
        if ((args[0] == "--restore" || args[0] == "--delete") && args.Length == 2)
        {
            Backup b = store.List().FirstOrDefault(x => Path.GetFileName(x.Path) == args[1]);
            if (b == null) return 1;
            if (args[0] == "--delete") store.Delete(b); else store.Restore(b);
            return 0;
        }
        if (args[0] == "--screenshot" && args.Length == 2)
        {
            using (var w = new MainWindow(store))
            {
                w.Show();
                Application.DoEvents();
                using (var image = new Bitmap(w.Width, w.Height))
                {
                    w.DrawToBitmap(image, new Rectangle(0, 0, w.Width, w.Height));
                    image.Save(args[1]);
                }
            }
            return 0;
        }
        return 1;
    }
}

class MainWindow : Form
{
    public const string Title = "Dirt Town Save Manager";
    static readonly Color Green = Color.FromArgb(27, 110, 60), Blue = Color.FromArgb(29, 84, 140), Grey = Color.FromArgb(200, 200, 200);

    readonly SaveStore store;
    readonly Button backUp, restore, delete;
    readonly ListBox list = new ListBox();
    readonly Label status = new Label(), empty = new Label();
    readonly ProgressBar busyBar = new ProgressBar();
    readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer();
    List<Backup> items = new List<Backup>();
    bool busy, gameRunning;
    string note;

    public MainWindow(SaveStore s)
    {
        store = s;
        Text = Title;
        Font = new Font("Segoe UI", 10F);
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(560, 560);
        MinimumSize = new Size(480, 520);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        MaximizeBox = false;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        backUp = BigButton("&Back up my saves now", Green);
        restore = BigButton("&Restore the selected backup", Blue);
        backUp.Click += async delegate { await BackUp(); };
        restore.Click += async delegate { await RestoreSelected(); };

        // Small and plain, so it is not mistaken for the two main buttons.
        delete = new Button { Text = "&Delete the selected backup", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, 4, 0, 0), Padding = new Padding(6, 2, 6, 2) };
        delete.Click += async delegate { await DeleteSelected(); };

        list.Dock = DockStyle.Fill;
        list.IntegralHeight = false;
        list.DrawMode = DrawMode.OwnerDrawFixed;
        list.ItemHeight = 46;
        list.BorderStyle = BorderStyle.FixedSingle;
        list.AccessibleName = "Your backups";
        list.DrawItem += DrawRow;
        list.SelectedIndexChanged += delegate { UpdateState(); };
        list.KeyDown += async delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Delete && delete.Enabled) await DeleteSelected(); };

        empty.Text = "No backups yet. Click the green button to make your first one.";
        empty.TextAlign = ContentAlignment.MiddleCenter;
        empty.Dock = DockStyle.Fill;
        var middle = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        middle.Controls.Add(empty);
        middle.Controls.Add(list);

        status.Dock = DockStyle.Fill;
        status.AutoSize = false;
        status.Height = 52;
        status.Margin = new Padding(0);
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Padding = new Padding(8, 0, 8, 0);

        busyBar.Style = ProgressBarStyle.Marquee;
        busyBar.Dock = DockStyle.Fill;
        busyBar.Height = 6;
        busyBar.Margin = new Padding(0, 4, 0, 0);
        busyBar.Visible = false;

        var open = new LinkLabel { Text = "Open the backup folder", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 0, 0) };
        open.LinkClicked += delegate { OpenFolder(); };

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, AutoSize = true, Margin = new Padding(0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.Controls.Add(open, 0, 0);
        bottom.Controls.Add(delete, 1, 0);

        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(16) };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Control[] rows = { status, busyBar, backUp, Heading("Your backups, newest first"), middle, restore, bottom };
        for (int i = 0; i < rows.Length; i++)
        {
            page.RowStyles.Add(rows[i] == middle ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            page.Controls.Add(rows[i], 0, i);
        }
        Controls.Add(page);

        FormClosing += delegate(object o, FormClosingEventArgs e)
        {
            if (!busy || e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true;
            Say("Please wait. This window can be closed when it is finished.", MessageBoxIcon.Information);
        };
        watch.Interval = 1000;
        watch.Tick += delegate { UpdateState(); };
        watch.Start();
        Reload(null);
    }

    static Button BigButton(string text, Color color)
    {
        var b = new Button
        {
            Text = text, Dock = DockStyle.Fill, Height = 58, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = color,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold), Margin = new Padding(0, 8, 0, 4), Cursor = Cursors.Hand, UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = 0;
        b.EnabledChanged += delegate { b.BackColor = b.Enabled ? color : Grey; };
        return b;
    }
    static Label Heading(string text)
    {
        return new Label { Text = text, AutoSize = true, Font = new Font("Segoe UI", 10F, FontStyle.Bold), Margin = new Padding(0, 10, 0, 4) };
    }

    // ---- the two buttons ----------------------------------------------------
    async Task BackUp()
    {
        Backup made = null;
        if (!await Work("Backing up your saves...", delegate { made = store.MakeBackup(); })) return;
        note = "Done. Your saves are backed up.";
        Reload(made.Path);
    }

    async Task RestoreSelected()
    {
        if (list.SelectedIndex < 0) return;
        Backup b = items[list.SelectedIndex];
        string ask = "Go back to your saves from " + When(b.When) + "?\n\n" +
                     "Your current saves are backed up first, so you can undo this.";
        if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        Backup safety = null;
        bool ok = await Work("Restoring your saves. Do not start the game yet...", delegate { safety = store.Restore(b); });
        if (ok) note = "Done. Your saves are back to " + When(b.When) + ".";
        Reload(b.Path);
        if (!ok) return;
        Say("Your saves are back to " + When(b.When) + ". You can start Dirt Town now.\n\n" +
            "If Steam asks which saves to keep, choose the ones on this PC." +
            (safety == null ? "" : "\n\nChanged your mind? Restore the backup marked \"Before a restore\"."), MessageBoxIcon.Information);
    }

    async Task DeleteSelected()
    {
        if (list.SelectedIndex < 0) return;
        Backup b = items[list.SelectedIndex];
        string ask = "Delete the backup from " + When(b.When) + "?\n\n" +
                     (items.Count == 1 ? "This is your ONLY backup.\n\n" : "") +
                     "Your current saves are not touched. The backup goes to the Recycle Bin.";
        if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        if (await Work("Deleting the backup...", delegate { store.Delete(b); })) note = "Done. The backup is in the Recycle Bin.";
        Reload(null);
    }

    async Task<bool> Work(string what, Action job)
    {
        busy = true;
        note = what;
        busyBar.Visible = true;
        UpdateState();
        string problem = null;
        try { await Task.Run(job); }
        catch (Exception e) { problem = e is SaveException ? e.Message : "Something went wrong.\n\n" + e.Message; }
        busy = false;
        note = null;
        busyBar.Visible = false;
        UpdateState();
        if (problem == null) return true;
        Say(problem, MessageBoxIcon.Warning);
        return false;
    }

    // ---- what is on screen --------------------------------------------------
    void Reload(string select)
    {
        try { items = store.List(); }
        catch (Exception e) { items = new List<Backup>(); note = "Your backups could not be read: " + e.Message; }
        list.BeginUpdate();
        list.Items.Clear();
        foreach (Backup b in items) list.Items.Add(When(b.When) + ", " + Details(b));
        int pick = items.FindIndex(b => b.Path == select);
        if (pick < 0) pick = items.FindIndex(b => !b.BeforeRestore);
        if (pick < 0 && items.Count > 0) pick = 0;
        list.SelectedIndex = pick;
        list.EndUpdate();
        list.Visible = items.Count > 0;
        empty.Visible = items.Count == 0;
        UpdateState();
    }

    void UpdateState()
    {
        gameRunning = SaveStore.GameIsRunning();
        bool ready = !busy && !gameRunning;
        backUp.Enabled = ready;
        restore.Enabled = ready && list.SelectedIndex >= 0;
        delete.Enabled = !busy && list.SelectedIndex >= 0;    // safe while the game runs: it never reads backups
        list.Enabled = !busy;
        status.Text = busy ? note : gameRunning ? "Dirt Town is running. Close the game to back up or restore." : note ?? "Ready. Dirt Town is closed.";
        status.BackColor = gameRunning && !busy ? Color.FromArgb(255, 236, 179) : Color.FromArgb(232, 243, 235);
        status.ForeColor = Color.Black;
    }

    void DrawRow(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= items.Count) return;
        Backup b = items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using (var back = new SolidBrush(selected ? Blue : list.BackColor)) e.Graphics.FillRectangle(back, e.Bounds);
        Color ink = selected ? Color.White : Color.Black;
        int half = e.Bounds.Height / 2;
        var top = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 2, e.Bounds.Width - 16, half);
        var bottom = new Rectangle(top.X, e.Bounds.Y + half, top.Width, half - 2);
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        using (var bold = new Font(Font, FontStyle.Bold)) TextRenderer.DrawText(e.Graphics, When(b.When), bold, top, ink, flags);
        TextRenderer.DrawText(e.Graphics, Details(b), Font, bottom, selected ? Color.White : Color.FromArgb(80, 80, 80), flags);
        e.DrawFocusRectangle();
    }

    static string When(DateTime t)
    {
        string day = t.Date == DateTime.Today ? "Today" : t.Date == DateTime.Today.AddDays(-1) ? "Yesterday" : t.ToString("D");
        return day + " at " + t.ToString("T");
    }
    static string Details(Backup b)
    {
        string size = b.Bytes >= 1 << 20 ? (b.Bytes / 1048576.0).ToString("0.#") + " MB" : Math.Max(1, b.Bytes / 1024) + " KB";
        return (b.BeforeRestore ? "Before a restore, made automatically. " : "") + b.Files + (b.Files == 1 ? " file, " : " files, ") + size;
    }

    void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(store.BackupFolder);
            Process.Start(new ProcessStartInfo(store.BackupFolder) { UseShellExecute = true });
        }
        catch (Exception e) { Say("The folder could not be opened.\n\n" + e.Message, MessageBoxIcon.Warning); }
    }
    void Say(string text, MessageBoxIcon icon) { MessageBox.Show(this, text, Title, MessageBoxButtons.OK, icon); }
}
