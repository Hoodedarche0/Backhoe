// What is different since the last look, in a few words. For the Refresh buttons.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// One line per thing: a key, a name for people, and everything about it that matters.
public class Snapshot : Dictionary<string, KeyValuePair<string, string>>
{
    public Snapshot() : base(StringComparer.OrdinalIgnoreCase) { }
}

public static class Changes
{
    public static Snapshot Of(ModStore store, List<ModInfo> mods)
    {
        var look = new Snapshot();
        foreach (ModInfo m in mods)
        {
            string settings = m.HasSettings ? string.Join(",", store.Settings(m.Folder).Select(s => s.Key + "=" + s.Value)) : "";
            look[m.Folder] = new KeyValuePair<string, string>(m.Name, m.Version + "|" + m.State + "|" + settings);
        }
        return look;
    }

    public static Snapshot Of(List<Backup> backups)
    {
        var look = new Snapshot();
        foreach (Backup b in backups) look[Path.GetFileName(b.Path)] = new KeyValuePair<string, string>("", b.Files + "|" + b.Bytes);
        return look;
    }

    static List<string> New(Snapshot old, Snapshot now) { return now.Where(n => !old.ContainsKey(n.Key)).Select(n => n.Value.Key).ToList(); }
    static List<string> Other(Snapshot old, Snapshot now) { return now.Where(n => old.ContainsKey(n.Key) && old[n.Key].Value != n.Value.Value).Select(n => n.Value.Key).ToList(); }

    public static string InMods(Snapshot old, Snapshot now)
    {
        List<string> fresh = New(old, now), gone = New(now, old), other = Other(old, now);
        if (fresh.Count + gone.Count + other.Count == 0) return "Nothing has changed.";
        var parts = new List<string>();
        if (fresh.Count > 0) parts.Add("New: " + string.Join(", ", fresh) + ".");
        if (gone.Count > 0) parts.Add("Gone: " + string.Join(", ", gone) + ".");
        if (other.Count > 0) parts.Add("Changed: " + string.Join(", ", other) + ".");
        string all = string.Join(" ", parts);
        if (all.Length <= 64) return all;
        parts.Clear();                                   // too long for one line
        if (fresh.Count > 0) parts.Add(fresh.Count + " new");
        if (gone.Count > 0) parts.Add(gone.Count + " gone");
        if (other.Count > 0) parts.Add(other.Count + " changed");
        return "Mods: " + string.Join(", ", parts) + ".";
    }

    // same: whether the saves are the same as in the newest backup, or null if there are none of either.
    public static string InBackups(Snapshot old, Snapshot now, bool? same)
    {
        int fresh = New(old, now).Count, gone = New(now, old).Count, other = Other(old, now).Count;
        var parts = new List<string>();
        if (fresh > 0) parts.Add(fresh + (fresh == 1 ? " new backup" : " new backups"));
        if (gone > 0) parts.Add(gone + (gone == 1 ? " backup is gone" : " backups are gone"));
        if (other > 0) parts.Add(other + (other == 1 ? " backup changed" : " backups changed"));
        return (parts.Count == 0 ? "No change in your backups." : string.Join(", ", parts) + ".") +
               (same == null ? "" : same.Value ? " The newest has your latest saves." : " Your saves are newer than all of them.");
    }
}
