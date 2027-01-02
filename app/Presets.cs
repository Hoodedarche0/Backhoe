// A preset is a name for a set of mods: which are on, and their settings. Each is a small text file
// that holds the same text as a crew code. Using one never adds, updates or removes a mod.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class Preset
{
    public string Name;
    public List<CrewMod> Mods;
}

// What using a preset would do here.
public class PresetPlan
{
    public List<ModInfo> On = new List<ModInfo>(), Off = new List<ModInfo>();
    public List<KeyValuePair<ModInfo, Dictionary<string, string>>> Settings = new List<KeyValuePair<ModInfo, Dictionary<string, string>>>();
    public List<string> Words = new List<string>();      // the same, for people
    public List<string> Missing = new List<string>();    // mods that are not installed
    public bool Nothing { get { return On.Count + Off.Count + Settings.Count == 0; } }
}

public class PresetStore
{
    const int MaxPresets = 100;
    readonly string folder;
    readonly ModStore mods;

    public PresetStore(ModStore mods) : this(mods, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dirt Town Mod Presets")) { }
    public PresetStore(ModStore mods, string folder) { this.mods = mods; this.folder = folder; }

    // Null if a name is fine, or what is wrong with it. It becomes a file name.
    public static string Problem(string name)
    {
        if (name.Length == 0) return "Give the preset a name first.";
        if (name.Length > 40) return "That name is too long. Use up to 40 letters.";
        if (name.Any(c => char.IsControl(c)) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "A name cannot have any of these: \\ / : * ? \" < > |";
        if (name != name.Trim() || name.StartsWith(".") || name.EndsWith(".")) return "A name cannot start or end with a dot or a space.";
        string first = name.Split('.')[0].Trim().ToUpperInvariant();
        if (first == "CON" || first == "PRN" || first == "AUX" || first == "NUL" || ((first.StartsWith("COM") || first.StartsWith("LPT")) && first.Length == 4)) return "Windows does not allow that name. Try another.";
        return null;
    }

    string FileOf(string name)
    {
        string wrong = Problem(name);
        if (wrong != null) throw new IOException(wrong);
        return Path.Combine(folder, name + ".txt");
    }

    public bool Has(string name) { return Problem(name) == null && File.Exists(FileOf(name)); }

    public List<Preset> List()
    {
        var list = new List<Preset>();
        if (!Directory.Exists(folder)) return list;
        foreach (string file in Directory.GetFiles(folder, "*.txt").OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).Take(MaxPresets))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (Problem(name) != null) continue;
            try
            {
                List<CrewMod> found = new FileInfo(file).Length > 65536 ? null : CrewCode.Read(File.ReadAllText(file));
                if (found != null) list.Add(new Preset { Name = name, Mods = found });
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return list;
    }

    public void Save(string name)
    {
        string file = FileOf(name);
        if (!File.Exists(file) && List().Count >= MaxPresets) throw new IOException("There are " + MaxPresets + " presets already. Delete one first.");
        Directory.CreateDirectory(folder);
        ModSettings.Put(file, System.Text.Encoding.ASCII.GetBytes(CrewCode.Make(mods.Now())));
    }

    public void Delete(string name)
    {
        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(FileOf(name), Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
    }

    // "More Dynamite (Charges at once 24)"
    public string Say(CrewMod m)
    {
        if (m.Settings.Count == 0) return m.Name;
        List<Setting> mine = mods.Settings(m.Folder);
        return m.Name + " (" + string.Join(", ", m.Settings.Select(s =>
        {
            Setting known = mine.FirstOrDefault(x => x.Key.Equals(s.Key, StringComparison.OrdinalIgnoreCase));
            return known == null ? s.Key + " " + s.Value : known.Label + " " + known.Show(s.Value);
        })) + ")";
    }

    public PresetPlan Plan(List<CrewMod> wanted)
    {
        var p = new PresetPlan();
        List<ModInfo> here = mods.List().Where(m => !m.Guest).ToList();     // presets hold Backhoe mods only
        foreach (ModInfo m in here.Where(m => m.CanSwitch))
        {
            CrewMod w = wanted.FirstOrDefault(x => x.Folder.Equals(m.Folder, StringComparison.OrdinalIgnoreCase));
            if (w == null) { if (m.Works) p.Off.Add(m); continue; }
            if (!m.Works) p.On.Add(m);
            List<Setting> mine = mods.Settings(m.Folder);
            Dictionary<string, string> change = ModSettings.Changes(mine, w.Settings);
            if (change.Count == 0) continue;
            p.Settings.Add(new KeyValuePair<ModInfo, Dictionary<string, string>>(m, change));
        }
        p.Missing.AddRange(wanted.Where(w => !here.Any(m => m.CanSwitch && m.Folder.Equals(w.Folder, StringComparison.OrdinalIgnoreCase))).Select(w => w.Name));
        if (p.On.Count > 0) p.Words.Add("Turn on: " + string.Join(", ", p.On.Select(m => m.Name)));
        if (p.Off.Count > 0) p.Words.Add("Turn off: " + string.Join(", ", p.Off.Select(m => m.Name)));
        foreach (var s in p.Settings) p.Words.Add(s.Key.Name + ": " + ModSettings.Say(mods.Settings(s.Key.Folder), s.Value));
        if (p.Missing.Count > 0) p.Words.Add("Not installed here, so left out: " + string.Join(", ", p.Missing));
        return p;
    }

    // All of it or none of it.
    public PresetPlan Use(List<CrewMod> wanted)
    {
        PresetPlan p = Plan(wanted);
        var old = p.Settings.ToDictionary(s => s.Key.Folder, s => mods.Settings(s.Key.Folder).Where(x => s.Value.ContainsKey(x.Key) && x.Value != "").ToDictionary(x => x.Key, x => x.Value));
        try { Do(p); }
        catch (Exception)
        {
            foreach (var o in old) { var one = o; Try(delegate { ModSettings.Save(Path.Combine(mods.ModsFolder, one.Key), one.Value); }); }
            foreach (ModInfo m in p.On) { ModInfo one = m; Try(delegate { mods.Switch(one, false); }); }
            foreach (ModInfo m in p.Off) { ModInfo one = m; Try(delegate { mods.Switch(one, true); }); }
            throw;
        }
        return p;
    }

    // ---- all of them off, and back on. The names of the ones that were on are kept until then.
    string Memory { get { return Path.Combine(folder, "was-on.list"); } }
    public List<ModInfo> Remembered()
    {
        try
        {
            if (!File.Exists(Memory)) return new List<ModInfo>();
            var names = new HashSet<string>(File.ReadAllLines(Memory), StringComparer.OrdinalIgnoreCase);
            return mods.List().Where(m => m.CanSwitch && !m.Works && names.Contains(m.Folder.TrimStart('_'))).ToList();
        }
        catch (IOException) { return new List<ModInfo>(); }
        catch (UnauthorizedAccessException) { return new List<ModInfo>(); }
    }

    public string SwitchAll(bool on)
    {
        List<ModInfo> all = mods.List().Where(m => m.CanSwitch && m.Works != on).ToList(), which = on ? Remembered() : all;
        // Nothing to go back to: all of them, but not one that crashed the game.
        if (on && which.Count == 0) which = all.Where(m => !m.Crashed).ToList();
        if (which.Count == 0) return "Nothing to turn " + (on ? "on." : "off.");
        if (!on)
        {
            Directory.CreateDirectory(folder);
            ModSettings.Put(Memory, System.Text.Encoding.UTF8.GetBytes(string.Join("\r\n", which.Select(m => m.Folder.TrimStart('_')))));
        }
        mods.SwitchAll(which, on);
        if (on) Try(delegate { File.Delete(Memory); });
        return which.Count + (which.Count == 1 ? " mod is " : " mods are ") + (on ? "on again." : "off. The same button turns " + (which.Count == 1 ? "it" : "them") + " back on.");
    }

    static void Try(Action a) { try { a(); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    void Do(PresetPlan p)
    {
        foreach (var s in p.Settings) ModSettings.Save(Path.Combine(mods.ModsFolder, s.Key.Folder), s.Value);
        foreach (ModInfo m in p.On) mods.Switch(m, true);
        foreach (ModInfo m in p.Off) mods.Switch(m, false);
    }
}
