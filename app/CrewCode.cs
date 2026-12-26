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
    public string Folder, Name, Version;
    public SortedDictionary<string, string> Settings = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}

public class CrewLine
{
    public string What, Why;
    public bool Good;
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
            if (all.Length < 5) return null;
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
            string[] p = line.Split('\t').Select(Clean).ToArray();
            if (p.Length == 4 && p[0] == "m" && p[1] != "")
            {
                if (mods.Count == MaxMods) return null;
                mods.Add(new CrewMod { Folder = p[1], Name = p[2] == "" ? p[1] : p[2], Version = p[3] });
            }
            else if (p.Length == 3 && p[0] == "s" && p[1] != "" && mods.Count > 0 && mods[mods.Count - 1].Settings.Count < MaxSettings)
                mods[mods.Count - 1].Settings[p[1]] = p[2];
        }
        return mods;
    }

    // ---- what is different here
    public static List<CrewLine> Compare(List<CrewMod> theirs, List<ModInfo> here, Func<string, SortedDictionary<string, string>> settingsHere)
    {
        var lines = new List<CrewLine>();
        foreach (CrewMod t in theirs)
        {
            string name = t.Name + (t.Version == "" ? "" : " " + t.Version);
            ModInfo m = here.FirstOrDefault(h => h.Folder.Equals(t.Folder, StringComparison.OrdinalIgnoreCase));
            if (m == null) { Add(lines, false, name, "You do not have it. Ask your friend for the zip, or where they got it."); continue; }
            var wrong = new List<string>();
            if (!m.Works) wrong.Add(m.CanSwitch ? "It is turned off here." : "It does not load here.");
            if (m.Version != t.Version)
            {
                Version a, b;
                bool both = Version.TryParse(m.Version, out a) & Version.TryParse(t.Version, out b);
                wrong.Add("You have " + (m.Version == "" ? "another version" : m.Version) + (both && a < b ? ", which is older." : both && a > b ? ", which is newer." : "."));
            }
            var mine = settingsHere(m.Folder);
            var other = t.Settings.Where(s => !mine.ContainsKey(s.Key) || mine[s.Key] != s.Value)
                                  .Select(s => s.Key + " is " + s.Value + " for them, " + (mine.ContainsKey(s.Key) ? mine[s.Key] : "not set") + " here").ToList();
            string settings = other.Count == 0 ? "" : other[0] + (other.Count > 1 ? ", and " + (other.Count - 1) + " more" : "") + ".";
            if (wrong.Count > 0) Add(lines, false, name, string.Join(" ", wrong) + (settings == "" ? "" : " " + settings));
            else Add(lines, true, name, settings == "" ? "The same here." : "Same version. " + settings);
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
