// The Backhoe window. Saves tab: back up, restore, delete. Mods tab: what is installed.
//
// For tests and scripts:  --backup | --restore <backup name> | --delete <backup name> | --list-mods <file.txt> | --mod-on <folder> | --mod-off <folder>
//                         --screenshot <file.png> [mods | mod-updates | busy | starting | update | health | crew | settings | presets | news | refresh | no-loader] [scale]
//                         --settings <folder> <answer.txt> | --set <folder> <key> <value> <answer.txt> | --play | --mod-list <file.txt> | --read-mod-release <file.json> <folder> <version> <owner/repo> <answer.txt> | --update-mods <answer.txt> [folder to get]
//                         --add-mod <file.zip> <answer.txt> | --crew-code <file.txt> | --compare-code <code.txt> <answer.txt> | --match-code <code.txt> | --health <answer.txt> [fix]
//                         --update | --check-for-update <file.txt> | --read-release <file.json> <file.txt> | --verify-setup <file.exe> <sha256> <version>
//                         --presets <answer.txt> | --preset-save <name> | --preset-use <name> <answer.txt> | --preset-delete <name>
//                         --before-play <answer.txt> | --remove-mod <folder> | --read-notes <file.json> <from> <to> <answer.txt>
//                         --all-mods <on | off> | --report <file.zip> | --other-settings <mod> <answer.txt> | --other-set <mod> <setting> <value> <answer.txt>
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

[assembly: AssemblyTitle("Backhoe Mod Manager")]
[assembly: AssemblyProduct("Backhoe Mod Manager")]
[assembly: AssemblyCompany("StressfulGengar")]
[assembly: AssemblyVersion("0.19.0.0")]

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
                if (args.Length == 0) MessageBox.Show("Backhoe is already open.", MainWindow.Title);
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
            Updater.CleanUp();
            Application.Run(new MainWindow(store, false));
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
        if (args[0] == "--list-mods" && args.Length == 2)
        {
            File.WriteAllLines(args[1], new ModStore().List().Select(m => m.Folder + "|" + m.Name + "|" + m.Version + "|" + m.State));
            return 0;
        }
        if ((args[0] == "--mod-on" || args[0] == "--mod-off") && args.Length == 2)
        {
            var mods = new ModStore();
            ModInfo mod = mods.List().FirstOrDefault(m => m.Folder == args[1]);
            if (mod == null) return 1;
            mods.Switch(mod, args[0] == "--mod-on");
            return 0;
        }
        if ((args[0] == "--settings" && args.Length == 3) || (args[0] == "--set" && args.Length == 5))
        {
            string answer;
            try
            {
                string folder = Path.Combine(new ModStore().ModsFolder, args[1]);
                if (args[0] == "--set") ModSettings.Save(folder, new Dictionary<string, string> { { args[2], args[3] } });
                answer = string.Join("\r\n", ModSettings.Load(folder).Select(s => s.Key + "|" + s.Label + "|" + s.Kind + "|" + s.Min + "|" + s.Max + "|" + s.Default + "|" + s.Value + "|" + s.Help));
            }
            catch (Exception e) { answer = "failed: " + e.Message; }
            File.WriteAllText(args[args.Length - 1], answer);
            return 0;
        }
        if (args[0] == "--mod-list" && args.Length == 2)
        {
            var mods = new ModStore();
            File.WriteAllText(args[1], CrewCode.List(mods.List(), mods.GameBuild()));
            return 0;
        }
        if (args[0] == "--read-mod-release" && args.Length == 6)
        {
            string answer;
            try
            {
                ModUpdate u = ModUpdates.Read(File.ReadAllText(args[1]), args[2], args[2], args[3], args[4]);
                answer = u == null ? "newest" : u.Release.Version + "|" + u.Release.Url;
            }
            catch (Exception e) { answer = "failed: " + e.Message; }
            File.WriteAllText(args[5], answer);
            return 0;
        }
        if (args[0] == "--update-mods" && args.Length >= 2)
        {
            var mods = new ModStore();
            var said = new List<string>();
            var found = new List<ModUpdate>();
            try
            {
                if (args.Length > 2) { ModUpdate one = ModUpdates.Find(args[2]); if (one != null) found.Add(one); }
                else found = ModUpdates.Check(mods.List(), (m, e) => said.Add("failed " + m.Folder + ": " + e.Message));
                foreach (ModUpdate u in found) { ModUpdates.Install(u, mods, mods.GameBuild()); said.Add("updated " + u.Folder + " to " + u.Release.Version); }
            }
            catch (Exception e) { said.Add("failed: " + e.Message); }
            File.WriteAllLines(args[1], said);
            return 0;
        }
        if (args[0] == "--play") return Launcher.Play() == null ? 0 : 1;
        if (args[0] == "--add-mod" && args.Length == 3)
        {
            string answer;
            try { answer = "added " + string.Join(", ", ModZip.Add(args[1], new ModStore().ModsFolder).Select(m => m.Folder + " " + m.Info.Version)); }
            catch (Exception e) { answer = "refused: " + e.Message; }
            File.WriteAllText(args[2], answer);
            return answer.StartsWith("added") ? 0 : 1;
        }
        if (args[0] == "--crew-code" && args.Length == 2)
        {
            File.WriteAllText(args[1], CrewCode.Make(new ModStore().Now()));
            return 0;
        }
        if (args[0] == "--compare-code" && args.Length == 3)
        {
            var mods = new ModStore();
            List<CrewMod> crew = CrewCode.Read(File.ReadAllText(args[1]));
            if (crew == null) return 1;
            File.WriteAllLines(args[2], CrewCode.Compare(crew, mods.List(), mods.Settings).Select(l => (l.Good ? "ok|" : "different|") + l.What + "|" + l.Why));
            return 0;
        }
        // What Refresh would say, compared with the last time this ran with the same file.
        if (args[0] == "--other-loader" && args.Length == 2) { Guest g = new ModStore().Guest; if (args[1].StartsWith("menu-")) g.Set(Guest.Menu, args[1] == "menu-on"); else if (args[1].StartsWith("luau-")) g.Set(Guest.Luau, args[1] == "luau-on"); else if (args[1] == "on") g.TurnOn(); else g.TurnOff(); return 0; }
        if (args[0] == "--catalog" && args.Length >= 2)
        {
            List<CatalogMod> all = args.Length > 3 ? Catalog.Read(File.ReadAllText(args[3])) : Catalog.BuiltIn();
            List<ModInfo> here = new ModStore().List();
            File.WriteAllLines(args[1], Catalog.Search(all, args.Length > 2 ? args[2] : "").Select(m => m.Id + "|" + m.Name + "|" + m.By + "|" + (m.IsHere(here) ? "here" : m.CanAdd ? "add" : "page") + "|" + m.Page + "|" + string.Join(",", m.Tags) + "|" + m.File));
            return 0;
        }
        if (args[0] == "--game-mods" && args.Length == 2) { File.WriteAllLines(args[1], GameMods.List().Select(m => m.Name + "|" + m.Steam + "|" + (m.Off || m.Trouble != null ? "off" : "on") + "|" + m.About)); return 0; }
        if (args[0] == "--count-downloads" && args.Length == 3) { File.WriteAllText(args[2], Catalog.CountDownloads(File.ReadAllText(args[1])).ToString()); return 0; }
        // Downloads the zip of a listed mod into a folder, checks it, and leaves it there.
        if (args[0] == "--fetch-listed" && args.Length == 5)
        {
            try { File.WriteAllText(args[4], "ok:" + Catalog.Fetch(Catalog.Read(File.ReadAllText(args[1])).First(m => m.Id == args[2]), args[3])); }
            catch (Exception e) { File.WriteAllText(args[4], "refused:" + e.Message); }
            return 0;
        }
        if (args[0] == "--zip-trouble" && args.Length == 4) { File.WriteAllLines(args[3], ModZip.Trouble(args[1], args[2])); return 0; }
        if (args[0] == "--add-other" && args.Length == 2) { ModZip.AddOther(args[1], new ModStore().ModsFolder); return 0; }
        if (args[0] == "--repair") { new ModStore().Repair(); return 0; }
        if (args[0] == "--changes" && args.Length == 4)
        {
            Func<string, Snapshot> read = file =>
            {
                var s = new Snapshot();
                if (File.Exists(file)) foreach (string l in File.ReadAllLines(file)) { string[] p = l.Split('\t'); s[p[0]] = new KeyValuePair<string, string>(p[1], p[2]); }
                return s;
            };
            var mods = new ModStore();
            Snapshot now = args[1] == "mods" ? Changes.Of(mods, mods.List()) : Changes.Of(store.List()), old = read(args[2]);
            File.WriteAllText(args[3], args[1] == "mods" ? Changes.InMods(old, now) : Changes.InBackups(old, now, store.BackedUp()));
            File.WriteAllLines(args[2], now.Select(n => n.Key + "\t" + n.Value.Key + "\t" + n.Value.Value));
            return 0;
        }
        if (args[0] == "--before-play" && args.Length == 2)
        {
            Backup made = store.BackupBeforePlaying();
            var mods = new ModStore();
            File.WriteAllText(args[1], (made == null ? "no backup" : Path.GetFileName(made.Path)) + "|" + mods.PlayWarning(mods.GameBuild()));
            return 0;
        }
        if (args[0] == "--remove-mod" && args.Length == 2)
        {
            var mods = new ModStore();
            mods.Remove(new ModInfo { Folder = args[1] });
            return 0;
        }
        if (args[0] == "--read-notes" && args.Length == 5)
        {
            File.WriteAllText(args[4], Updater.ReadNotes(File.ReadAllText(args[1]), new Version(args[2]), new Version(args[3])));
            return 0;
        }
        if (args[0] == "--match-code" && args.Length == 2)
        {
            var mods = new ModStore();
            foreach (CrewLine l in CrewCode.Compare(CrewCode.Read(File.ReadAllText(args[1])), mods.List(), mods.Settings))
                if (l.Change.Count > 0) ModSettings.Save(Path.Combine(mods.ModsFolder, l.Folder), l.Change);
            return 0;
        }
        if (args[0].StartsWith("--preset") && args.Length > 1)
        {
            var presets = new PresetStore(new ModStore());
            if (args[0] == "--preset-save") { presets.Save(args[1]); return 0; }
            if (args[0] == "--preset-delete") { presets.Delete(args[1]); return 0; }
            if (args[0] == "--presets") File.WriteAllLines(args[1], presets.List().Select(p => p.Name + "|" + string.Join(", ", p.Mods.Select(m => m.Folder)) + "|" + string.Join("; ", presets.Plan(p.Mods).Words)));
            if (args[0] == "--preset-use")
            {
                Preset p = presets.List().FirstOrDefault(x => x.Name == args[1]);
                if (p == null) return 1;
                File.WriteAllLines(args[2], presets.Use(p.Mods).Words);
            }
            return 0;
        }
        if (args[0] == "--health" && args.Length >= 2)
        {
            var mods = new ModStore();
            string build = mods.GameFound ? mods.GameBuild() : null;
            Func<List<HealthItem>> look = () => Health.Check(mods, mods.List(), build, Updater.Current, null);
            if (args.Length > 2) foreach (HealthItem i in look()) if (!i.Good && i.Fix != null) i.Fix();
            File.WriteAllLines(args[1], look().Select(i => (i.Good ? "ok|" : "problem|") + i.Text + "|" + i.More + "|" + i.FixText));
            return 0;
        }
        if (args[0] == "--all-mods" && args.Length == 2) { new PresetStore(new ModStore()).SwitchAll(args[1] == "on"); return 0; }
        if (args[0] == "--report" && args.Length == 2)
        {
            var mods = new ModStore();
            string build = mods.GameBuild();
            Report.Make(args[1], mods, build, Updater.Current, Health.Check(mods, mods.List(), build, Updater.Current, null));
            return 0;
        }
        if ((args[0] == "--other-settings" && args.Length == 3) || (args[0] == "--other-set" && args.Length == 5))
        {
            string answer;
            try
            {
                var mods = new ModStore();
                string[] toml = mods.List().First(m => m.Parts.ContainsKey(args[1])).Parts[args[1]];
                Func<List<Setting>> read = () => OtherMods.Settings(toml, mods.Guest.Configs, args[1]);
                if (args[0] == "--other-set") OtherMods.Save(read(), mods.Guest.Configs, args[1], new Dictionary<string, string> { { args[2], args[3] } });
                answer = string.Join("\r\n", read().Select(s => s.Key + "|" + s.Kind + "|" + s.Default + "|" + s.Value + "|" + s.Help));
            }
            catch (Exception e) { answer = "failed: " + e.Message; }
            File.WriteAllText(args[args.Length - 1], answer);
            return 0;
        }
        if (args[0] == "--update")
        {
            Release r = Updater.Check();
            if (r == null) return 1;
            Updater.Install(r);
            return 0;
        }
        if ((args[0] == "--check-for-update" && args.Length == 2) || (args[0] == "--read-release" && args.Length == 3))
        {
            string answer;
            try
            {
                Release r = args.Length == 2 ? Updater.Check() : Updater.Read(File.ReadAllText(args[1]), Updater.Current);
                answer = r == null ? "newest" : r.Version + "|" + r.Url + "|" + r.Sha256;
            }
            catch (Exception e) { answer = "failed: " + e.Message; }
            File.WriteAllText(args[args.Length - 1], answer);
            return 0;
        }
        if (args[0] == "--verify-setup" && args.Length == 4)
        {
            using (var f = new FileStream(args[1], FileMode.Open, FileAccess.Read, FileShare.Read))
                return Updater.Problem(f, Path.GetFullPath(args[1]), args[2], new Version(args[3])) == null ? 0 : 1;
        }
        if (args[0] == "--screenshot" && args.Length >= 2)
        {
            Ui.Scale = args.Length > 3 ? float.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : 1;
            using (var w = new MainWindow(store, true))
            {
                w.Show();
                if (args.Length > 2) w.Pose(args[2]);
                Application.DoEvents();
                using (Form small = args.Length > 2 ? w.PoseWindow(args[2]) : null)
                {
                    Form show = small ?? w;
                    if (small != null) { small.Show(); Application.DoEvents(); }
                    using (var image = new Bitmap(show.Width, show.Height))
                    {
                        show.DrawToBitmap(image, new Rectangle(0, 0, show.Width, show.Height));
                        image.Save(args[1]);
                    }
                }
            }
            return 0;
        }
        return 1;
    }
}
