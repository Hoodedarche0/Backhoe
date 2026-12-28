// The mods Dirt Town looks after by itself, to look at. It keeps them beside its saves, in three folders:
//     mods            put there by hand, or by the other loader
//     workshop-mods   machines and buildings from the Steam Workshop
//     workshop        maps from the Steam Workshop
// Nothing in there is ever changed from here. Steam and the game's own MODS page do that.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

public class GameMod
{
    public string Id = "", Name, By = "", Version = "", Steam = "";    // Steam: the number of its Workshop page, or ""
    public bool Map, FromLoader, Off;
    public string Trouble;          // why the game does not use it, or null
    public string Note = "";
    public string Page { get { return "https://steamcommunity.com/sharedfiles/filedetails/?id=" + Steam; } }

    public string About
    {
        get
        {
            string s = Steam != "" ? (Map ? "Steam map" : "Steam mod") : FromLoader ? "From the other loader" : "Put here by hand";
            if (Version != "") s += ", version " + Version;
            if (By != "") s += ", by " + By;
            return Trouble ?? s + (Off ? ". Switched off in the game" : "") + (Note == "" ? "" : ". " + Note);
        }
    }
}

public static class GameMods
{
    // The folder of whoever played last on this PC, or null.
    public static string Folder()
    {
        try
        {
            string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dirt Town");
            if (!Directory.Exists(data)) return null;
            return Directory.GetDirectories(data).Where(d => new[] { "mods", "workshop-mods", "workshop" }.Any(n => Directory.Exists(Path.Combine(d, n))))
                .OrderByDescending(d => { FileInfo log = LastLog(d); return log == null ? DateTime.MinValue : log.LastWriteTimeUtc; }).FirstOrDefault();
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    static FileInfo LastLog(string folder)
    {
        var logs = new DirectoryInfo(Path.Combine(folder, "log"));
        return logs.Exists ? logs.GetFiles("run.*.log").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault() : null;
    }

    public static List<GameMod> List()
    {
        var list = new List<GameMod>();
        string folder = Folder();
        if (folder == null) return list;
        foreach (string kind in new[] { "mods", "workshop-mods", "workshop" })
        {
            string from = Path.Combine(folder, kind);
            if (!Directory.Exists(from)) continue;
            foreach (string dir in Directory.GetDirectories(from))
            {
                try { GameMod m = Read(dir, kind); if (m != null) list.Add(m); }
                catch (IOException) { }                     // Steam may be busy with it
                catch (UnauthorizedAccessException) { }
            }
        }
        try { ReadLog(LastLog(folder), list); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return list.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    static GameMod Read(string dir, string kind)
    {
        string name = Path.GetFileName(dir);
        if (name.StartsWith(".")) return null;
        var m = new GameMod { Id = name, Name = name, Steam = kind != "mods" && Regex.IsMatch(name, @"\A[0-9]{1,12}\z") ? name : "", Map = kind == "workshop" };
        if (m.Map)
        {
            string map = Directory.GetFiles(dir, "*.toml").FirstOrDefault(f => !Path.GetFileName(f).Equals("workshop.toml", StringComparison.OrdinalIgnoreCase));
            if (map == null) return null;
            m.Id = Path.GetFileNameWithoutExtension(map);
            string title = m.Id.Replace('_', ' ').Trim();
            m.Name = title == "" ? name : char.ToUpper(title[0]) + title.Substring(1);
            m.By = Value(Top(Path.Combine(dir, "workshop.toml")), "author");
            return m;
        }
        string toml = Path.Combine(dir, "mod.toml");
        if (!File.Exists(toml)) return null;
        List<string> top = Top(toml);
        string id = Value(top, "id"), called = Value(top, "name");
        if (id != "") m.Id = id;
        m.Name = called != "" ? called : m.Id;
        m.By = Value(top, "author");
        m.Version = Value(top, "version");
        m.FromLoader = File.Exists(Path.Combine(dir, ".modloader"));
        return m;
    }

    // What stands above the first [section]. A map is many megabytes, so never the whole file.
    static List<string> Top(string file)
    {
        var top = new List<string>();
        if (!File.Exists(file)) return top;
        using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(s))
        {
            string line;
            while (top.Count < 60 && (line = r.ReadLine()) != null && !line.TrimStart().StartsWith("[")) top.Add(line.Trim().TrimStart('\uFEFF'));
        }
        return top;
    }

    // key = "words", key = 'words' or key = 12
    static string Value(List<string> top, string key)
    {
        foreach (string line in top)
        {
            Match m = Regex.Match(line, "\\A" + key + "\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([0-9][0-9.]{0,20}))");
            if (!m.Success) continue;
            string v = m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value;
            v = new string(v.Where(c => !char.IsControl(c)).ToArray()).Trim();
            return v.Length > 60 ? v.Substring(0, 60).Trim() + "..." : v;
        }
        return "";
    }

    // What the game said about them the last time it ran.
    static void ReadLog(FileInfo log, List<GameMod> list)
    {
        if (log == null) return;
        // The game may be writing it.
        using (var s = new FileStream(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(s))
        {
            string line;
            while ((line = r.ReadLine()) != null)
            {
                if (line.IndexOf("mod", StringComparison.Ordinal) < 0 && !line.StartsWith("workshop item")) continue;
                if (line.Length > 1000) line = line.Substring(0, 1000);
                Match no = Regex.Match(line, @"\bmod: (refused|inactive) .*?[\\/](mods|workshop-mods)[\\/]([^\\/:]+): (.+)");
                if (no.Success)
                {
                    bool steam = no.Groups[2].Value == "workshop-mods";
                    GameMod bad = list.FirstOrDefault(m => !m.Map && (steam ? m.Steam == no.Groups[3].Value : m.Steam == "" && m.Id.Equals(no.Groups[3].Value, StringComparison.OrdinalIgnoreCase)));
                    if (bad == null) continue;
                    string why = no.Groups[4].Value;
                    bad.Trouble = why.StartsWith("needs a newer game") ? "Waiting: it needs a newer version of the game" : ZipHelp.Refusal(why);
                    continue;
                }
                Match waits = Regex.Match(line, @"\Aworkshop item ([0-9]+): the author's update waits, a save stands on");
                if (waits.Success)
                {
                    foreach (GameMod m in list.Where(m => m.Steam == waits.Groups[1].Value)) m.Note = "An update waits, because a save uses it";
                    continue;
                }
                Match said = Regex.Match(line, @"\bmod:? (?:'([^']+)' switched (on|off)\b|loaded '([^']+)')");
                if (!said.Success) continue;
                string id = said.Groups[1].Success ? said.Groups[1].Value : said.Groups[3].Value;
                foreach (GameMod m in list.Where(m => !m.Map && m.Id.Equals(id, StringComparison.OrdinalIgnoreCase))) m.Off = said.Groups[2].Value == "off";
            }
        }
    }
}
