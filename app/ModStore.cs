// Finds the game folder and lists the mods in it. Turns them on and off, and fixes one unpacked too deep.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

public class ModInfo
{
    public string Folder, Name, Version, State, Page = "";   // Page: where it says it comes from
    public bool Works;       // the loader will run it
    public bool CanSwitch;   // it can be turned on or off here
    public bool Nested;      // it is one folder too deep
    public bool HasSettings; // it has settings that can be changed here
    public bool OtherLoader; // it is a real mod, but not for Backhoe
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
    public string ModsFolder { get { return Path.Combine(game, "mods"); } }

    // "0.6.0", "" if another loader's version.dll is there, or null if there is none.
    public string LoaderVersion()
    {
        string dll = Path.Combine(game, "version.dll");
        if (!File.Exists(dll)) return null;
        if (new FileInfo(dll).Length > 4 << 20) return "";
        string text = Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(dll));
        foreach (string marker in new[] { "Backhoe Mod Loader ", "Mod Loader for Dirt Town " })    // now, and until 0.8.0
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
        foreach (string dir in Directory.GetDirectories(ModsFolder))
        {
            string folder = Path.GetFileName(dir);
            if (folder.StartsWith(".")) continue;
            var m = new ModInfo { Folder = folder, Name = folder, Version = "" };
            ReadDetails(ReadIni(Path.Combine(dir, "mod.ini")), m);
            if (folder.StartsWith("_")) m.State = "Off, because the folder name starts with _";
            else if (File.Exists(Path.Combine(dir, folder + ".dll")))
            {
                string mark = Path.Combine(dir, "disabled");
                m.Works = !File.Exists(mark) && !Directory.Exists(mark);
                m.CanSwitch = !Directory.Exists(mark);
                m.State = m.Works ? "On" : "Off";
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
            else m.State = "Will not load: there is no " + folder + ".dll in it";
            m.HasSettings = m.CanSwitch && ModSettings.Any(dir);
            list.Add(m);
        }
        return list.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // Reading a mod's DLL takes a moment, and the list is made often.
    static readonly Dictionary<string, ModKind> kinds = new Dictionary<string, ModKind>();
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
        if (now == null || !now.OtherLoader) throw new IOException("This mod has changed or is gone. Look at the list again.");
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

    // The settings in a mod's config.ini.
    public SortedDictionary<string, string> Settings(string folder)
    {
        var found = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in Section(ReadIni(Path.Combine(ModsFolder, folder, "config.ini")), "settings")) found[kv.Key] = Short(kv.Value);
        return found;
    }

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
