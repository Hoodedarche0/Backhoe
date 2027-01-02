// A mod's settings. The values live in its config.ini, which the mod reads. A mod can also bring a
// settings.ini that says what each one means and what it may be:
//
//     [max_charges]
//     label = Charges at once
//     help = How many loaded charges you can have. The game allows 3.
//     type = number            (or switch, 0 and 1, or text)
//     min = 3
//     max = 99
//     default = 12
//
// Without that file, the keys in config.ini are shown with the comments above them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

public enum SettingKind { Number, Switch, Text }

public class Setting
{
    public string Key, Label, Help = "", Value = "", Default;     // Default: null if the mod does not say
    public SettingKind Kind;
    public int Min = -1000000, Max = 1000000;
    public int Most = 60;           // letters in a text
    public string[] Words;          // how a switch is written, off and on, if not as 0 and 1. See OtherMods.cs

    public string Show(string v) { return v == "" ? "not set" : Kind != SettingKind.Switch ? v : v == "0" ? "off" : "on"; }

    // Null if a value is fine, or what is wrong with it.
    public string Problem(string v)
    {
        if (Kind == SettingKind.Text) return v.Length > Most ? "is too long" : v.Any(char.IsControl) || v.Any(c => c > 126) ? "has a letter that mods cannot read" : null;
        int n;
        if (!int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n)) return "is not a whole number";
        return n < Min || n > Max ? "must be " + Min + " to " + Max : null;
    }
}

public static class ModSettings
{
    const int MaxSettings = 40, MaxFile = 65536;
    static readonly Regex GoodKey = new Regex(@"\A[A-Za-z0-9_.-]{1,60}\z");

    public static bool Any(string folder) { return Load(folder).Count > 0; }

    public static List<Setting> Load(string folder)
    {
        var list = new List<Setting>();
        // What the mod says about its settings
        Setting now = null;
        foreach (string raw in Lines(Path.Combine(folder, "settings.ini")))
        {
            string line = raw.Trim();
            if (line.StartsWith("[") && line.EndsWith("]"))
            {
                string key = line.Substring(1, line.Length - 2).Trim();
                now = GoodKey.IsMatch(key) && list.Count < MaxSettings && !list.Any(s => Same(s.Key, key)) ? new Setting { Key = key, Label = key } : null;
                if (now != null) list.Add(now);
                continue;
            }
            int eq = line.IndexOf('=');
            if (now == null || eq < 1 || line.StartsWith(";")) continue;
            string value = Clean(line.Substring(eq + 1), 200);
            int n;
            bool number = int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
            switch (line.Substring(0, eq).Trim().ToLowerInvariant())
            {
                case "label": if (value != "") now.Label = Clean(value, 50); break;
                case "help": now.Help = value; break;
                case "type": now.Kind = value == "switch" ? SettingKind.Switch : value == "text" ? SettingKind.Text : SettingKind.Number; break;
                case "min": if (number) now.Min = n; break;
                case "max": if (number) now.Max = n; break;
                case "default": now.Default = Clean(value, 60); break;
            }
        }
        foreach (Setting s in list)
        {
            if (s.Kind == SettingKind.Switch) { s.Min = 0; s.Max = 1; }
            if (s.Min > s.Max) { s.Min = -1000000; s.Max = 1000000; }
            if (s.Default != null && s.Problem(s.Default) != null) s.Default = null;
            s.Value = s.Default ?? "";
        }
        bool described = list.Count > 0;

        // What they are now
        bool inside = false;
        var above = new List<string>();
        foreach (string raw in Lines(Path.Combine(folder, "config.ini")))
        {
            string line = raw.Trim();
            if (line == "" || line.StartsWith("[")) { above.Clear(); if (line != "") inside = IsSettings(line); continue; }
            if (line.StartsWith(";")) { above.Add(Clean(line.TrimStart(';'), 200)); continue; }
            int eq = line.IndexOf('=');
            if (!inside || eq < 1) continue;
            string key = line.Substring(0, eq).Trim(), value = Clean(line.Substring(eq + 1), 60);
            Setting s = list.FirstOrDefault(x => Same(x.Key, key));
            if (s != null) s.Value = value;
            else if (!described && GoodKey.IsMatch(key) && list.Count < MaxSettings)
            {
                int n;
                list.Add(new Setting { Key = key, Label = key, Value = value, Help = Clean(string.Join(" ", above), 200), Kind = int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n) ? SettingKind.Number : SettingKind.Text });
            }
            above.Clear();
        }
        return list;
    }

    // Which of these values are different here, and may be used here. A mod's own range always counts.
    public static Dictionary<string, string> Changes(List<Setting> mine, IDictionary<string, string> wanted)
    {
        var change = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Setting s in mine)
        {
            string v = wanted.Where(w => Same(w.Key, s.Key)).Select(w => w.Value).FirstOrDefault();
            if (v != null && v != s.Value && s.Problem(v) == null) change[s.Key] = v;
        }
        return change;
    }

    // "Charges at once 24 (now 12)"
    public static string Say(List<Setting> mine, IDictionary<string, string> change)
    {
        return string.Join(", ", mine.Where(s => change.ContainsKey(s.Key)).Select(s => s.Label + " " + s.Show(change[s.Key]) + " (now " + s.Show(s.Value) + ")"));
    }

    // Changes the values in config.ini and leaves every other letter of it alone.
    public static void Save(string folder, IDictionary<string, string> values)
    {
        List<Setting> known = Load(folder);
        foreach (var v in values)
        {
            Setting s = known.FirstOrDefault(k => Same(k.Key, v.Key));
            string problem = s == null ? "is not a setting of this mod" : s.Problem(v.Value);
            if (problem != null) throw new IOException((s == null ? v.Key : s.Label) + " " + problem + ".");
        }
        string file = Path.Combine(folder, "config.ini");
        // Bytes as they are, so letters in someone's comments survive whatever they were saved as.
        Encoding bytes = Encoding.GetEncoding(28591);
        string text = File.Exists(file) ? bytes.GetString(File.ReadAllBytes(file)) : "";
        if (text.Length > MaxFile) throw new IOException("config.ini is too big.");
        string end = text.Contains("\r\n") || !text.Contains("\n") ? "\r\n" : "\n";
        var left = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
        var lines = text.Split('\n').ToList();
        bool inside = false;
        int last = -1;                                  // the last used line of [settings]
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i].Trim();
            if (line.StartsWith("[")) { inside = IsSettings(line); if (inside && last < 0) last = i; continue; }
            int eq = lines[i].IndexOf('=');
            if (!inside || line == "" || line.StartsWith(";") || eq < 1) continue;
            last = i;
            string key = lines[i].Substring(0, eq).Trim(), value;
            if (!left.TryGetValue(key, out value)) continue;
            string old = lines[i].Substring(eq + 1);
            string space = old.Substring(0, old.Length - old.TrimStart(' ', '\t').Length);
            lines[i] = lines[i].Substring(0, eq + 1) + space + value + (old.EndsWith("\r") ? "\r" : "");
            left.Remove(key);
        }
        if (left.Count > 0)
        {
            string cr = end == "\r\n" ? "\r" : "";
            var add = left.Select(v => v.Key + " = " + v.Value + cr).ToList();
            if (last < 0)
            {
                if (lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1); else if (!lines[lines.Count - 1].EndsWith("\r")) lines[lines.Count - 1] += cr;
                add.Insert(0, "[settings]" + cr);
                add.Add("");
                last = lines.Count - 1;
            }
            else if (last == lines.Count - 1) { if (!lines[last].EndsWith("\r")) lines[last] += cr; add.Add(""); }
            lines.InsertRange(last + 1, add);
        }
        // Whole or not at all, even if the power goes.
        Put(file, bytes.GetBytes(string.Join("\n", lines)));
    }

    // Also used for presets.
    public static void Put(string file, byte[] what)
    {
        string fresh = file + ".new";
        try
        {
            File.WriteAllBytes(fresh, what);
            if (!File.Exists(file)) { File.Move(fresh, file); return; }
            File.SetAttributes(file, File.GetAttributes(file) & ~FileAttributes.ReadOnly);
            File.Replace(fresh, file, null);
        }
        catch (Exception)
        {
            try { File.Delete(fresh); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    static bool IsSettings(string line) { return line.Equals("[settings]", StringComparison.OrdinalIgnoreCase); }
    static bool Same(string a, string b) { return a.Equals(b, StringComparison.OrdinalIgnoreCase); }
    static string Clean(string s, int most)
    {
        string t = new string(s.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return t.Length > most ? t.Substring(0, most).Trim() : t;
    }

    static string[] Lines(string file)
    {
        try { if (File.Exists(file) && new FileInfo(file).Length <= MaxFile) return File.ReadAllText(file).Split('\n'); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return new string[0];
    }
}
