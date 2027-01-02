// The Backhoe window. Saves: back up, restore, delete. Mods: what is installed, on or off.
// Along the bottom: this version, and the next one when there is one.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

class MainWindow : Form
{
    public const string Title = "Backhoe Mod Manager";
    const int W = 680, H = 690;    // everything below is laid out for this size, then scaled

    readonly SaveStore store;
    readonly ModStore mods = new ModStore();
    readonly Bitmap backdrop;
    readonly BeltSlot savesTab, modsTab;
    readonly Panel savesPage = new Page(), modsPage = new Page();
    readonly Lamp status = new Lamp(), modStatus = new Lamp();
    readonly Notes backups, installed;
    readonly ListBox list, modList;
    readonly Notes inGame;                              // the mods Dirt Town looks after by itself
    readonly JobButton showGame, showMine, steamPage, refreshGame;
    List<GameMod> gameMods = new List<GameMod>();
    readonly JobButton backUp, restore, delete, openMods, allMods, addMod, getMods, preset, crew, health, remove, refreshSaves, refreshMods, showMe, play, updateMods, update, updateSwitch;
    readonly Label versionLine;
    Release newer;
    readonly Timer watch = new Timer(), roll = new Timer();
    List<Backup> items = new List<Backup>();
    List<ModInfo> modItems = new List<ModInfo>();
    bool busy, gameRunning;
    DateTime starting = DateTime.MinValue;     // Steam was asked to start the game, and it is not up yet
    string note, loaderNote = "";
    bool loaderWarn, loaderGone;
    float wheelAt = -20;
    string gameBuild;      // null until it has been looked up
    List<ModUpdate> newerMods = new List<ModUpdate>();

    class Page : Panel { public Page() { DoubleBuffered = true; BackColor = Color.Transparent; } }

    public MainWindow(SaveStore s, bool fixedScale)
    {
        store = s;
        if (!fixedScale)
        {
            using (Graphics g = CreateGraphics()) Ui.Scale = g.DpiX / 96f;
            // Fit small screens too.
            Ui.Scale = Math.Min(Ui.Scale, (Screen.PrimaryScreen.WorkingArea.Height - 48) / (float)H);
        }
        Ui.MakeFonts();
        Text = Title;
        Font = Ui.Body;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new Size(Ui.S(W), Ui.S(H));
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        backdrop = new Bitmap(ClientSize.Width, ClientSize.Height);
        using (var art = new Bitmap(Assembly.GetExecutingAssembly().GetManifestResourceStream("backdrop.png")))
        using (Graphics g = Graphics.FromImage(backdrop))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(art, new Rectangle(Point.Empty, ClientSize));
        }

        // ---- the tool belt
        var belt = new Belt { Bounds = Ui.R(180, 131, 320, 46) };
        savesTab = new BeltSlot("&Saves", false) { Bounds = Ui.R(6, 5, 153, 36), Checked = true };
        modsTab = new BeltSlot("&Mods", true) { Bounds = Ui.R(161, 5, 153, 36) };
        savesTab.CheckedChanged += delegate { ShowPage(); };
        belt.Controls.Add(savesTab);
        belt.Controls.Add(modsTab);

        // ---- play, beside the belt so both tabs have it
        play = new JobButton("&Play", Look.Yellow) { Bounds = Ui.R(520, 130, 136, 49) };
        play.Click += async delegate { await Play(); };

        // ---- saves
        backUp = new JobButton("&Back up my saves now", Look.Yellow) { Bounds = Ui.R(24, 48, 632, 54) };
        backups = new Notes("Your backups, newest first", "No backups yet. Click the yellow button to make your first one.", Ui.R(24, 112, 636, 226), 46);
        list = backups.List;
        restore = new JobButton("&Restore the selected backup", Look.Dark) { Bounds = Ui.R(24, 346, 632, 54) };
        var open = new JobButton("&Open the backup folder", Look.Quiet) { Bounds = Ui.R(24, 408, 200, 32) };
        delete = new JobButton("&Delete the selected backup", Look.Quiet) { Bounds = Ui.R(436, 408, 220, 32), TextAlign = ContentAlignment.MiddleRight };
        status.Bounds = Ui.R(24, 0, 632, 40);
        backUp.Click += async delegate { await BackUp(); };
        restore.Click += async delegate { await RestoreSelected(); };
        delete.Click += async delegate { await DeleteSelected(); };
        open.Click += delegate { OpenFolder(store.BackupFolder); };
        list.DrawItem += DrawBackup;
        list.SelectedIndexChanged += delegate { UpdateState(); };
        list.KeyDown += async delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Delete && delete.Enabled) await DeleteSelected(); };
        refreshSaves = new JobButton("Re&fresh", Look.Dark) { Bounds = Ui.R(522, 2, 100, 32) };
        refreshSaves.Click += async delegate { await RefreshSaves(); };
        backups.Controls.Add(refreshSaves);
        savesPage.Controls.AddRange(new Control[] { status, backUp, backups, restore, open, delete });

        // ---- mods
        installed = new Notes("Installed mods", "No mods yet. Click Discover, or drop a mod's zip here.", Ui.R(24, 48, 636, 290), 58);
        modList = installed.List;
        addMod = new JobButton("&Add a mod", Look.Yellow) { Bounds = Ui.R(24, 346, 150, 54) };
        getMods = new JobButton("&Discover", Look.Dark) { Bounds = Ui.R(185, 346, 150, 54) };
        getMods.Click += async delegate { await GetMods(); };
        preset = new JobButton("Pr&esets", Look.Dark) { Bounds = Ui.R(346, 346, 150, 54) };
        crew = new JobButton("S&hare mods", Look.Dark) { Bounds = Ui.R(507, 346, 149, 54) };
        preset.Click += delegate { using (var w = new PresetWindow(new PresetStore(mods), gameRunning)) w.ShowDialog(this); ReloadMods(); };
        openMods = new JobButton("&Open the folder", Look.Quiet) { Bounds = Ui.R(24, 408, 142, 32) };
        allMods = new JobButton("T&urn all off", Look.Quiet) { Bounds = Ui.R(172, 408, 150, 32), TextAlign = ContentAlignment.MiddleCenter };
        allMods.Click += delegate { SwitchAll(); };
        health = new JobButton("&Health check", Look.Quiet) { Bounds = Ui.R(532, 408, 124, 32), TextAlign = ContentAlignment.MiddleRight };
        showMe = new JobButton("Show me", Look.Yellow) { Bounds = Ui.R(526, 0, 130, 42), Visible = false };
        modStatus.Bounds = Ui.R(24, 0, 632, 40);
        addMod.Click += async delegate { await PickMods(); };
        updateMods = new JobButton("", Look.Yellow) { Bounds = Ui.R(346, 2, 164, 32), Visible = false };
        updateMods.Click += async delegate { await UpdateMods(newerMods.ToList(), "Update"); };
        remove = new JobButton("&Remove the selected mod", Look.Quiet) { Bounds = Ui.R(328, 408, 198, 32), TextAlign = ContentAlignment.MiddleCenter };
        remove.Click += async delegate { await RemoveSelected(); };
        modList.SelectedIndexChanged += delegate { UpdateState(); };
        crew.Click += async delegate
        {
            List<string> wanted;
            using (var w = new CrewWindow(mods, gameBuild)) { w.ShowDialog(this); wanted = w.Wanted; }
            if (wanted == null) return;
            var get = new List<ModUpdate>();
            if (!await Work("Asking GitHub...", delegate { foreach (string f in wanted) { ModUpdate u = ModUpdates.Find(f); if (u != null) get.Add(u); } })) return;
            await UpdateMods(get, "Get");
            ReloadMods();
        };
        health.Click += delegate { ShowHealth(); };
        showMe.Click += async delegate { if (loaderGone) await Repair(); else ShowHealth(); };
        // A zip can be dropped anywhere on the window.
        AllowDrop = true;
        DragEnter += delegate(object o, DragEventArgs e) { e.Effect = !busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; };
        DragDrop += delegate(object o, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            // Let go of Explorer first: it waits until this is done.
            if (files != null) BeginInvoke((Action)(async () => { modsTab.Checked = true; Activate(); await AddMods(files); }));
        };
        openMods.Click += delegate
        {
            string game = inGame.Visible ? GameMods.Folder() : null, own = game == null ? null : Path.Combine(game, "mods");
            OpenFolder(own == null ? mods.ModsFolder : Directory.Exists(own) ? own : game);
        };
        modList.DrawItem += DrawMod;
        modList.MouseMove += delegate(object o, MouseEventArgs e) { modList.Cursor = SwitchUnder(e.Location) >= 0 || SettingsUnder(e.Location) >= 0 ? Cursors.Hand : Cursors.Default; };
        modList.MouseUp += delegate(object o, MouseEventArgs e) { if (e.Button != MouseButtons.Left) return;
            int i = SwitchUnder(e.Location), row = SettingsUnder(e.Location);
            if (i >= 0) Flip(i); else if (row >= 0) ChangeSettings(row);
        };
        modList.KeyDown += delegate(object o, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.S && modList.SelectedIndex >= 0) { e.Handled = e.SuppressKeyPress = true; ChangeSettings(modList.SelectedIndex); return; }
            if (e.KeyCode == Keys.Delete && remove.Enabled) { e.Handled = true; BeginInvoke((Action)(async () => await RemoveSelected())); return; }
            if (e.KeyCode != Keys.Space && e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            Flip(modList.SelectedIndex);
        };
        modsPage.Controls.AddRange(new Control[] { showMe, modStatus, installed, addMod, getMods, preset, crew, openMods, allMods, remove, health });
        installed.Controls.Add(updateMods);
        refreshMods = new JobButton("Re&fresh", Look.Dark) { Bounds = Ui.R(522, 2, 100, 32) };
        refreshMods.Click += async delegate { await RefreshMods(); };
        installed.Controls.Add(refreshMods);

        // ---- the ones from Steam, on a second sheet in the same place
        inGame = new Notes("In the game", "No Steam mods yet. Subscribe to one on the Steam Workshop.", installed.Bounds, 58) { Visible = false };
        showGame = new JobButton("S&team mods", Look.Dark) { Bounds = Ui.R(196, 2, 138, 32) };
        showMine = new JobButton("&My mods", Look.Dark) { Bounds = Ui.R(196, 2, 138, 32) };
        steamPage = new JobButton("Open its &page", Look.Dark) { Bounds = Ui.R(346, 2, 164, 32), Enabled = false };
        refreshGame = new JobButton("Re&fresh", Look.Dark) { Bounds = Ui.R(522, 2, 100, 32) };
        showGame.Click += delegate { ShowGameMods(true); };
        showMine.Click += delegate { ShowGameMods(false); };
        refreshGame.Click += delegate { ReloadGameMods(); };
        steamPage.Click += delegate { OpenSteamPage(); };
        inGame.List.DrawItem += DrawGameMod;
        inGame.List.SelectedIndexChanged += delegate { UpdateState(); };
        inGame.List.DoubleClick += delegate { OpenSteamPage(); };
        inGame.Controls.AddRange(new Control[] { showMine, steamPage, refreshGame });
        installed.Controls.Add(showGame);
        modsPage.Controls.Add(inGame);

        savesPage.Bounds = modsPage.Bounds = Ui.R(0, 188, W, 446);
        // ---- updates
        versionLine = new Label { Bounds = Ui.R(24, 646, 400, 32), Font = Ui.Body, ForeColor = Ui.Dust, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft };
        updateSwitch = new JobButton("", Look.Quiet) { Bounds = Ui.R(426, 646, 230, 32), TextAlign = ContentAlignment.MiddleRight };
        update = new JobButton("", Look.Yellow) { Bounds = Ui.R(24, 636, 632, 48), Visible = false };
        updateSwitch.Click += async delegate { await SwitchUpdates(); };
        update.Click += async delegate { await InstallUpdate(); };
        ShowVersion(fixedScale ? "It is the newest." : "");
        if (!fixedScale) Shown += async delegate
        {
            try { gameBuild = await Task.Run(() => mods.GameFound ? mods.GameBuild() : null); ReloadMods(true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        };
        if (!fixedScale) Shown += async delegate { if (Updater.Enabled) await LookForUpdate(); };
        Controls.AddRange(new Control[] { belt, play, savesPage, modsPage, update, versionLine, updateSwitch });

        FormClosing += delegate(object o, FormClosingEventArgs e)
        {
            if (!busy || e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true;
            Say("Please wait. This window can be closed when it is finished.", MessageBoxIcon.Information);
        };
        watch.Interval = 1000;
        watch.Tick += delegate { UpdateState(); };
        watch.Start();
        // While it works, a wheel rolls along the tracks.
        roll.Interval = 30;
        roll.Tick += delegate { wheelAt = wheelAt > W + 20 ? -20 : wheelAt + 5; Invalidate(Tracks); };
        // Look again whenever the person comes back, for example after adding a mod in Explorer.
        Activated += delegate { ReloadMods(true); if (!busy) Reload(Selected, true); };
        ShowPage();
        Reload(null);
        ReloadMods();
    }

    // For pictures of the window.
    public void Pose(string how)
    {
        if (how == "mods" || how == "mod-updates" || how == "steam") modsTab.Checked = true;
        if (how == "steam") ShowGameMods(true);
        if (how == "mod-updates")
        {
            newerMods.Add(new ModUpdate { Folder = "test-mod", Name = "Test Mod", Release = new Release { Version = new Version(2, 0, 0) } });
            ReloadMods();
        }
        if (how == "no-loader") { modsTab.Checked = true; loaderNote = "Another mod loader took Backhoe's place."; loaderWarn = loaderGone = true; UpdateState(); }
        if (how == "refresh") { modsTab.Checked = true; Tell("New: Big Crew. Changed: Powder Monkey."); }
        if (how == "starting") { starting = DateTime.UtcNow; UpdateState(); }
        if (how == "update") { newer = new Release { Version = new Version(1, 0, 0) }; ShowVersion(""); }
        if (how == "busy") { busy = true; note = "Backing up your saves..."; wheelAt = 120; UpdateState(); Refresh(); }
    }

    // ---- updates ------------------------------------------------------------
    void ShowVersion(string more)
    {
        versionLine.Text = "Version " + Updater.Current + ". " + more;
        updateSwitch.Text = Updater.Enabled ? "&Turn off update checks" : "&Turn on update checks";
        update.Visible = newer != null;
        versionLine.Visible = updateSwitch.Visible = newer == null;
        if (newer != null) update.Text = "&Update to version " + newer.Version;
    }

    // Runs by itself when the window opens. A failed check is one quiet line, never a pop-up.
    async Task LookForUpdate()
    {
        ShowVersion("Looking for a newer one...");
        string more = "It is the newest.";
        Task looking = LookForModUpdates();
        try { newer = await Task.Run(() => Updater.Check()); }
        catch (Exception) { more = "Could not check for a newer one."; }
        if (IsDisposed) return;
        ShowVersion(more);
        await looking;
    }

    // Quiet too. A mod whose page cannot be read is simply not mentioned.
    async Task LookForModUpdates()
    {
        List<ModInfo> now = modItems;
        List<ModUpdate> found = await Task.Run(() => ModUpdates.Check(now, null));
        if (IsDisposed) return;
        newerMods = found;
        ReloadMods(true);
    }

    async Task UpdateMods(List<ModUpdate> list, string verb)
    {
        if (busy || list.Count == 0) return;
        if (gameRunning || starting != DateTime.MinValue) { Say("Dirt Town is running. Close the game first.", MessageBoxIcon.Information); return; }
        string names = string.Join(", ", list.Select(u => u.Name + " " + u.Release.Version));
        if (verb == "Update")
        {
            var news = new List<string>();
            foreach (ModUpdate u in list)
            {
                ModUpdate one = u;
                ModInfo now = modItems.FirstOrDefault(m => m.Folder == one.Folder);
                Version from;
                if (now == null || !Version.TryParse(now.Version, out from)) from = new Version(0, 0, 0);
                string text = await News(ModUpdates.RepoOf(one), from, one.Release.Version);
                news.Add(list.Count == 1 ? text : one.Name + "\r\n\r\n" + text);
            }
            if (!Ask(list.Count == 1 ? names + " is ready." : list.Count + " mods have a newer version.", "From " + string.Join(", ", list.Select(u => "github.com/" + ModUpdates.RepoOf(u))) + ". Your settings are kept.",
                     string.Join("\r\n\r\n--------\r\n\r\n", news), verb)) return;
        }
        else
        {
            string ask = verb + " " + names + " from GitHub?\n\n" + string.Join("\n", list.Select(u => "github.com/" + ModUpdates.RepoOf(u)));
            if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        }
        foreach (ModUpdate u in list)
        {
            ModUpdate one = u;
            if (await Work("Downloading " + one.Name + "...", delegate { ModUpdates.Install(one, mods, gameBuild); })) newerMods.RemoveAll(n => n.Folder == one.Folder);
        }
        ReloadMods();
    }

    // Never stops an update: without an answer from GitHub it says so.
    async Task<string> News(string repo, Version from, Version to)
    {
        string text = null;
        await Work("Reading what is new...", delegate { try { text = Updater.Notes(repo, from, to); } catch (Exception) { } });
        return string.IsNullOrEmpty(text) ? "The notes could not be read right now. They are at github.com/" + repo + "/releases" : text;
    }

    bool Ask(string question, string more, string news, string verb)
    {
        using (var w = new NewsWindow(question, more, news, verb)) return w.ShowDialog(this) == DialogResult.OK;
    }

    async Task SwitchUpdates()
    {
        bool on = !Updater.Enabled;
        try { Updater.Enabled = on; }
        catch (Exception e) { Say("The setting could not be saved.\n\n" + e.Message, MessageBoxIcon.Warning); return; }
        if (on) await LookForUpdate(); else { ShowVersion("Update checks are off."); newerMods.Clear(); ReloadMods(); }
    }

    async Task InstallUpdate()
    {
        if (newer == null) return;
        if (SaveStore.GameIsRunning()) { Say("Dirt Town is running. Close the game, then update.", MessageBoxIcon.Information); return; }
        string news = await News(Updater.Repo, Updater.Current, newer.Version);
        if (!Ask("Backhoe " + newer.Version + " is ready. You have " + Updater.Current + ".", "This window closes, your saves are backed up, and Backhoe opens again. Your mods stay as they are.", news, "Update")) return;
        if (await Work("Downloading the update...", delegate { Updater.Install(newer); })) Close();
    }

    void ShowPage()
    {
        said = null;
        savesPage.Visible = savesTab.Checked;
        modsPage.Visible = !savesTab.Checked;
        if (modsPage.Visible) ReloadMods(true);
    }

    Rectangle Tracks { get { return Ui.R(0, 126, W, 58); } }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (backdrop == null) { base.OnPaintBackground(e); return; }
        e.Graphics.DrawImageUnscaled(backdrop, 0, 0);
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        Ui.Text(e.Graphics, "Backhoe", Ui.TitleFont, Ui.R(24, 14, 380, 50), Color.FromArgb(52, 34, 20), flags);
        Ui.Text(e.Graphics, "Mod manager for Dirt Town", Ui.SubTitle, Ui.R(27, 60, 300, 24), Color.FromArgb(52, 34, 20), flags);
        if (busy) Ui.Wheel(e.Graphics, Ui.S(wheelAt), Ui.S(154), Ui.S(20), wheelAt * 57.3f / 20, true);
    }

    // ---- looking again --------------------------------------------------------
    // The lists also look again by themselves. The buttons say what is different since the last time, and
    // ask GitHub about updates too. F5 does the same.
    Snapshot seenMods, seenBackups;
    string said;
    DateTime saidUntil, asked = DateTime.UtcNow;
    bool looking;

    string Selected { get { int i = list.SelectedIndex; return i >= 0 && i < items.Count ? items[i].Path : null; } }

    void Tell(string text)
    {
        said = text;
        saidUntil = DateTime.UtcNow.AddSeconds(10);
        UpdateState();
    }

    async Task RefreshSaves()
    {
        if (busy) return;
        Snapshot before = seenBackups;
        bool? same = null;
        if (!await Work("Looking at your saves...", delegate { same = store.BackedUp(); })) return;
        note = null;
        Reload(Selected);
        Tell(Changes.InBackups(before, seenBackups, same));
    }

    async Task RefreshMods()
    {
        if (busy || looking) return;
        Snapshot before = seenMods;
        ReloadMods();
        Tell(Changes.InMods(before, seenMods));
        // GitHub allows only so many questions an hour.
        if (!Updater.Enabled || (DateTime.UtcNow - asked).TotalSeconds < 60) return;
        asked = DateTime.UtcNow;
        looking = true;
        try { await LookForUpdate(); } finally { looking = false; }
    }

    protected override bool ProcessCmdKey(ref Message m, Keys key)
    {
        if (key != Keys.F5) return base.ProcessCmdKey(ref m, key);
        if (modsPage.Visible) refreshMods.PerformClick(); else refreshSaves.PerformClick();
        return true;
    }

    // ---- playing --------------------------------------------------------------
    async Task Play()
    {
        if (busy || !mods.GameFound) return;
        // Without the loader the game runs, but the mods do nothing, and nothing in the game says so.
        ReloadMods(true);
        if (loaderGone && modItems.Any(m => m.Works))
        {
            DialogResult answer = MessageBox.Show(this, loaderNote + "\n\nYour Backhoe mods will do nothing.\n\nPut Backhoe back before playing?" + (mods.LoaderVersion() == "" ? " The other loader is set aside, not deleted. Mods that need it will stop working." : ""),
                Title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            if (answer == DialogResult.Cancel || (answer == DialogResult.Yes && !await Work("Putting Backhoe back...", mods.Repair))) return;
            ReloadMods(true);
        }
        string failed = null, warning = null;
        bool ok = await Work("Backing up your saves...", delegate
        {
            try { store.BackupBeforePlaying(); } catch (SaveException e) { failed = e.Message; }
            gameBuild = mods.GameBuild();
            warning = mods.PlayWarning(gameBuild);
        });
        Reload(null);
        if (!ok) return;
        if (failed != null && MessageBox.Show(this, failed + "\n\nPlay anyway, without a new backup?", Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        if (warning != null && MessageBox.Show(this, warning + "\n\nPlay anyway?", Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        string problem = Launcher.Play();
        if (problem != null) { Say(problem, MessageBoxIcon.Warning); return; }
        starting = DateTime.UtcNow;
        UpdateState();
    }

    async Task Repair()
    {
        if (busy) return;
        if (mods.LoaderVersion() == "" && MessageBox.Show(this, "Put Backhoe back?\n\nThe other loader is set aside, not deleted. Mods that need it will stop working.", Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        bool ok = await Work("Putting Backhoe back...", mods.Repair);
        ReloadMods(true);
        if (ok) Tell("Backhoe is back. Your mods will run the next time you play.");
    }

    // ---- the buttons --------------------------------------------------------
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
        roll.Start();
        UpdateState();
        string problem = null;
        try { await Task.Run(job); }
        catch (Exception e) { problem = e is SaveException || e is ModZipException ? e.Message : "Something went wrong.\n\n" + e.Message; }
        busy = false;
        note = null;
        roll.Stop();
        Invalidate(Tracks);
        UpdateState();
        if (problem == null) return true;
        Say(problem, MessageBoxIcon.Warning);
        return false;
    }

    // ---- what is on screen --------------------------------------------------
    // onlyLooking: the person did not do this here, so Refresh still has it to tell.
    void Reload(string select, bool onlyLooking = false)
    {
        try { items = store.List(); }
        catch (Exception e) { items = new List<Backup>(); note = "Your backups could not be read: " + e.Message; }
        Snapshot now = Changes.Of(items);
        if (!onlyLooking || seenBackups == null) seenBackups = now;
        list.BeginUpdate();
        list.Items.Clear();
        foreach (Backup b in items) list.Items.Add(When(b.When) + ", " + Details(b));
        int pick = items.FindIndex(b => b.Path == select);
        if (pick < 0) pick = items.FindIndex(b => !b.BeforeRestore);
        if (pick < 0 && items.Count > 0) pick = 0;
        list.SelectedIndex = pick;
        list.EndUpdate();
        list.Visible = items.Count > 0;
        backups.Empty.Visible = items.Count == 0;
        UpdateState();
    }

    void UpdateState()
    {
        gameRunning = SaveStore.GameIsRunning();
        // Steam can take a while, and may ask about cloud saves first. Until the game is up or this gives
        // up waiting, saves and mods are left alone as if it were running.
        if (gameRunning || (DateTime.UtcNow - starting).TotalSeconds > 60) starting = DateTime.MinValue;
        bool soon = starting != DateTime.MinValue;
        play.Text = gameRunning ? "Running" : soon ? "Starting" : "&Play";
        play.Enabled = !busy && !gameRunning && !soon && mods.GameFound;
        bool ready = !busy && !gameRunning && !soon;
        backUp.Enabled = ready;
        restore.Enabled = ready && list.SelectedIndex >= 0;
        delete.Enabled = !busy && list.SelectedIndex >= 0;    // safe while the game runs: it never reads backups
        list.Enabled = !busy;
        update.Enabled = updateSwitch.Enabled = !busy;
        refreshSaves.Enabled = !busy;
        refreshMods.Enabled = !busy && mods.GameFound;
        if (DateTime.UtcNow > saidUntil) said = null;
        status.Show(busy ? note : said != null && savesPage.Visible ? said : gameRunning ? "Dirt Town is running. Close the game to back up or restore." : soon ? "Steam is starting Dirt Town..." : note ?? "Ready. Dirt Town is closed.", gameRunning && !busy && !(said != null && savesPage.Visible));
        bool wait = (gameRunning || soon) && !loaderWarn;
        addMod.Enabled = updateMods.Enabled = ready && mods.GameFound;
        allMods.Enabled = ready && mods.GameFound && modItems.Any(m => m.CanSwitch) && !inGame.Visible;
        remove.Enabled = ready && modList.SelectedIndex >= 0 && !inGame.Visible;
        int g = inGame.List.SelectedIndex;
        steamPage.Enabled = g >= 0 && g < gameMods.Count && gameMods[g].Steam != "";
        showMe.Visible = loaderWarn && !busy;
        showMe.Text = loaderGone ? "Fix it" : "Show me";
        showMe.Enabled = !loaderGone || ready;
        modStatus.Width = Ui.S(showMe.Visible ? 494 : 632);
        bool say = said != null && modsPage.Visible;
        modStatus.Show(busy ? note : say ? said : wait ? soon ? "Steam is starting Dirt Town..." : "Dirt Town is running. Changes here count the next time it starts." : loaderNote, !say && (wait || loaderWarn));
    }

    void DrawBackup(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= items.Count) return;
        Backup b = items[e.Index];
        DrawNote(e, 0, 0, When(b.When), Details(b), Ui.FadedInk);
    }

    // Two lines on the paper. The picked one is marked with a highlighter.
    static void DrawNote(DrawItemEventArgs e, int left, int right, string first, string second, Color ink)
    {
        bool picked = (e.State & DrawItemState.Selected) != 0;
        using (var back = new SolidBrush(picked ? Ui.Marker : Ui.Paper)) e.Graphics.FillRectangle(back, e.Bounds);
        int line = Ui.S(21), x = e.Bounds.X + left + Ui.S(8), width = e.Bounds.Width - left - right - Ui.S(16), y = e.Bounds.Y + (e.Bounds.Height - line * 2) / 2;
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        Ui.Text(e.Graphics, first, Ui.NoteTitle, new Rectangle(x, y, width, line), Ui.Ink, flags);
        Ui.Text(e.Graphics, second, Ui.Small, new Rectangle(x, y + line, width, line), picked && ink == Ui.FadedInk ? Ui.Ink : ink, flags);
        if (!picked)
            using (var rule = new Pen(Color.FromArgb(214, 194, 142))) e.Graphics.DrawLine(rule, e.Bounds.X, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        if ((e.State & DrawItemState.Focus) != 0 && (e.State & DrawItemState.NoFocusRect) == 0) ControlPaint.DrawFocusRectangle(e.Graphics, e.Bounds);
    }

    // ---- mods ---------------------------------------------------------------
    static Rectangle SwitchIn(Rectangle row)
    {
        int w = Ui.S(74), h = Ui.S(30);
        return new Rectangle(row.Right - w - Ui.S(10), row.Y + (row.Height - h) / 2, w, h);
    }

    int SwitchUnder(Point p)
    {
        int i = modList.IndexFromPoint(p);
        return i >= 0 && i < modItems.Count && modItems[i].CanSwitch && SwitchIn(modList.GetItemRectangle(i)).Contains(p) ? i : -1;
    }

    static Rectangle SettingsIn(Rectangle row)
    {
        Rectangle s = SwitchIn(row);
        return new Rectangle(s.X - Ui.S(100), s.Y, Ui.S(90), s.Height);
    }

    int SettingsUnder(Point p)
    {
        int i = modList.IndexFromPoint(p);
        return i >= 0 && i < modItems.Count && HasButton(modItems[i]) && SettingsIn(modList.GetItemRectangle(i)).Contains(p) ? i : -1;
    }

    void ChangeSettings(int i)
    {
        if (i < 0 || i >= modItems.Count || !HasButton(modItems[i])) return;
        using (var w = SettingsFor(modItems[i])) w.ShowDialog(this);
        ReloadMods();
    }

    // Mods that run through the other loader have its settings behind their button.
    static bool HasButton(ModInfo m) { return m.HasSettings || (m.Guest && !m.Misplaced); }

    SettingsWindow GuestSettings()
    {
        Guest guest = mods.Guest;
        Func<string, string, string, Setting> make = (key, label, help) => new Setting { Key = key, Label = label, Help = help, Kind = SettingKind.Switch, Min = 0, Max = 1, Value = guest.Has(key) ? "1" : "0" };
        var list = new List<Setting>
        {
            make(Guest.Menu, "F10 machine menu", "Lists every machine, and brings one to you or sends it back."),
            make(Guest.Luau, "Extended Luau", "Some mods need it, such as ROADZILLA. It also gives more access to the scripts of a host you join.")
        };
        return new SettingsWindow(new ModInfo { Name = "Other loader", Version = "" }, "", list, gameRunning) { Keep = change => { foreach (var c in change) guest.Set(c.Key, c.Value == "1"); } };
    }

    // The first part of a mod that has any. A second part is usually only its machines and things.
    KeyValuePair<string, List<Setting>> OtherSettings(ModInfo m)
    {
        foreach (var part in m.Parts)
        {
            List<Setting> its = OtherMods.Settings(part.Value, mods.Guest.Configs, part.Key);
            if (its.Count > 0) return new KeyValuePair<string, List<Setting>>(part.Key, its);
        }
        return new KeyValuePair<string, List<Setting>>("", new List<Setting>());
    }

    SettingsWindow SettingsFor(ModInfo m)
    {
        if (m.Guest)
        {
            KeyValuePair<string, List<Setting>> its = OtherSettings(m);
            if (its.Value.Count == 0) return GuestSettings();
            string configs = mods.Guest.Configs;
            return new SettingsWindow(m, "", its.Value, gameRunning, gameRunning ? "Dirt Town is running. Most changes count right away." : null, "&The other loader's settings", delegate(Form w) { using (var g = GuestSettings()) g.ShowDialog(w); })
                { Keep = change => OtherMods.Save(its.Value, configs, its.Key, change) };
        }
        string folder = Path.Combine(mods.ModsFolder, m.Folder);
        return new SettingsWindow(m, folder, ModSettings.Load(folder), gameRunning);
    }

    void Flip(int i)
    {
        if (i < 0 || i >= modItems.Count || !modItems[i].CanSwitch) return;
        try { mods.Switch(modItems[i], !modItems[i].Works); }
        catch (Exception e) { Say("The mod could not be switched.\n\n" + e.Message, MessageBoxIcon.Warning); }
        ReloadMods();
    }

    // Off, and later the same ones on again. Handy to see whether a mod causes a problem.
    void SwitchAll()
    {
        bool off = modItems.Any(m => m.Works && m.CanSwitch);
        string said = null;
        try { said = new PresetStore(mods).SwitchAll(!off); }
        catch (Exception e) { Say("Nothing was changed.\n\n" + e.Message, MessageBoxIcon.Warning); }
        ReloadMods();
        if (said != null) Tell(said);
    }

    async Task RemoveSelected()
    {
        int i = modList.SelectedIndex;
        if (i < 0 || i >= modItems.Count || !remove.Enabled) return;
        ModInfo m = modItems[i];
        string ask = "Remove " + Named(m) + "?\n\nThe mod and its settings go to the Recycle Bin. To stop using it for a while, turn it off instead.";
        if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        await Work("Removing the mod...", delegate { mods.Remove(m); });
        ReloadMods();
    }

    // ---- adding mods and finding problems ------------------------------------
    async Task PickMods()
    {
        using (var d = new OpenFileDialog { Title = "Choose a mod's zip", Filter = "Mods (*.zip)|*.zip", Multiselect = true })
            if (d.ShowDialog(this) == DialogResult.OK) await AddMods(d.FileNames);
    }

    async Task AddMods(string[] files)
    {
        if (busy || !mods.GameFound) return;
        if (gameRunning || starting != DateTime.MinValue) { Say("Dirt Town is running. Close the game, then add the mod.", MessageBoxIcon.Information); return; }
        foreach (string file in files)
        {
            string zip = file;
            List<ZipMod> inside = null;
            bool other = false;
            if (!await Work("Looking inside the zip...", delegate { try { inside = ModZip.Look(zip); } catch (OtherModException) { other = true; } })) continue;
            if (other) { await AddOther(zip); continue; }
            string ask = "Add " + string.Join(", ", inside.Select(m => Named(m.Info))) + "?\n\n";
            foreach (ZipMod z in inside)
            {
                ModInfo now = modItems.FirstOrDefault(m => m.Folder.Equals(z.Folder, StringComparison.OrdinalIgnoreCase));
                if (now != null) ask += "It replaces " + Named(now) + ". Your settings are kept.\n\n";
                if (!string.IsNullOrEmpty(gameBuild) && z.Info.GameBuilds.Count > 0 && !z.Info.GameBuilds.Contains(gameBuild)) ask += Named(z.Info) + " is for another version of the game, so it will not do anything yet.\n\n";
            }
            ask += "Mods are programs that can do anything you can do on this PC. Only add mods from people you trust.";
            if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) continue;
            if (await Work("Adding the mod...", delegate { inside = ModZip.Add(zip, mods.ModsFolder); }))
            {
                ReloadMods();
                modList.SelectedIndex = modItems.FindIndex(m => m.Folder.Equals(inside[0].Folder, StringComparison.OrdinalIgnoreCase));
            }
        }
        ReloadMods();
    }

    async Task GetMods()
    {
        CatalogMod wanted;
        using (var w = new DiscoverWindow(mods, Catalog.BuiltIn()))
        {
            // Shows at once with the list in the app. The one on GitHub follows if it is different.
            w.Shown += async delegate
            {
                List<CatalogMod> newest = await Task.Run(() => Catalog.Newest());
                if (!w.IsDisposed) w.Use(newest);
                Dictionary<string, long> counts = await Task.Run(() => Catalog.Downloads(newest));
                if (!w.IsDisposed) w.Use(counts);
            };
            w.ShowDialog(this);
            wanted = w.Wanted;
        }
        if (wanted == null) { ReloadMods(); return; }
        if (!ModUpdates.IsKnown(wanted.Id))
        {
            // From here it is the same as a zip that was dropped on the window, questions and checks included.
            string folder = Path.Combine(Path.GetTempPath(), Updater.FolderPrefix + Guid.NewGuid().ToString("N")), zip = null;
            Directory.CreateDirectory(folder);
            try { if (await Work("Downloading " + wanted.Name + "...", delegate { zip = Catalog.Fetch(wanted, folder); })) await AddMods(new[] { zip }); }
            finally { ModZip.Remove(folder); }
            ReloadMods();
            return;
        }
        ModUpdate get = null;
        if (!await Work("Asking GitHub...", delegate { get = ModUpdates.Find(wanted.Id); })) return;
        if (get == null) { Say("GitHub has no download for this mod right now. Try again later.", MessageBoxIcon.Information); return; }
        await UpdateMods(new List<ModUpdate> { get }, "Get");
        ReloadMods();
    }

    async Task AddOther(string zip)
    {
        Guest guest = mods.Guest;
        List<string> trouble = null;
        if (!await Work("Looking inside the zip...", delegate { trouble = ModZip.Trouble(zip, gameBuild); trouble.AddRange(OtherMods.Lacks(zip, mods.List())); })) return;
        string ask = (trouble.Count > 0 ? "This will not work as it is:\n\n- " + string.Join("\n- ", trouble) + "\n\n" : "") + "Add " + Path.GetFileNameWithoutExtension(zip) + (trouble.Count > 0 ? " anyway" : "") + "?\n\n" +
            (guest.On ? "It runs through the other loader.\n\n" : "It needs veilednet's Dirt Town Mod Loader, which Backhoe can run for it. It is a free download from github.com/veilednet/DirtTownModLoader, and your Backhoe mods keep working.\n\n") +
            "Mods are programs that can do anything you can do on this PC. Only add mods from people you trust.";
        if (MessageBox.Show(this, ask, Title, MessageBoxButtons.YesNo, trouble.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question, trouble.Count > 0 ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;
        await Work("Adding the mod...", delegate { if (!guest.On) guest.TurnOn(); ModZip.AddOther(zip, mods.ModsFolder); });
        ReloadMods();
        List<string> needy = modItems.Where(m => m.Guest && m.Works && m.WantsLuau).Select(m => m.Name).ToList();
        if (needy.Count == 0 || guest.Has(Guest.Luau)) return;
        if (MessageBox.Show(this, string.Join(", ", needy) + (needy.Count == 1 ? " needs" : " need") + " extended Luau. Turn it on?\n\nParts of the mod do nothing without it. It also gives more access to the scripts of anyone whose game you join, so only join people you trust. You can change it later with the mod's Settings button.", Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        await Work("Turning it on...", delegate { guest.Set(Guest.Luau, true); });
        ReloadMods();
    }

    static string Named(ModInfo m) { return m.Name + (m.Version == "" ? "" : " " + m.Version); }

    List<HealthItem> CheckHealth(List<ModInfo> found)
    {
        return Health.Check(mods, found, gameBuild, Updater.Current, page => Process.Start(new ProcessStartInfo(page) { UseShellExecute = true }));
    }

    HealthWindow MakeHealth() { return new HealthWindow(() => CheckHealth(mods.List()), zip => Report.Make(zip, mods, gameBuild, Updater.Current, CheckHealth(mods.List()))); }

    void ShowHealth()
    {
        using (var w = MakeHealth()) w.ShowDialog(this);
        ReloadMods();
    }

    // For pictures of the smaller windows.
    public Form PoseWindow(string how)
    {
        if (how == "settings")
        {
            var sample = new List<Setting>
            {
                new Setting { Key = "a", Label = "Charges at once", Help = "How many loaded charges you can have. The game allows 3. Friends can pick their own number.", Min = 3, Max = 99, Default = "12", Value = "24" },
                new Setting { Key = "b", Label = "Warning light", Help = "A switch, to show what one looks like.", Kind = SettingKind.Switch, Min = 0, Max = 1, Default = "1", Value = "1" },
                new Setting { Key = "c", Label = "Crew name", Help = "Some words, to show what a text box looks like.", Kind = SettingKind.Text, Value = "Night shift" }
            };
            return new SettingsWindow(new ModInfo { Name = "Sample mod", Version = "" }, "", sample, false);
        }
        if (how == "get") return new DiscoverWindow(mods, Catalog.BuiltIn());
        if (how == "other") return GuestSettings();
        if (how == "health") return MakeHealth();
        if (how == "other-mod") { ModInfo m = mods.List().FirstOrDefault(x => x.Guest && OtherSettings(x).Value.Count > 0); return m == null ? null : SettingsFor(m); }
        if (how == "news") return new NewsWindow("Backhoe 1.0.0 is ready. You have " + Updater.Current + ".", "This window closes, your saves are backed up, and Backhoe opens again. Your mods stay as they are.",
            "Version 1.0.0\r\n\r\n- A sample: this is where the changes are listed, in the words of whoever made them\r\n- A second change, to show what a list looks like\r\n\r\nVersion 0.99.0\r\n\r\n- Every version since the one you have is here, newest first", "Update");
        if (how == "presets") return new PresetWindow(new PresetStore(mods), false);
        if (how != "crew") return null;
        var w = new CrewWindow(mods, gameBuild);
        List<CrewMod> friend = mods.Now();
        foreach (CrewMod m in friend) if (m.Settings.ContainsKey("limit")) m.Settings["limit"] = "5";
        friend.Add(new CrewMod { Folder = "big-crew", Name = "Big Crew", Version = "0.1.2", Page = "https://github.com/Hoodedarche0/big-crew" });
        w.Paste(CrewCode.Make(friend));
        return w;
    }

    // ---- the mods from Steam -------------------------------------------------
    void ShowGameMods(bool show)
    {
        if (show) ReloadGameMods();
        inGame.Visible = show;
        installed.Visible = !show;
        (show ? inGame.List : modList).Focus();
        UpdateState();
    }

    void ReloadGameMods()
    {
        int keep = inGame.List.SelectedIndex, top = inGame.List.TopIndex;
        try { gameMods = GameMods.List(); }
        catch (Exception e) { gameMods = new List<GameMod>(); Say("The game's own mods could not be read.\n\n" + e.Message, MessageBoxIcon.Warning); }
        inGame.List.BeginUpdate();
        inGame.List.Items.Clear();
        foreach (GameMod m in gameMods) inGame.List.Items.Add(m.Name + ", " + m.About);
        if (keep < gameMods.Count) inGame.List.SelectedIndex = keep;
        if (top >= 0 && top < gameMods.Count) inGame.List.TopIndex = top;
        inGame.List.EndUpdate();
        inGame.List.Visible = gameMods.Count > 0;
        inGame.Empty.Visible = gameMods.Count == 0;
        inGame.Heading = "In the game" + (gameMods.Count == 0 ? "" : ": " + gameMods.Count);
        UpdateState();
    }

    void DrawGameMod(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= gameMods.Count) return;
        GameMod m = gameMods[e.Index];
        DrawNote(e, Ui.S(48), 0, m.Name, m.About, m.Trouble != null ? Ui.Rust : Ui.FadedInk);
        Ui.Wheel(e.Graphics, e.Bounds.X + Ui.S(28), e.Bounds.Y + e.Bounds.Height / 2f, Ui.S(17), 0, m.Trouble == null && !m.Off);
    }

    // In Steam itself, where it can be unsubscribed. In the browser if that does not work.
    void OpenSteamPage()
    {
        int i = inGame.List.SelectedIndex;
        if (i < 0 || i >= gameMods.Count || gameMods[i].Steam == "") return;
        foreach (string link in new[] { "steam://url/CommunityFilePage/" + gameMods[i].Steam, gameMods[i].Page })
        {
            try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); return; }
            catch (System.ComponentModel.Win32Exception) { }
        }
        Say("The page could not be opened.\n\n" + gameMods[i].Page, MessageBoxIcon.Warning);
    }

    void DrawMod(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= modItems.Count) return;
        ModInfo m = modItems[e.Index];
        bool broken = !m.CanSwitch && !m.Works;
        ModUpdate ready = newerMods.FirstOrDefault(u => u.Folder == m.Folder);
        DrawNote(e, Ui.S(48), HasButton(m) ? Ui.S(188) : m.CanSwitch ? Ui.S(88) : 0, m.Name, broken ? m.State : (m.Version == "" ? "Version not given" : "Version " + m.Version) + (m.Misplaced ? ". Not in the right place yet. See the Health check" : m.OffInGame ? ". Switched off in the game's MODS page" : m.Refused != null ? ". The game refused it. See the Health check" : m.Guest ? ", runs through the other loader" : "") + (ready != null ? ". " + ready.Release.Version + " is ready" : m.Crashed ? ". Turned off after a crash" : ""), broken ? Ui.Rust : Ui.FadedInk);
        Ui.Wheel(e.Graphics, e.Bounds.X + Ui.S(28), e.Bounds.Y + e.Bounds.Height / 2f, Ui.S(17), 0, m.Works);
        if (!m.CanSwitch) return;

        if (HasButton(m))
        {
            Rectangle s = SettingsIn(e.Bounds);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Ui.Fill(e.Graphics, s, Ui.S(6), Ui.Rubber);
            Ui.Text(e.Graphics, "Settings", Ui.BodyBold, s, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        }

        // a rocker switch
        Rectangle r = SwitchIn(e.Bounds);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Ui.Fill(g, r, Ui.S(6), Ui.Rubber);
        int gap = Ui.S(3), half = r.Width / 2;
        var knob = new Rectangle(m.Works ? r.X + half - gap : r.X + gap, r.Y + gap, half, r.Height - gap * 2);
        Ui.Fill(g, knob, Ui.S(4), m.Works ? Color.FromArgb(122, 200, 82) : Color.FromArgb(190, 180, 166));
        Ui.Text(g, m.Works ? "On" : "Off", Ui.BodyBold, knob, Color.FromArgb(28, 24, 18), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        g.SmoothingMode = SmoothingMode.Default;
    }

    void ReloadMods(bool onlyLooking = false)
    {
        string problem = null, version = null;
        var found = new List<ModInfo>();
        try
        {
            if (!mods.GameFound) problem = "The Dirt Town folder was not found. Run BackhoeSetup.exe again.";
            else
            {
                found = mods.List();
                version = mods.LoaderVersion();
                if (version == null) problem = "The loader is missing, so no mods will run.";
                else if (version == "") problem = "Another mod loader took Backhoe's place.";
            }
        }
        catch (Exception e) { problem = "The mods folder could not be read: " + e.Message; }
        if (!onlyLooking || seenMods == null) seenMods = Changes.Of(mods, found);
        loaderGone = mods.GameFound && string.IsNullOrEmpty(version) && problem != null && !problem.StartsWith("The mods folder");
        int on = found.Count(m => m.Works);
        loaderNote = problem ?? "Loader " + version + " is installed. " + (found.Count == 0 ? "No mods yet." : on + " of " + found.Count + (found.Count == 1 ? " mod is on." : " mods are on."));
        loaderWarn = problem != null;
        HealthItem first = problem != null ? null : CheckHealth(found).FirstOrDefault(i => !i.Good);
        if (first != null) { loaderNote = first.Text; loaderWarn = true; }
        allMods.Text = found.Any(m => m.Works && m.CanSwitch) ? "T&urn all off" : mods.GameFound && new PresetStore(mods).Remembered().Count > 0 ? "T&urn them back on" : "T&urn all on";
        openMods.Enabled = getMods.Enabled = preset.Enabled = crew.Enabled = mods.GameFound;
        int keep = modList.SelectedIndex, top = modList.TopIndex;
        modItems = found;
        // One that was updated or removed by hand since is no longer news.
        newerMods.RemoveAll(u => { ModInfo m = found.FirstOrDefault(x => x.Folder == u.Folder); Version v; return m == null || (Version.TryParse(m.Version, out v) && v >= u.Release.Version); });
        updateMods.Visible = newerMods.Count > 0;
        updateMods.Text = newerMods.Count == 1 ? "&Update 1 mod" : "&Update " + newerMods.Count + " mods";
        modList.BeginUpdate();
        modList.Items.Clear();
        foreach (ModInfo m in modItems) modList.Items.Add(m.Name + " " + m.Version + ", " + m.State);
        if (keep < modItems.Count) modList.SelectedIndex = keep;
        if (top >= 0 && top < modItems.Count) modList.TopIndex = top;
        modList.EndUpdate();
        modList.Visible = modItems.Count > 0;
        installed.Empty.Visible = modItems.Count == 0;
        UpdateState();
    }

    static string When(DateTime t)
    {
        string day = t.Date == DateTime.Today ? "Today" : t.Date == DateTime.Today.AddDays(-1) ? "Yesterday" : t.ToString("D");
        return day + " at " + t.ToString("T");
    }
    static string Details(Backup b)
    {
        string size = b.Bytes >= 1 << 20 ? (b.Bytes / 1048576.0).ToString("0.#") + " MB" : Math.Max(1, b.Bytes / 1024) + " KB";
        return (b.BeforeRestore ? "Before a restore, made automatically. " : b.BeforePlaying ? "Before playing, made automatically. " : "") + b.Files + (b.Files == 1 ? " file, " : " files, ") + size;
    }

    void OpenFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception e) { Say("The folder could not be opened.\n\n" + e.Message, MessageBoxIcon.Warning); }
    }
    void Say(string text, MessageBoxIcon icon) { MessageBox.Show(this, text, Title, MessageBoxButtons.OK, icon); }
}
