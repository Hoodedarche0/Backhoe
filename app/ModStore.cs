// Finds the game folder and lists the mods in it. Turns them on and off, and changes nothing else.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

public class ModInfo
{
    public string Folder, Name, Version, State;
    public bool Works;       // the loader will run it
    public bool CanSwitch;   // it can be turned on or off here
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
            ReadDetails(Path.Combine(dir, "mod.ini"), m);
            if (folder.StartsWith("_")) m.State = "Off, because the folder name starts with _";
            else if (File.Exists(Path.Combine(dir, folder + ".dll")))
            {
                string mark = Path.Combine(dir, "disabled");
                m.Works = !File.Exists(mark) && !Directory.Exists(mark);
                m.CanSwitch = !Directory.Exists(mark);
                m.State = m.Works ? "On" : "Off";
            }
            else if (File.Exists(Path.Combine(dir, folder, folder + ".dll")))
                m.State = "Will not load: move the inner " + folder + " folder up one level";
            else m.State = "Will not load: there is no " + folder + ".dll in it";
            list.Add(m);
        }
        return list.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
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

    // [mod]
    // name = Big Crew
    // version = 0.1.1
    static void ReadDetails(string file, ModInfo m)
    {
        try
        {
            if (!File.Exists(file) || new FileInfo(file).Length > 65536) return;
            bool inside = false;
            foreach (string raw in File.ReadAllLines(file))
            {
                string line = raw.Trim();
                if (line.StartsWith("[")) { inside = line.Equals("[mod]", StringComparison.OrdinalIgnoreCase); continue; }
                int eq = line.IndexOf('=');
                if (!inside || eq < 1 || line.StartsWith(";")) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string value = new string(line.Substring(eq + 1).Trim().Where(c => !char.IsControl(c)).Take(60).ToArray());
                if (value.Length == 0) continue;
                if (key == "name") m.Name = value;
                if (key == "version") m.Version = value;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
