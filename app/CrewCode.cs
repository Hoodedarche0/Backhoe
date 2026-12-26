// A crew code is a short text that says which mods are on, their versions and their settings. A friend
// pastes it to see what is different on their PC. It holds nothing about the person or the PC, and
// reading one changes nothing: a code from a stranger can at worst show wrong names.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

public class CrewMod
{
    public string Folder, Name, Version, Page = "";
    public SortedDictionary<string, string> Settings = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}

public class CrewLine
{
    public string What, Why, Folder;
    public bool Good, Get;       // Get: it is missing or older here
    public int Different;        // how many settings are not the same
    public Dictionary<string, string> Change = new Dictionary<string, string>();   // the ones that can be copied from the friend
}

public static class CrewCode
{
    const string Start = "BACKHOE1-";
    const int MaxCode = 12000, MaxText = 65536, MaxMods = 64, MaxSettings = 64, MaxLength = 60;

    // ---- making one
    public static string Make(IEnumerable<CrewMod> mods)
    {
        var text = new StringBuilder();
        foreach (CrewMod m in mods.Take(MaxMods))
        {
            text.Append("m\t").Append(Clean(m.Folder)).Append('\t').Append(Clean(m.Name)).Append('\t').Append(Clean(m.Version)).Append('\n');
            // On a line of its own, so that Backhoe 0.10 and 0.11 can still read the code.
            if (ModUpdates.IsPage(m.Page)) text.Append("p\t").Append(m.Page).Append('\n');
            foreach (var s in m.Settings.Take(MaxSettings)) text.Append("s\t").Append(Clean(s.Key)).Append('\t').Append(Clean(s.Value)).Append('\n');
        }
        byte[] plain = Encoding.UTF8.GetBytes(text.ToString());
        using (var packed = new MemoryStream())
        {
            using (var d = new DeflateStream(packed, CompressionLevel.Optimal, true)) d.Write(plain, 0, plain.Length);
            byte[] body = packed.ToArray(), all = BitConverter.GetBytes(Sum(plain)).Concat(body).ToArray();
            return Start + Convert.ToBase64String(all).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
    }

    // ---- reading one. Null if it is not a whole crew code.
    public static List<CrewMod> Read(string code)
    {
        // Chat programs break long lines and add spaces.
        code = new string((code ?? "").Take(MaxCode + 1).Where(c => !char.IsWhiteSpace(c) && c != '`').ToArray());
        if (code.Length > MaxCode || !code.StartsWith(Start, StringComparison.OrdinalIgnoreCase)) return null;
        string b = code.Substring(Start.Length).Replace('-', '+').Replace('_', '/');
        string text;
        try
        {
            byte[] all = Convert.FromBase64String(b + new string('=', (4 - b.Length % 4) % 4));
            if (all.Length < 4) return null;      // no mods at all packs to nothing
            using (var d = new DeflateStream(new MemoryStream(all, 4, all.Length - 4), CompressionMode.Decompress))
            using (var plain = new MemoryStream())
            {
                var part = new byte[4096];
                int n;
                while ((n = d.Read(part, 0, part.Length)) > 0)
                {
                    if (plain.Length + n > MaxText) return null;
                    plain.Write(part, 0, n);
                }
                if (Sum(plain.ToArray()) != BitConverter.ToUInt32(all, 0)) return null;
                text = Encoding.UTF8.GetString(plain.ToArray());
            }
        }
        catch (FormatException) { return null; }
        catch (InvalidDataException) { return null; }
        var mods = new List<CrewMod>();
        foreach (string line in text.Split('\n'))
        {
            string[] raw = line.Split('\t'), p = raw.Select(Clean).ToArray();
            if (p.Length == 4 && p[0] == "m" && p[1] != "")
            {
                if (mods.Count == MaxMods) return null;
                mods.Add(new CrewMod { Folder = p[1], Name = p[2] == "" ? p[1] : p[2], Version = p[3] });
            }
            else if (p.Length == 2 && p[0] == "p" && mods.Count > 0 && ModUpdates.IsPage(raw[1])) mods[mods.Count - 1].Page = raw[1];
            else if (p.Length == 3 && p[0] == "s" && p[1] != "" && mods.Count > 0 && mods[mods.Count - 1].Settings.Count < MaxSettings)
                mods[mods.Count - 1].Settings[p[1]] = p[2];
        }
        return mods;
    }

    // ---- the same as text, for people
    public static string List(List<ModInfo> mods, string build)
    {
        var t = new StringBuilder("Dirt Town mods\r\n\r\n");
        var on = mods.Where(m => m.Works).ToList();
        foreach (ModInfo m in on)
        {
            string page = ModUpdates.PageOf(m);
            t.Append("- ").Append(Clean(m.Name)).Append(m.Version == "" ? " (no version given)" : " " + Clean(m.Version)).Append("\r\n");
            if (page != "") t.Append("  ").Append(page).Append("/releases\r\n");
        }
        if (on.Count == 0) t.Append("No mods are on.\r\n");
        t.Append("\r\n");
        if (!string.IsNullOrEmpty(build)) t.Append("Game version: ").Append(build).Append("\r\n");
        t.Append("Get Backhoe first: ").Append(Health.SetupPage).Append("\r\n");
        return t.ToString();
    }

    // ---- what is different here
    public static List<CrewLine> Compare(List<CrewMod> theirs, List<ModInfo> here, Func<string, List<Setting>> settingsHere)
    {
        var lines = new List<CrewLine>();
        foreach (CrewMod t in theirs)
        {
            string name = t.Name + (t.Version == "" ? "" : " " + t.Version);
            ModInfo m = here.FirstOrDefault(h => h.Folder.Equals(t.Folder, StringComparison.OrdinalIgnoreCase));
            if (m == null)
            {
                Add(lines, false, name, ModUpdates.IsKnown(t.Folder) ? "You do not have it. Click Get to add it." :
                                        t.Page != "" ? "You do not have it. Your friend's copy says it is from " + t.Page.Substring(8) : "You do not have it. Ask your friend for the zip, or where they got it.");
                lines[lines.Count - 1].Folder = t.Folder;
                lines[lines.Count - 1].Get = true;
                continue;
            }
            var wrong = new List<string>();
            bool older = false;
            if (!m.Works) wrong.Add(m.CanSwitch ? "It is turned off here." : "It does not load here.");
            if (m.Version != t.Version)
            {
                Version a, b;
                bool both = Version.TryParse(m.Version, out a) & Version.TryParse(t.Version, out b);
                older = both ? a < b : m.Version == "";
                wrong.Add("You have " + (m.Version == "" ? "another version" : m.Version) + (both && a < b ? ", which is older." : both && a > b ? ", which is newer." : "."));
            }
            var mine = settingsHere(m.Folder);
            var other = new List<string>();
            foreach (var s in t.Settings)
            {
                Setting my = mine.FirstOrDefault(x => x.Key.Equals(s.Key, StringComparison.OrdinalIgnoreCase));
                if (my == null) other.Add(s.Key + " is " + s.Value + " for them, not set here");
                else if (my.Value != s.Value) other.Add(my.Label + " is " + my.Show(s.Value) + " for them, " + my.Show(my.Value) + " here");
            }
            string settings = other.Count == 0 ? "" : other[0] + (other.Count > 1 ? ", and " + (other.Count - 1) + " more" : "") + ".";
            if (wrong.Count > 0) Add(lines, false, name, string.Join(" ", wrong) + (settings == "" ? "" : " " + settings));
            else Add(lines, true, name, settings == "" ? "The same here." : "Same version. " + settings);
            lines[lines.Count - 1].Folder = t.Folder;
            lines[lines.Count - 1].Get = older;
            lines[lines.Count - 1].Different = other.Count;
            lines[lines.Count - 1].Change = ModSettings.Changes(mine, t.Settings);
        }
        foreach (ModInfo m in here.Where(h => h.Works && !theirs.Any(t => t.Folder.Equals(h.Folder, StringComparison.OrdinalIgnoreCase))))
            Add(lines, true, m.Name + (m.Version == "" ? "" : " " + m.Version), "Only you have it on.");
        return lines.OrderBy(l => l.Good).ToList();
    }

    static void Add(List<CrewLine> lines, bool good, string what, string why) { lines.Add(new CrewLine { Good = good, What = what, Why = why }); }

    // Short, one line, and nothing invisible that could disguise a name.
    static string Clean(string s)
    {
        return new string((s ?? "").Where(c => !char.IsControl(c) && !char.IsSurrogate(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).Take(MaxLength).ToArray()).Trim();
    }

    // FNV-1a. Only to notice a code that was cut short.
    static uint Sum(byte[] b)
    {
        uint h = 2166136261;
        foreach (byte x in b) h = unchecked((h ^ x) * 16777619);
        return h;
    }
}
