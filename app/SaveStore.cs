// Backs up and restores Dirt Town saves. No user interface in here.
//
// A restore never edits saves in place. The backup is copied next to the live folder first,
// then the two folders swap names. If the PC dies at any point, Recover() sorts it out.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualBasic.FileIO;

public class Backup
{
    public string Path;
    public DateTime When;
    public bool BeforeRestore;    // made automatically by a restore
    public bool BeforePlaying;    // made automatically by the Play button
    public int Files;
    public long Bytes;
}

// A problem with a message that can be shown as it is.
public class SaveException : Exception
{
    public SaveException(string message, Exception inner = null) : base(message, inner) { }
}

public class SaveStore
{
    const string Stamp = "yyyy-MM-dd_HH-mm-ss";
    const string Auto = "_before-restore", Playing = "_before-playing";
    const int KeepPlaying = 10;
    // Folders inside an account that hold no saves. The installer skips the same ones.
    static readonly string[] Skipped = { "dumps", "log", "movies", "photos", "remote-mods", "workshop-mods" };

    readonly string live, incoming, outgoing, backups;

    public SaveStore() : this(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)) { }
    public SaveStore(string root)
    {
        live = Path.Combine(root, "Dirt Town");
        incoming = live + ".restoring";
        outgoing = live + ".replaced";
        backups = Path.Combine(root, "Dirt Town Save Backups");
    }

    public string BackupFolder { get { return backups; } }

    public static bool GameIsRunning()
    {
        Process[] found = Process.GetProcessesByName("dirttown");
        foreach (Process p in found) p.Dispose();
        return found.Length > 0;
    }

    public bool HasSaves { get { return Directory.Exists(live) && AllFiles(live, 0).Any(); } }

    public List<Backup> List()
    {
        var list = new List<Backup>();
        if (!Directory.Exists(backups)) return list;
        foreach (string dir in Directory.GetDirectories(backups))
        {
            string name = Path.GetFileName(dir);
            bool auto = name.EndsWith(Auto, StringComparison.Ordinal);
            if (auto) name = name.Substring(0, name.Length - Auto.Length);
            bool playing = !auto && name.EndsWith(Playing, StringComparison.Ordinal);
            if (playing) name = name.Substring(0, name.Length - Playing.Length);
            DateTime when;
            // Anything else, such as an unfinished ".partial" copy, is not offered.
            if (!DateTime.TryParseExact(name, Stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out when)) continue;
            if (IsLink(dir)) continue;
            var b = new Backup { Path = dir, When = when, BeforeRestore = auto, BeforePlaying = playing };
            foreach (FileInfo f in AllFiles(dir, 0)) { b.Files++; b.Bytes += f.Length; }
            if (b.Files > 0) list.Add(b);
        }
        return list.OrderByDescending(b => b.When).ThenByDescending(b => b.BeforeRestore).ToList();
    }

    public Backup MakeBackup() { return MakeBackup(""); }

    // For the Play button. Null if there is nothing new to back up. Keeps the newest 10 of its own,
    // and never removes any other backup.
    public Backup BackupBeforePlaying()
    {
        if (!HasSaves) return null;
        Backup last = List().FirstOrDefault();
        if (last != null && Same(live, last.Path)) return null;
        Backup made = MakeBackup(Playing);
        foreach (Backup old in List().Where(b => b.BeforePlaying).Skip(KeepPlaying)) TryDelete(old.Path);
        return made;
    }

    // Whether the newest backup has the saves as they are now. Null if there is nothing to compare.
    public bool? BackedUp()
    {
        Backup last = HasSaves ? List().FirstOrDefault() : null;
        return last == null ? (bool?)null : Same(live, last.Path);
    }

    // A copy keeps the date of the file it was made from.
    static bool Same(string a, string b)
    {
        Func<string, List<string>> all = dir => AllFiles(dir, 0).Select(f => f.FullName.Substring(dir.Length) + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        return all(a).SequenceEqual(all(b), StringComparer.OrdinalIgnoreCase);
    }

    Backup MakeBackup(string suffix)
    {
        RefuseIfUnsafe();
        if (!HasSaves) throw new SaveException("There are no Dirt Town saves on this PC yet. Play the game once first.");
        Directory.CreateDirectory(backups);
        // Two backups in one second must not share a name.
        DateTime when = DateTime.Now;
        string target;
        for (; ; when = when.AddSeconds(1))
        {
            target = Path.Combine(backups, when.ToString(Stamp, CultureInfo.InvariantCulture) + suffix);
            if (!Directory.Exists(target)) break;
        }
        string partial = target + ".partial";
        try
        {
            DeleteTree(partial);
            CopyTree(live, partial, 0);
            Directory.Move(partial, target);
        }
        catch (Exception e)
        {
            TryDelete(partial);
            throw new SaveException("The backup could not be made. Your saves were not changed.\n\n" + Reason(e), e);
        }
        return List().First(b => b.Path == target);
    }

    // Puts a backup in place. Returns the safety copy of what was there, or null if there was nothing.
    public Backup Restore(Backup backup)
    {
        RefuseIfUnsafe();
        if (!Directory.Exists(backup.Path) || !AllFiles(backup.Path, 0).Any())
            throw new SaveException("That backup is missing or empty. Your saves were not changed.");
        Backup safety = HasSaves ? MakeBackup(Auto) : null;
        try
        {
            DeleteTree(incoming);
            CopyTree(backup.Path, incoming, 0);
            if (GameIsRunning()) throw new SaveException("Dirt Town was started.");
            if (Directory.Exists(live)) Directory.Move(live, outgoing);
            Directory.Move(incoming, live);
        }
        catch (Exception e)
        {
            try { Recover(); } catch (Exception) { }   // runs again the next time the app starts
            throw new SaveException("The backup could not be restored. Your saves were not changed.\n\n" + Reason(e), e);
        }
        try { Finish(); }
        catch (Exception e)
        {
            throw new SaveException("Your saves were restored, but some photos, movies or downloaded mods are still being moved. " +
                                    "Close other programs and open Backhoe again to finish.\n\n" + Reason(e), e);
        }
        return safety;
    }

    // Sends one backup to the Recycle Bin, so even this can be taken back. Never touches the live saves.
    public void Delete(Backup backup)
    {
        // Only a folder this app would list can be deleted, whatever the caller passes in.
        if (!List().Any(b => b.Path == backup.Path)) throw new SaveException("That backup is already gone.");
        try
        {
            FileSystem.DeleteDirectory(backup.Path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
        }
        catch (OperationCanceledException) { throw new SaveException("Nothing was deleted."); }
        catch (Exception e) { throw new SaveException("The backup could not be deleted completely. Close other programs and try again.\n\n" + Reason(e), e); }
    }

    // Tidies up after a restore that was cut off, for example by a power cut. Safe to call at any time.
    public void Recover()
    {
        if (GameIsRunning() || IsLink(live)) return;
        if (Directory.Exists(outgoing) && !Directory.Exists(live)) Directory.Move(outgoing, live);   // stopped mid-swap: undo it
        TryDelete(incoming);
        Finish();
    }

    // After the swap: bring over what the backup does not hold, then remove the old folder.
    void Finish()
    {
        if (!Directory.Exists(outgoing) || !Directory.Exists(live)) return;
        foreach (string old in Directory.GetDirectories(outgoing))
        {
            string now = Path.Combine(live, Path.GetFileName(old));
            if (!Directory.Exists(now)) { Directory.Move(old, now); continue; }    // an account the backup does not have
            foreach (string big in Directory.GetDirectories(old))
            {
                string to = Path.Combine(now, Path.GetFileName(big));
                if (IsSkipped(big) && !Directory.Exists(to)) Directory.Move(big, to);
            }
        }
        DeleteTree(outgoing);
    }

    void RefuseIfUnsafe()
    {
        if (GameIsRunning()) throw new SaveException("Dirt Town is running. Close it first.");
        if (IsLink(live)) throw new SaveException("Your Dirt Town save folder is a link to another place, so Backhoe will not touch it.");
        Recover();
    }

    // ---- files -------------------------------------------------------------
    static bool IsSkipped(string dir) { return Skipped.Contains(Path.GetFileName(dir), StringComparer.OrdinalIgnoreCase); }
    static bool IsLink(string dir)
    {
        return Directory.Exists(dir) && (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0;
    }

    // Level 0 is the folder of accounts, level 1 is one account.
    static IEnumerable<string> SaveFolders(string dir, int level)
    {
        return Directory.GetDirectories(dir).Where(d => !IsLink(d) && !(level == 1 && IsSkipped(d)));
    }
    static IEnumerable<FileInfo> AllFiles(string dir, int level)
    {
        foreach (FileInfo f in new DirectoryInfo(dir).GetFiles()) yield return f;
        foreach (string sub in SaveFolders(dir, level))
            foreach (FileInfo f in AllFiles(sub, level + 1)) yield return f;
    }
    static void CopyTree(string from, string to, int level)
    {
        Directory.CreateDirectory(to);
        foreach (FileInfo f in new DirectoryInfo(from).GetFiles())
        {
            FileInfo copy = f.CopyTo(Path.Combine(to, f.Name), false);
            if (copy.Length != f.Length) throw new IOException("A copy of " + f.Name + " is incomplete.");
        }
        foreach (string sub in SaveFolders(from, level)) CopyTree(sub, Path.Combine(to, Path.GetFileName(sub)), level + 1);
    }
    static void DeleteTree(string dir)
    {
        if (!Directory.Exists(dir)) return;
        foreach (string f in Directory.GetFiles(dir)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
        foreach (string sub in Directory.GetDirectories(dir))
            if (IsLink(sub)) Directory.Delete(sub, false);    // the link itself, never what it leads to
            else DeleteTree(sub);
        Directory.Delete(dir, false);
    }
    static void TryDelete(string dir) { try { DeleteTree(dir); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    static string Reason(Exception e)
    {
        const int DiskFull = unchecked((int)0x80070070), HandleDiskFull = unchecked((int)0x80070027);
        if (e.HResult == DiskFull || e.HResult == HandleDiskFull) return "The disk is full. Free up some space, then try again.";
        return e.Message;
    }
}
