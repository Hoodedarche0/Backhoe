// Finds the game folder and lists the mods in it. Turns them on and off, and fixes one unpacked too deep.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

public class ModInfo
{
    public string Folder, Name, Version, State, Page = "";   // Page: where it says it comes from
    public bool Works;       // the loader will run it
    public bool CanSwitch;   // it can be turned on or off here
    public bool Crashed;     // the loader turned it off, because the game crashed while it was starting
    public bool Nested;      // it is one folder too deep
    public bool HasSettings; // it has settings that can be changed here
    public bool OtherLoader; // it is a real mod, but made for the other loader
    public bool Guest;       // and the other loader is on, so it can run
    public bool WantsLuau;   // it says it needs a setting of the other loader, see Guest.cs
    public bool Misplaced;   // a machine that is not where the game or the other loader takes it
    public List<string> Machines = new List<string>();     // the ids of the machines it hands to the game
    public bool OffInGame;   // a machine that is switched off on the game's own MODS page
    public string Refused;   // why the game would not load the machine the last time, or null
    // The parts of a mod for the other loader: the names that loader knows them by, and their mod.toml.
    public Dictionary<string, string[]> Parts = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
    public bool Unzipped;    // the mod is somewhere deep inside: someone unzipped a download here by hand
    public List<string> GameBuilds = new List<string>();   // the game versions it says it is for, if it says
}

public class ModStore
{
    readonly string game;

    public ModStore() : this(ReadGameFolder()) { }
    public ModStore(string gameFolder) { game = gameFolder; }

    // Setup writes this down. The key and the program folder kept the name this app had until 0.8.0.
    static string ReadGameFolder()
    {
        return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Mod Loader for Dirt Town", "GameFolder", null) as string;
    }

    public bool GameFound { get { return !string.IsNullOrEmpty(game) && File.Exists(Path.Combine(game, "dirttown.exe")); } }
    public Guest Guest { get { return new Guest(game); } }
    public string ModsFolder { get { return Path.Combine(game, "mods"); } }

    // "0.6.0", "" if another loader's version.dll is there, or null if there is none.
    public string LoaderVersion()
    {
        string dll = Path.Combine(game, "version.dll");
        if (!File.Exists(dll)) return null;
        if (new FileInfo(dll).Length > 4 << 20) return "";
        string text = Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(dll));
        foreach (string marker in new[] { "Backhoe Mod Loader ", "Mod Loader for Dirt Town " })    // now, and until 0.8.0. The loader is one part of the mod manager
        {
            int at = text.IndexOf(marker, StringComparison.Ordinal);
            if (at < 0) continue;
            string rest = text.Substring(at + marker.Length, Math.Min(20, text.Length - at - marker.Length));
            return new string(rest.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray());
        }
        return "";
    }

    public List<ModInfo> List()
    {
        var list = new List<ModInfo>();
        if (!GameFound || !Directory.Exists(ModsFolder)) return list;
        bool guest = Guest.On;
        foreach (string dir in Directory.GetDirectories(ModsFolder))
        {
            string folder = Path.GetFileName(dir);
            if (folder.StartsWith(".")) continue;
            ModInfo other = guest ? OtherMod(dir, folder) : null;
            if (other != null) { list.Add(other); continue; }
            var m = new ModInfo { Folder = folder, Name = folder, Version = "" };
            ReadDetails(ReadIni(Path.Combine(dir, "mod.ini")), m);
            if (folder.StartsWith("_")) m.State = "Off, because the folder name starts with _";
            else if (File.Exists(Path.Combine(dir, "mod.toml")) && !File.Exists(Path.Combine(dir, "mod.ini")))
            {
                m.OtherLoader = true;
                m.State = "Will not load: it was made for another mod loader";
                ReadToml(ReadIni(Path.Combine(dir, "mod.toml")), m);
            }
            else if (File.Exists(Path.Combine(dir, folder + ".dll")))
            {
                string mark = Path.Combine(dir, "disabled");
                m.Works = !File.Exists(mark) && !Directory.Exists(mark);
                m.CanSwitch = !Directory.Exists(mark);
                m.Crashed = !m.Works && ReadIni(mark).Any(l => l.StartsWith("crashed:"));
                m.State = m.Works ? "On" : m.Crashed ? "Off. The game crashed while it was starting" : "Off";
                if (KindOf(Path.Combine(dir, folder + ".dll")) == ModKind.Other)
                {
                    m.Works = m.CanSwitch = false;
                    m.OtherLoader = true;
                    m.State = "Will not load: it was made for another mod loader";
                }
            }
            else if (File.Exists(Path.Combine(dir, folder, folder + ".dll")))
            {
                m.Nested = true;
                m.State = "Will not load: move the inner " + folder + " folder up one level";
                ReadDetails(ReadIni(Path.Combine(dir, folder, "mod.ini")), m);
            }
            else if (HoldsAMod(dir))
            {
                m.Unzipped = true;
                m.State = "Will not load: it was unzipped by hand. Add the .zip itself instead";
            }
            else m.State = "Will not load: there is no " + folder + ".dll in it";
            m.HasSettings = m.CanSwitch && ModSettings.Any(dir);
            list.Add(m);
        }
        // The other loader also takes zips as they are.
        foreach (string zip in Directory.GetFiles(ModsFolder, "*.zip"))
        {
            string file = Path.GetFileName(zip);
            bool off = file.StartsWith("_");
            var m = new ModInfo { Folder = file, Name = Path.GetFileNameWithoutExtension(file).TrimStart('_'), Version = "", OtherLoader = true, Works = guest && !off, CanSwitch = guest, Guest = guest };
            ModZip.ReadOther(zip, m);
            m.State = !guest ? "Will not load: it was made for another mod loader" : off ? "Off" : "On, through the other loader";
            list.Add(m);
        }
        foreach (ModInfo m in list.Where(m => m.Misplaced && m.Guest && m.Works)) m.State = "Will not load yet: it has to be moved. The Health check does it";
        MarkOffInGame(list);
        return list.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // Reading a mod's DLL takes a moment, and the list is made often.
    // Puts a machine where the other loader finds it and hands it to the game.
    public void PlaceMachine(ModInfo mod)
    {
        if (SaveStore.GameIsRunning()) throw new IOException("Dirt Town is running. Close the game first.");
        ModInfo now = List().FirstOrDefault(m => m.Folder == mod.Folder);
        if (now == null || !now.Misplaced) throw new IOException("That mod has changed. Look again.");
        string from = Path.Combine(ModsFolder, now.Folder);
        if (File.Exists(from)) { ModZip.AddOther(from, ModsFolder); Remove(now); return; }
        ZipMod machine = ModZip.Machine(ReadIni(Path.Combine(from, "mod.toml")));
        string to = Path.Combine(ModsFolder, machine.Folder);
        if (Directory.Exists(to) || Directory.Exists(Path.Combine(ModsFolder, "_" + machine.Folder))) throw new IOException("There is already one called " + machine.Folder + ".");
        Directory.CreateDirectory(Path.Combine(to, "official"));
        ModZip.WriteWrapper(to, machine.Title ?? machine.Machine);
        Directory.Move(from, Path.Combine(to, "official", machine.Machine));
    }

    static bool HoldsAMod(string dir)
    {
        try { return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Take(2000).Any(f => f.EndsWith("\\mod.toml", StringComparison.OrdinalIgnoreCase) || f.EndsWith("\\mod.ini", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)); }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    // The game has a switch of its own for each machine, on its MODS page. Its log says how they were the
    // last time it ran.
    void MarkOffInGame(List<ModInfo> list)
    {
        var machines = new Dictionary<string, ModInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (ModInfo m in list.Where(m => m.Guest && m.Works)) foreach (string id in m.Machines) machines[id] = m;
        if (machines.Count == 0) return;
        try
        {
            string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dirt Town");
            if (!Directory.Exists(data)) return;
            FileInfo last = new DirectoryInfo(data).GetDirectories().Select(d => new DirectoryInfo(Path.Combine(d.FullName, "log"))).Where(d => d.Exists)
                .SelectMany(d => d.GetFiles("run.*.log")).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
            if (last == null) return;
            // The game may be writing it.
            using (var s = new FileStream(last.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(s))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    if (line.IndexOf("mod", StringComparison.Ordinal) < 0) continue;
                    if (line.Length > 1000) line = line.Substring(0, 1000);
                    Match no = Regex.Match(line, @"\bmod: refused .*?[\\/]mods[\\/]([^\\/:]+): (.+)");
                    ModInfo bad;
                    if (no.Success && machines.TryGetValue(no.Groups[1].Value, out bad)) { bad.Refused = ZipHelp.Refusal(no.Groups[2].Value); continue; }
                    Match said = Regex.Match(line, @"\bmod:? (?:'([^']+)' switched (on|off)\b|loaded '([^']+)')");
                    ModInfo m;
                    if (!said.Success || !machines.TryGetValue(said.Groups[1].Success ? said.Groups[1].Value : said.Groups[3].Value, out m)) continue;
                    m.OffInGame = said.Groups[2].Value == "off";
                    m.Refused = null;
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        foreach (ModInfo m in list.Where(m => m.Refused != null)) m.State = "On here, but the game refused it. See the Health check";
        foreach (ModInfo m in list.Where(m => m.OffInGame)) m.State = "On here, but switched off on the game's MODS page";
    }

    static readonly Dictionary<string, ModKind> kinds = new Dictionary<string, ModKind>();
    // A folder that the other loader runs, or null. A _ in front of the name turns it off.
    static ModInfo OtherMod(string dir, string folder)
    {
        bool off = folder.StartsWith("_");
        string name = folder.TrimStart('_');
        if (name == "" || File.Exists(Path.Combine(dir, "mod.ini"))) return null;
        bool toml = File.Exists(Path.Combine(dir, "mod.toml"));
        if (!toml && !Directory.GetFiles(dir, "*.dll").Any(d => KindOf(d) == ModKind.Other)) return null;
        if (!toml && Directory.GetFiles(dir, "*.dll").Any(d => KindOf(d) == ModKind.Ours)) return null;
        var m = new ModInfo { Folder = folder, Name = name, Version = "", OtherLoader = true, Guest = true, Works = !off, CanSwitch = true, State = off ? "Off" : "On, through the other loader" };
        string[] about = ReadIni(Path.Combine(dir, "mod.toml"));
        ReadToml(about, m);
        m.Parts[name] = about;
        m.WantsLuau = Guest.Wants(string.Join("\n", about));
        m.Misplaced = ModZip.Machine(about) != null;
        string official = Path.Combine(dir, "official");
        if (Directory.Exists(official)) m.Machines.AddRange(Directory.GetDirectories(official).Select(d => Path.GetFileName(d)));
        return m;
    }

    // Only the name and version, which are at the top of the file.
    public static void ReadToml(IEnumerable<string> lines, ModInfo m)
    {
        foreach (string raw in lines)
        {
            string line = raw.Trim().TrimStart('\uFEFF');
            if (line.StartsWith("[[")) break;
            int eq = line.IndexOf('=');
            if (eq < 1 || line.StartsWith("#")) continue;
            string key = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
            if (v.Length < 2 || v[0] != '"') continue;
            int end = v.IndexOf('"', 1);
            if (end < 2) continue;
            v = Short(v.Substring(1, end - 1));
            if (key == "name") m.Name = v;
            if (key == "version") m.Version = v;
        }
    }

    static ModKind KindOf(string dll)
    {
        try
        {
            var f = new FileInfo(dll);
            if (f.Length > 64 << 20) return ModKind.Broken;
            string key = dll + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks;
            ModKind k;
            lock (kinds) if (kinds.TryGetValue(key, out k)) return k;
            k = ModZip.Kind(File.ReadAllBytes(dll));
            lock (kinds) kinds[key] = k;
            return k;
        }
        catch (IOException) { return ModKind.Broken; }
        catch (UnauthorizedAccessException) { return ModKind.Broken; }
    }

    // The loader skips a mod that has a file named "disabled" in its folder. That file is all this touches.
    public void Switch(ModInfo mod, bool on)
    {
        ModInfo now = List().FirstOrDefault(m => m.Folder == mod.Folder);
        if (now == null || !now.CanSwitch) throw new IOException("This mod has changed or is gone. Look at the list again.");
        if (now.Guest)
        {
            string from = Path.Combine(ModsFolder, now.Folder), to = Path.Combine(ModsFolder, on ? now.Folder.TrimStart('_') : "_" + now.Folder);
            if (now.Works == on) return;
            if (SaveStore.GameIsRunning()) throw new IOException("Dirt Town is running. Close the game first.");
            if (File.Exists(to) || Directory.Exists(to)) throw new IOException("There is already one called " + Path.GetFileName(to) + ".");
            if (File.Exists(from)) File.Move(from, to); else Directory.Move(from, to);
            return;
        }
        string mark = Path.Combine(ModsFolder, now.Folder, "disabled");
        if (!on) { if (!File.Exists(mark)) File.WriteAllText(mark, ""); return; }
        if (!File.Exists(mark)) return;
        File.SetAttributes(mark, FileAttributes.Normal);
        File.Delete(mark);
    }

    // The loader and the app leave folders that start with _ alone.
    public void SetAside(ModInfo mod)
    {
        ModInfo now = List().FirstOrDefault(m => m.Folder == mod.Folder);
        if (now == null || !now.OtherLoader || !Directory.Exists(Path.Combine(ModsFolder, now.Folder))) throw new IOException("This mod has changed or is gone. Look at the list again.");
        Directory.Move(Path.Combine(ModsFolder, now.Folder), Path.Combine(ModsFolder, "_" + now.Folder));
    }

    // mods\x\x\x.dll becomes mods\x\x.dll. Anything else that was in the outer folder goes to the Recycle Bin.
    public void MoveUp(ModInfo mod)
    {
        ModInfo now = List().FirstOrDefault(m => m.Folder == mod.Folder);
        if (now == null || !now.Nested) throw new IOException("This mod has changed or is gone. Look at the list again.");
        string outer = Path.Combine(ModsFolder, now.Folder), mark = Guid.NewGuid().ToString("N").Substring(0, 8);
        string old = Path.Combine(ModsFolder, ".replaced-" + mark);
        Directory.Move(outer, old);
        try { Directory.Move(Path.Combine(old, now.Folder), outer); }
        catch (Exception) { Directory.Move(old, outer); throw; }
        if (Directory.EnumerateFileSystemEntries(old).Any())
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(old, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        else Directory.Delete(old);
    }

    // Turns several mods on or off: all of them, or none if one cannot be.
    public void SwitchAll(List<ModInfo> which, bool on)
    {
        if (which.Any(m => m.Guest) && SaveStore.GameIsRunning()) throw new IOException("Dirt Town is running. Close the game first.");
        var done = new List<string>();
        try { foreach (ModInfo m in which) { Switch(m, on); done.Add(m.Folder); } }
        catch (Exception)
        {
            foreach (string folder in done)
            {
                ModInfo back = List().FirstOrDefault(m => m.Folder.TrimStart('_').Equals(folder.TrimStart('_'), StringComparison.OrdinalIgnoreCase));
                try { if (back != null) Switch(back, !on); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            throw;
        }
    }

    public List<Setting> Settings(string folder) { return ModSettings.Load(Path.Combine(ModsFolder, folder)); }

    // The mods that are on, with their settings. For crew codes and presets.
    public List<CrewMod> Now()
    {
        var now = new List<CrewMod>();
        foreach (ModInfo m in List().Where(m => m.Works && !m.Guest))
        {
            var c = new CrewMod { Folder = m.Folder, Name = m.Name, Version = m.Version, Page = ModUpdates.PageOf(m) };
            foreach (Setting s in Settings(m.Folder)) if (s.Value != "") c.Settings[s.Key] = s.Value;
            now.Add(c);
        }
        return now;
    }

    // After two crashes in a row the loader leaves this note, and runs no mods while it is there.
    string StartNote { get { return Path.Combine(ModsFolder, "mod-loader.starting"); } }
    public bool LeftOff()
    {
        try
        {
            if (!GameFound || !File.Exists(StartNote)) return false;
            using (var f = new FileStream(StartNote, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var b = new byte[12];
                return f.Read(b, 0, 12) == 12 && Encoding.Unicode.GetString(b, 0, 8) == "BHS1" && b[10] == (byte)'S';
            }
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
    // Puts the loader that came with this app into the game folder. Another loader is set aside, the way
    // setup does it, so uninstalling puts it back.
    public void Repair()
    {
        if (!GameFound) throw new IOException("The Dirt Town folder was not found. Run BackhoeSetup.exe again.");
        if (SaveStore.GameIsRunning()) throw new IOException("Dirt Town is running. Close the game first.");
        string dll = Path.Combine(game, "version.dll"), fresh = dll + ".new", aside = dll + ".before-mod-loader";
        try
        {
            using (Stream from = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("loader.dll"))
            using (var to = new FileStream(fresh, FileMode.Create)) from.CopyTo(to);
            bool other = LoaderVersion() == "";
            if (other)
            {
                if (File.Exists(aside)) { File.SetAttributes(aside, FileAttributes.Normal); File.Delete(aside); }
                File.Move(dll, aside);
            }
            else if (File.Exists(dll)) { File.SetAttributes(dll, FileAttributes.Normal); File.Delete(dll); }
            try { File.Move(fresh, dll); }
            catch (Exception) { if (other && !File.Exists(dll)) File.Move(aside, dll); throw; }
        }
        finally { try { File.Delete(fresh); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        // An antivirus that takes it away does so at once.
        System.Threading.Thread.Sleep(500);
        if (string.IsNullOrEmpty(LoaderVersion())) throw new IOException("version.dll went missing again. Your antivirus may have removed it.");
    }

    // Something to know before playing, or null. Mods for another version of the game do nothing in this one.
    public string PlayWarning(string build)
    {
        List<ModInfo> on = List().Where(m => m.Works).ToList();
        if (on.Count == 0) return null;
        const string wait = "\n\nThe game plays as normal, but without what they do. If a save needs them, such as a world with more than four players, wait until they are updated.";
        if (build == "") return "Backhoe does not recognise this version of the game, so your mods will stay off." + wait;
        List<ModInfo> old = on.Where(m => m.GameBuilds.Count > 0 && !m.GameBuilds.Contains(build)).ToList();
        if (old.Count > 0) return "Dirt Town was updated. These mods are not ready for it, and will do nothing:\n\n" + string.Join("\n", old.Select(m => "- " + m.Name)) + wait;
        if (UpdateWaiting()) return "Steam has an update for Dirt Town. After it, your mods may do nothing until they are updated too." + wait;
        return null;
    }

    // Steam keeps a small text file about each game, two folders up. Flag 2 means it wants to update the game.
    bool UpdateWaiting()
    {
        try
        {
            string file = Path.Combine(Path.GetFullPath(Path.Combine(game, "..", "..")), "appmanifest_5275590.acf");
            foreach (string line in ReadIni(file))
            {
                string[] p = line.Split('"');
                int flags;
                if (p.Length >= 4 && p[1] == "StateFlags" && int.TryParse(p[3], out flags)) return (flags & 2) != 0;
            }
        }
        catch (ArgumentException) { }
        return false;
    }

    // The whole folder goes to the Recycle Bin.
    public void Remove(ModInfo mod)
    {
        ModInfo now = List().FirstOrDefault(m => m.Folder == mod.Folder);
        if (now == null) throw new IOException("This mod is already gone.");
        if (SaveStore.GameIsRunning()) throw new IOException("Dirt Town is running. Close the game first.");
        string dir = Path.Combine(ModsFolder, now.Folder);
        if (File.Exists(dir))
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(dir, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            return;
        }
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) throw new IOException("Its folder is a link to another place, so it was left alone.");
        Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(dir, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin, Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
    }

    public void TryAgain() { if (LeftOff()) File.Delete(StartNote); }

    // What the loader wrote the last time the game ran. Null if something was changed since, so it no longer counts.
    public List<string> LastLog()
    {
        string log = Path.Combine(ModsFolder, "mod-loader.log");
        if (!File.Exists(log)) return null;
        DateTime ran = File.GetLastWriteTimeUtc(log);
        var parts = new List<string> { Path.Combine(game, "dirttown.exe"), Path.Combine(game, "version.dll") };
        foreach (ModInfo m in List())
            foreach (string f in new[] { m.Folder + ".dll", "mod.ini", "config.ini", "disabled" }) parts.Add(Path.Combine(ModsFolder, m.Folder, f));
        // A copied file keeps its old date, so when it arrived here counts too.
        if (parts.Any(p => File.Exists(p) && (File.GetLastWriteTimeUtc(p) > ran || File.GetCreationTimeUtc(p) > ran))) return null;
        return ReadIni(log).Select(l => l.TrimEnd()).ToList();
    }

    // The 12 digits the game shows as its version, "" if they are not there. Found the way the loader finds them:
    // a zero, 12 hex digits, a zero, then a version like 0.2.0 and a zero.
    public string GameBuild()
    {
        byte[] s = File.ReadAllBytes(Path.Combine(game, "dirttown.exe"));
        for (int i = 0; i + 20 <= s.Length; i++)
        {
            if (s[i] != 0 || s[i + 13] != 0) continue;
            int k = 1;
            while (k < 13 && ((s[i + k] >= '0' && s[i + k] <= '9') || (s[i + k] >= 'a' && s[i + k] <= 'f'))) k++;
            if (k != 13) continue;
            int dots = 0, digits = 0, v = i + 14;
            for (; v < s.Length && s[v] != 0; v++)
            {
                if (s[v] >= '0' && s[v] <= '9') digits++;
                else if (s[v] == '.' && digits > 0) { dots++; digits = 0; }
                else break;
            }
            if (v < s.Length && s[v] == 0 && dots == 2 && digits > 0) return Encoding.ASCII.GetString(s, i + 1, 12);
        }
        return "";
    }

    // [mod]
    // name = Big Crew
    // version = 0.1.1
    // game_build = 8bc760ee0dcf
    // page = https://github.com/Hoodedarche0/big-crew
    public static void ReadDetails(IEnumerable<string> lines, ModInfo m)
    {
        foreach (var kv in Section(lines, "mod"))
        {
            string key = kv.Key.ToLowerInvariant();
            if (key == "name") m.Name = Short(kv.Value);
            if (key == "version") m.Version = Short(kv.Value);
            if (key == "page") m.Page = kv.Value;
            if (key == "game_build") m.GameBuilds = kv.Value.ToLowerInvariant().Split(',', ' ').Where(b => b != "").ToList();
        }
    }

    static string Short(string s) { return s.Length > 60 ? s.Substring(0, 60).Trim() : s; }

    // A small text file's lines. None if it is missing, too big or cannot be read.
    static string[] ReadIni(string file)
    {
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length <= 65536)
                using (var r = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) return r.ReadToEnd().Split('\n');
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return new string[0];
    }

    static IEnumerable<KeyValuePair<string, string>> Section(IEnumerable<string> lines, string name)
    {
        bool inside = false;
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.StartsWith("[")) { inside = line.Equals("[" + name + "]", StringComparison.OrdinalIgnoreCase); continue; }
            int eq = line.IndexOf('=');
            if (!inside || eq < 1 || line.StartsWith(";")) continue;
            string value = new string(line.Substring(eq + 1).Trim().Where(c => !char.IsControl(c)).Take(120).ToArray());
            if (value.Length > 0) yield return new KeyValuePair<string, string>(line.Substring(0, eq).Trim(), value);
        }
    }
}
