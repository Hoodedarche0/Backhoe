// What the other loader's mods say about themselves in their mod.toml: which mods they need, and their
// settings. The values of those are in mod_configs\<id>.ini, as "name = value" lines that the loader reads.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

public static class OtherMods
{
    const int MaxSettings = 60;
    static readonly Regex GoodId = new Regex(@"\A[A-Za-z0-9 ()+,._-]{1,80}\z");
    static readonly string[] yes = { "true", "yes", "on", "1" }, no = { "false", "no", "off", "0" };

    // requires = ["a", "b"], above the first [section]
    public static List<string> Requires(IEnumerable<string> toml)
    {
        string top = string.Join("\n", toml.Select(l => l.Trim().TrimStart('\uFEFF')).TakeWhile(l => !l.StartsWith("[")).Where(l => !l.StartsWith("#")));
        Match m = Regex.Match(top, @"(?:\A|\n)requires\s*=\s*\[([^\]]*)\]");
        return !m.Success ? new List<string>() : Regex.Matches(m.Groups[1].Value, "\"([^\"]{1,80})\"|'([^']{1,80})'").Cast<Match>().Select(x => x.Groups[1].Value + x.Groups[2].Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    // Where to get a mod that others need. By the name the loader knows it by.
    static readonly string[][] known = { new[] { "dirttown_hand_tools", "Hand Tools", "https://www.nexusmods.com/dirttown/mods/902" } };
    // Two that do not go together, in the words of whoever made one of them: a name, part of the other's title, and why.
    static readonly string[][] clashes = { new[] { "concrete", "native asphalt", "Both change the game's asphalt." } };

    static string NameOf(string id) { string[] k = known.FirstOrDefault(x => x[0].Equals(id, StringComparison.OrdinalIgnoreCase)); return k != null ? k[1] : Catalog.BuiltIn().Where(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase)).Select(c => c.Name).FirstOrDefault() ?? id; }
    static string PageOf(string id) { string[] k = known.FirstOrDefault(x => x[0].Equals(id, StringComparison.OrdinalIgnoreCase)); return k != null ? k[2] : Catalog.BuiltIn().Where(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase)).Select(c => c.Page).FirstOrDefault(); }
    static IEnumerable<string> Needs(ModInfo m) { return m.Parts.Values.SelectMany(t => Requires(t)).Distinct(StringComparer.OrdinalIgnoreCase).Where(n => !m.Parts.ContainsKey(n)); }

    // What a zip needs that is not here yet.
    public static List<string> Lacks(string zip, List<ModInfo> here)
    {
        var m = new ModInfo { Name = Path.GetFileNameWithoutExtension(zip) };
        ModZip.ReadOther(zip, m);
        return Needs(m).Where(n => !here.Any(h => h.Parts.ContainsKey(n) || h.Folder.TrimStart('_').Equals(n, StringComparison.OrdinalIgnoreCase))).Select(n => m.Name + " also needs the mod " + NameOf(n) + ", which is not here. Add that one too.").ToList();
    }

    // For the Health check: a mod that needs another, one that is here twice, and two that do not go together.
    public static void Check(ModStore store, List<ModInfo> mods, List<HealthItem> list, Action<string> openPage)
    {
        List<ModInfo> on = mods.Where(m => m.Guest && m.Works && !m.Misplaced).ToList();
        foreach (ModInfo m in on)
            foreach (string need in Needs(m))
            {
                if (on.Any(x => x.Parts.ContainsKey(need))) continue;
                ModInfo off = mods.FirstOrDefault(x => x.Guest && !x.Works && x.Parts.ContainsKey(need));
                if (off != null) { Health.Bad(list, m.Name + " needs " + off.Name + ", which is off.", "It does nothing without it.", "Turn it on", delegate { store.Switch(off, true); }); continue; }
                string page = PageOf(need);
                Health.Bad(list, m.Name + " needs " + NameOf(need) + ", which is not here.", "It does nothing until you add that mod too." + (page == null ? " Look for it on the page where you got " + m.Name + "." : ""), page == null ? null : "Open its page", page == null || openPage == null ? (Action)null : delegate { openPage(page); });
            }
        for (int i = 0; i < on.Count; i++)
            for (int k = i + 1; k < on.Count; k++)
            {
                ModInfo a = on[i], b = on[k];
                if (a.Parts.Keys.Any(p => b.Parts.ContainsKey(p)))
                {
                    Version va, vb;
                    Version.TryParse(a.Version, out va); Version.TryParse(b.Version, out vb);
                    ModInfo extra = va != null && vb != null && va != vb ? (va < vb ? a : b) : a.Folder.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? a : b;
                    Health.Bad(list, extra.Name + " is here twice.", "Only one of them is used, and it may not be the newest.", "Turn off " + extra.Folder, delegate { store.Switch(extra, false); });
                }
                foreach (string[] c in clashes)
                {
                    ModInfo one = a.Parts.ContainsKey(c[0]) ? a : b.Parts.ContainsKey(c[0]) ? b : null, two = one == a ? b : a;
                    if (one != null && two.Name.IndexOf(c[1], StringComparison.OrdinalIgnoreCase) >= 0) Health.Bad(list, one.Name + " and " + two.Name + " do not go together.", c[2] + " Use one or the other.", "Turn off " + two.Name, delegate { store.Switch(two, false); });
                }
            }
        // The loader writes down when two mods bring the same file of the game. That can be on purpose, so it is no problem.
        foreach (var pair in SameFiles(Path.Combine(store.ModsFolder, "modloader.log")))
        {
            ModInfo a = on.FirstOrDefault(m => m.Parts.ContainsKey(pair.Key[0])), b = on.FirstOrDefault(m => m.Parts.ContainsKey(pair.Key[1]));
            if (a != null && b != null && a != b) Health.Good(list, a.Name + " and " + b.Name + " change the same " + (pair.Value == 1 ? "file" : pair.Value + " files") + " of the game.", "The ones from " + a.Name + " are used. If one of the two acts strangely, try them one at a time.");
        }
    }

    // mod <winner>: CONFLICT, <file> also comes from <other> (<winner> wins)
    static List<KeyValuePair<string[], int>> SameFiles(string log)
    {
        var all = new List<KeyValuePair<string[], int>>();
        try
        {
            if (!File.Exists(log) || new FileInfo(log).Length > 4 << 20) return all;
            using (var s = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(s))
                return r.ReadToEnd().Split('\n').Select(l => Regex.Match(l, @"\bmod ([^:]{1,80}): CONFLICT, .+ also comes from (.{1,80}) \((.{1,80}) wins\)")).Where(m => m.Success)
                    .GroupBy(m => m.Groups[1].Value + "\n" + m.Groups[2].Value, StringComparer.OrdinalIgnoreCase).Take(10).Select(g => new KeyValuePair<string[], int>(g.Key.Split('\n'), g.Count())).ToList();
        }
        catch (IOException) { return all; }
        catch (UnauthorizedAccessException) { return all; }
    }

    static string FileOf(string configs, string id)
    {
        if (!GoodId.IsMatch(id) || id != id.Trim() || id.StartsWith(".") || id.EndsWith(".")) return null;
        return Path.Combine(configs, id + ".ini");
    }

    public static List<Setting> Settings(IEnumerable<string> toml, string configs, string id)
    {
        var list = new List<Setting>();
        string file = FileOf(configs, id);
        if (file == null) return list;
        Setting now = null;
        foreach (string raw in toml)
        {
            string line = raw.Trim();
            if (line.StartsWith("[")) { now = Regex.IsMatch(line, @"\A\[\[\s*setting\s*\]\]") && list.Count < MaxSettings ? new Setting { Kind = SettingKind.Text, Default = "", Most = 200 } : null; continue; }
            Match m = now == null ? Match.Empty : Regex.Match(line, "\\A(name|default|help)\\s*=\\s*(?:\"((?:[^\"\\\\]|\\\\.)*)\"|'([^']*)'|([^\\s#]+))");
            if (!m.Success) continue;
            string v = m.Groups[2].Success ? Regex.Replace(m.Groups[2].Value, @"\\(.)", "$1") : m.Groups[3].Value + m.Groups[4].Value;
            v = new string(v.Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (m.Groups[1].Value == "name" && v != "" && v.Length <= 60 && !v.Contains("=") && !list.Any(s => Guest.NameOf(s.Key) == Guest.NameOf(v))) { now.Key = v; now.Label = char.ToUpper(v[0]) + v.Substring(1); list.Add(now); }
            if (m.Groups[1].Value == "default") now.Default = v;
            if (m.Groups[1].Value == "help") now.Help = v.Length > 300 ? v.Substring(0, 300) : v;
        }
        Dictionary<string, string> values = Values(file);
        foreach (Setting s in list)
        {
            string v;
            if (!values.TryGetValue(Guest.NameOf(s.Key), out v)) v = s.Default;
            s.Value = v;
            string d = s.Default.ToLowerInvariant(), low = v.ToLowerInvariant();
            // 1 and 0 may be numbers, so only words make a switch.
            if ((Array.IndexOf(yes, d, 0, 3) < 0 && Array.IndexOf(no, d, 0, 3) < 0) || (!yes.Contains(low) && !no.Contains(low))) continue;
            s.Kind = SettingKind.Switch; s.Min = 0; s.Max = 1;
            s.Words = Array.IndexOf(new[] { "yes", "no" }, d) >= 0 ? new[] { "no", "yes" } : Array.IndexOf(new[] { "on", "off" }, d) >= 0 ? new[] { "off", "on" } : new[] { "false", "true" };
            s.Value = yes.Contains(low) ? "1" : "0";
            s.Default = yes.Contains(d) ? "1" : "0";
        }
        return list;
    }

    static Dictionary<string, string> Values(string file)
    {
        var all = new Dictionary<string, string>();
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length < 1 << 18)
                foreach (string l in File.ReadAllLines(file)) { string key = Guest.KeyOf(l); if (key != "") all[key] = l.Substring(l.IndexOf('=') + 1).Split('#')[0].Trim(); }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return all;
    }

    // Changes those lines and leaves every other letter of the file alone. The loader adds what is missing.
    public static void Save(List<Setting> known, string configs, string id, IDictionary<string, string> change)
    {
        string file = FileOf(configs, id);
        if (file == null) throw new IOException("This mod has a name that cannot be used here.");
        Encoding bytes = Encoding.GetEncoding(28591);
        string text = File.Exists(file) ? bytes.GetString(File.ReadAllBytes(file)) : "";
        if (text.Length > 1 << 18) throw new IOException("Its settings file is too big.");
        List<string> lines = text.Split('\n').ToList();
        foreach (var c in change)
        {
            Setting s = known.First(k => k.Key == c.Key);
            if (c.Value == "" && s.Kind == SettingKind.Text && s.Default != "") throw new IOException(s.Label + " cannot be empty.");
            if (c.Value.Contains("#")) throw new IOException(s.Label + " cannot have a # in it.");       // the loader takes the rest for a note
            if (s.Problem(c.Value) != null) throw new IOException(s.Label + " " + s.Problem(c.Value) + ".");
            string key = Guest.NameOf(s.Key), line = s.Key + " = " + (s.Words != null ? s.Words[c.Value == "1" ? 1 : 0] : c.Value);
            bool found = false;
            for (int i = 0; i < lines.Count; i++) if (Guest.KeyOf(lines[i]) == key) { int note = lines[i].IndexOf('#'); lines[i] = line + (note >= 0 ? "  " + lines[i].Substring(note).TrimEnd('\r') : "") + (lines[i].EndsWith("\r") ? "\r" : ""); found = true; }
            if (found) continue;
            while (lines.Count > 0 && lines[lines.Count - 1].Trim() == "") lines.RemoveAt(lines.Count - 1);
            if (lines.Count > 0 && !lines[lines.Count - 1].EndsWith("\r")) lines[lines.Count - 1] += "\r";
            lines.Add(line + "\r");
            lines.Add("");
        }
        Directory.CreateDirectory(configs);
        ModSettings.Put(file, bytes.GetBytes(string.Join("\n", lines)));
    }
}
