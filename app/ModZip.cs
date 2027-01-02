// Adds mods from a zip. A zip can hold anything, so everything in it is checked before it is used,
// and it is unpacked beside the mods, under a name the loader skips, then moved into place.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

public class ModZipException : Exception { public ModZipException(string m) : base(m) { } }

// A fine mod, but for the other loader.
public class OtherModException : ModZipException { public OtherModException(string m) : base(m) { } }

public enum ModKind { Ours, Other, Broken }

// One mod found in a zip.
public class ZipMod
{
    public string Folder, Inside;            // Inside: its folder in the zip, "" or ending in /
    public string Machine;                   // a machine for the other loader to hand to the game, by this name
    public string Title;                     // its name for people, if it gives one
    public ModInfo Info = new ModInfo();
}

public static class ModZip
{
    const int MaxFiles = 2000, MaxMods = 16;
    const long MaxBytes = 256L << 20;
    static readonly Regex GoodName = new Regex(@"\A[A-Za-z0-9][A-Za-z0-9 _.-]{0,62}\z");
    static readonly string[] Reserved = "CON PRN AUX NUL COM1 COM2 COM3 COM4 COM5 COM6 COM7 COM8 COM9 LPT1 LPT2 LPT3 LPT4 LPT5 LPT6 LPT7 LPT8 LPT9".Split(' ');

    // Any file or folder in a zip: a plain name that Windows takes as it is written.
    static bool IsSafeName(string s)
    {
        return s.Length > 0 && s.Length <= 100 && s.Trim('.', ' ') != "" && !s.EndsWith(".") && !s.EndsWith(" ") && s.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
               !Reserved.Contains(s.Split('.')[0].Trim().ToUpperInvariant());
    }
    // A mod's folder: the loader takes plain letters only, and skips names that start with . or _
    static bool IsModName(string s) { return GoodName.IsMatch(s) && IsSafeName(s); }

    // The mods in a zip. Says in plain words why if there are none.
    public static List<ZipMod> Look(string zip)
    {
        using (ZipArchive z = Open(zip)) return Look(z);
    }

    static ZipArchive Open(string zip)
    {
        if (!File.Exists(zip)) throw new ModZipException("That is not a file. Drop the mod's .zip file.");
        try { return ZipFile.OpenRead(zip); }
        catch (InvalidDataException) { throw new ModZipException(ZipHelp.NotAZip(zip)); }
    }

    static string PathOf(ZipArchiveEntry e) { return e.FullName.Replace('\\', '/'); }

    static List<ZipMod> Look(ZipArchive z)
    {
        if (z.Entries.Count > MaxFiles) throw new ModZipException("This zip has far too many files to be a mod.");
        long total = 0;
        foreach (ZipArchiveEntry e in z.Entries)
        {
            string path = PathOf(e);
            if ((total += e.Length) > MaxBytes) throw new ModZipException("This zip is far too big to be a mod.");
            if (path.Length > 200 || path.TrimEnd('/').Split('/').Any(part => !IsSafeName(part)))
                throw new ModZipException("This zip has a file name that is not safe, so nothing was added.");
        }
        var files = z.Entries.Where(e => !PathOf(e).EndsWith("/")).ToList();
        var found = new List<ZipMod>();
        bool otherLoader = false;
        foreach (ZipArchiveEntry e in files)
        {
            string path = PathOf(e);
            if (!path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
            string[] parts = path.Split('/');
            string name = Path.GetFileNameWithoutExtension(parts[parts.Length - 1]);
            bool alone = parts.Length == 1;
            if (!alone && !parts[parts.Length - 2].Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
            if (!IsForUs(e)) { otherLoader = true; continue; }
            if (!IsModName(name)) throw new ModZipException("The mod's name, " + name + ", has characters that do not work. Tell the person who made it.");
            var m = new ZipMod { Folder = name, Inside = path.Substring(0, path.Length - parts[parts.Length - 1].Length) };
            m.Info.Folder = m.Info.Name = name;
            m.Info.Version = "";
            ZipArchiveEntry ini = files.FirstOrDefault(f => PathOf(f).Equals(m.Inside + "mod.ini", StringComparison.OrdinalIgnoreCase));
            if (ini != null && ini.Length < 65536) ModStore.ReadDetails(Lines(ini), m.Info);
            found.Add(m);
        }
        if (found.Count > MaxMods || found.Select(m => m.Folder.ToLowerInvariant()).Distinct().Count() != found.Count)
            throw new ModZipException("This zip holds several copies of a mod. Add them one at a time.");
        if (found.Count > 0) return found;
        if (files.Any(f => Path.GetFileName(PathOf(f)).Equals("mod.toml", StringComparison.OrdinalIgnoreCase)))
            throw new OtherModException("This is a mod for the game's own Mods page or for another mod loader.");
        if (otherLoader) throw new OtherModException("This mod was made for another mod loader.");
        throw new ModZipException(ZipHelp.NoMod(files.Select(f => PathOf(f)).ToList()));
    }

    // What will keep a mod for the other loader from working. Empty if nothing is known.
    public static List<string> Trouble(string zip, string build)
    {
        using (ZipArchive z = Open(zip)) return ZipHelp.Trouble(z, build, Lines);
    }

    // The other loader reads zips as they are. Its own checks apply when it does.
    public static string AddOther(string zip, string modsFolder)
    {
        if (SaveStore.GameIsRunning()) throw new ModZipException("Dirt Town is running. Close the game, then add the mod.");
        try { Look(zip); throw new ModZipException("This is a Backhoe mod."); } catch (OtherModException) { }
        using (ZipArchive z = Open(zip))
        {
            List<ZipMod> parts = InstallerParts(z);
            if (parts.Count == 0) parts = MachineParts(z);
            if (parts.Count > 0)
            {
                Directory.CreateDirectory(modsFolder);
                foreach (ZipMod p in parts)
                    if (Directory.Exists(Path.Combine(modsFolder, "_" + p.Folder))) throw new ModZipException(p.Folder + " is there already, but turned off. Turn it on or remove it first.");
                Place(z, parts, modsFolder);
                return parts[0].Folder;
            }
        }
        string name = new string(Path.GetFileNameWithoutExtension(zip).Where(c => c < 128 && (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.')).ToArray()).Trim(' ', '.', '_');
        if (name.Length > 60) name = name.Substring(0, 60).Trim(' ', '.', '_');
        if (name == "" || !IsSafeName(name)) name = "mod";
        Directory.CreateDirectory(modsFolder);
        string to = Path.Combine(modsFolder, name + ".zip"), off = Path.Combine(modsFolder, "_" + name + ".zip");
        if (Path.GetFullPath(zip).Equals(Path.GetFullPath(to), StringComparison.OrdinalIgnoreCase)) return name;
        ModSettings.Put(to, File.ReadAllBytes(zip));
        if (File.Exists(off)) File.Delete(off);
        return name;
    }

    // Some zips for the other loader come with an installer script: files/game/mods/<name> for the game's
    // folder, and files/appdata/<name>, a machine, for the profile. The script wants the other loader's own
    // version.dll, so it cannot be used, and two folders of the same name are too much for the other loader.
    // So the parts are put where it does find them. Empty if this is not such a zip. The script is never run.
    static List<ZipMod> InstallerParts(ZipArchive z)
    {
        var parts = new List<ZipMod>();
        foreach (ZipArchiveEntry e in z.Entries)
        {
            Match m = Regex.Match(PathOf(e), @"\A((?:[^/]+/)?files/(game/mods|appdata)/([^/]+)/)[^/]", RegexOptions.IgnoreCase);
            if (!m.Success || parts.Any(p => p.Inside.Equals(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase))) continue;
            string name = m.Groups[3].Value;
            bool machine = m.Groups[2].Value.Equals("appdata", StringComparison.OrdinalIgnoreCase);
            if (!IsModName(name) || name.Length > 50) return new List<ZipMod>();
            parts.Add(new ZipMod { Folder = machine ? name + "_machine" : name, Inside = m.Groups[1].Value, Machine = machine ? name : null });
        }
        if (parts.Count > MaxMods || parts.Select(p => p.Folder.ToLowerInvariant()).Distinct().Count() != parts.Count) return new List<ZipMod>();
        return parts.All(p => z.Entries.Any(e => PathOf(e).Equals(p.Inside + "mod.toml", StringComparison.OrdinalIgnoreCase))) ? parts : new List<ZipMod>();
    }

    public static void WriteWrapper(string folder, string title)
    {
        File.WriteAllText(Path.Combine(folder, "mod.toml"), "# Written by Backhoe. The other loader copies this machine to the game's own mods folder.\r\nname = \"" + title.Replace("\\", "").Replace("\"", "") + "\"\r\n");
    }

    // A machine as the game itself wants it says "format = 2" and its id at the top of its mod.toml.
    // Null if these lines are not from one.
    public static ZipMod Machine(IEnumerable<string> toml)
    {
        List<string> top = toml.Select(l => l.Trim().TrimStart('\uFEFF')).TakeWhile(l => !l.StartsWith("[")).ToList();
        Match id = top.Select(l => Regex.Match(l, "\\Aid\\s*=\\s*[\"']([^\"']+)[\"']")).FirstOrDefault(m => m.Success);
        if (id == null || !top.Any(l => Regex.IsMatch(l, "\\Aformat\\s*=\\s*[0-9]"))) return null;
        string name = id.Groups[1].Value;
        if (!IsModName(name) || name.Length > 50) return null;
        var info = new ModInfo();
        ModStore.ReadToml(top, info);
        return new ZipMod { Folder = name + "_machine", Machine = name, Title = info.Name };
    }

    static bool InOfficial(string path) { return Regex.IsMatch(path, "(\\A|/)official/[^/]+/mod\\.toml\\z", RegexOptions.IgnoreCase); }

    // Machines packed for the game's own mods folder. The other loader only takes them inside a folder of
    // its own, so they get one. Empty if there are none, or if the rest of the zip is not clear.
    static List<ZipMod> MachineParts(ZipArchive z)
    {
        var parts = new List<ZipMod>();
        bool any = false;
        foreach (ZipArchiveEntry e in z.Entries)
        {
            string path = PathOf(e);
            if (!Path.GetFileName(path).Equals("mod.toml", StringComparison.OrdinalIgnoreCase) || e.Length > 1 << 20 || InOfficial(path)) continue;
            ZipMod part = Machine(Lines(e));
            if (part != null) any = true;
            else
            {
                string[] at = path.Split('/');
                if (at.Length < 2 || !IsModName(at[at.Length - 2])) return new List<ZipMod>();
                part = new ZipMod { Folder = at[at.Length - 2] };
            }
            part.Inside = path.Substring(0, path.Length - "mod.toml".Length);
            parts.Add(part);
        }
        bool clear = any && parts.Count <= MaxMods && parts.Select(p => p.Folder.ToLowerInvariant()).Distinct().Count() == parts.Count;
        return clear ? parts : new List<ZipMod>();
    }

    // The name and version in a zip for the other loader, if it says.
    public static void ReadOther(string zip, ModInfo m)
    {
        try
        {
            using (ZipArchive z = ZipFile.OpenRead(zip))
            {
                ZipArchiveEntry e = z.Entries.Take(MaxFiles).Where(f => Path.GetFileName(PathOf(f)).Equals("mod.toml", StringComparison.OrdinalIgnoreCase) && f.Length < 65536)
                    .OrderBy(f => InOfficial(PathOf(f))).ThenBy(f => PathOf(f).Count(c => c == '/')).ThenByDescending(f => f.Length).FirstOrDefault();    // the biggest is the mod, a small one beside it only its things
                if (e != null) ModStore.ReadToml(Lines(e), m);
                m.WantsLuau = z.Entries.Take(MaxFiles).Any(f => Path.GetFileName(PathOf(f)).Equals("mod.toml", StringComparison.OrdinalIgnoreCase) && f.Length < 65536 && Guest.Wants(string.Join("\n", Lines(f))));
                m.Misplaced = MachineParts(z).Count > 0;
                // The other loader goes by the name of the folder, or of the zip if there is none.
                string found = null;
                foreach (ZipArchiveEntry f in z.Entries.Take(MaxFiles).Where(f => Path.GetFileName(PathOf(f)).Equals("mod.toml", StringComparison.OrdinalIgnoreCase) && f.Length < 65536 && !InOfficial(PathOf(f))).OrderBy(f => f.FullName.Length))
                {
                    string inside = PathOf(f).Substring(0, PathOf(f).Length - "mod.toml".Length);
                    if (found == "") break;             // the whole zip is one mod
                    string part = inside == "" ? Path.GetFileNameWithoutExtension(zip).TrimStart('_') : inside.TrimEnd('/').Split('/').Last();
                    if (!m.Parts.ContainsKey(part) && m.Parts.Count < MaxMods) m.Parts[part] = Lines(f).ToArray();
                    found = inside;
                }
                foreach (ZipArchiveEntry f in z.Entries.Where(f => InOfficial(PathOf(f)))) m.Machines.Add(PathOf(f).Split('/').Reverse().ElementAt(1));
            }
        }
        catch (InvalidDataException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ModZipException) { }
    }

    // Names like .gitignore or __MACOSX are harmless, and are left out when unpacking.
    static bool IsHiddenName(string s) { return s.StartsWith(".") || s.StartsWith("__"); }

    // A 64-bit program file that has the one function every Backhoe mod has.
    static bool IsForUs(ZipArchiveEntry e)
    {
        if (e.Length < 512 || e.Length > 64 << 20) return false;
        return Kind(Bytes(e, e.Length)) == ModKind.Ours;
    }

    // What a DLL is: one of ours, a real program for something else, or not a 64-bit program at all.
    public static ModKind Kind(byte[] b)
    {
        if (b.Length < 512 || b[0] != 'M' || b[1] != 'Z') return ModKind.Broken;
        int pe = BitConverter.ToInt32(b, 0x3c);
        if (pe < 0 || pe > b.Length - 6 || BitConverter.ToUInt32(b, pe) != 0x4550 || BitConverter.ToUInt16(b, pe + 4) != 0x8664) return ModKind.Broken;
        return Encoding.GetEncoding(28591).GetString(b).IndexOf("\0ModLoaderInit\0", StringComparison.Ordinal) >= 0 ? ModKind.Ours : ModKind.Other;
    }

    // The size in a zip is only a claim, so never read more than it says.
    static byte[] Bytes(ZipArchiveEntry e, long most)
    {
        using (Stream s = e.Open())
        using (var m = new MemoryStream()) { Copy(s, m, most); return m.ToArray(); }
    }

    static void Copy(Stream from, Stream to, long most)
    {
        var part = new byte[65536];
        long total = 0;
        int n;
        while ((n = from.Read(part, 0, part.Length)) > 0)
        {
            if ((total += n) > most) throw new ModZipException("This zip is damaged, so nothing was added.");
            to.Write(part, 0, n);
        }
        if (total != most) throw new ModZipException("This zip is damaged, so nothing was added.");
    }

    static IEnumerable<string> Lines(ZipArchiveEntry e)
    {
        return new StreamReader(new MemoryStream(Bytes(e, e.Length)), Encoding.UTF8).ReadToEnd().Split('\n');
    }

    // Unpacks every mod in the zip into the mods folder. An older copy is replaced, but the person's
    // own config.ini and the on or off switch are kept.
    public static List<ZipMod> Add(string zip, string modsFolder)
    {
        if (SaveStore.GameIsRunning()) throw new ModZipException("Dirt Town is running. Close the game, then add the mod.");
        Directory.CreateDirectory(modsFolder);
        using (ZipArchive z = Open(zip))
        {
            List<ZipMod> mods = Look(z);
            Place(z, mods, modsFolder);
            return mods;
        }
    }

    static void Place(ZipArchive z, List<ZipMod> mods, string modsFolder)
    {
        {
            string mark = Guid.NewGuid().ToString("N").Substring(0, 8);
            // The loader and the app skip folders that start with a dot.
            string fresh = Path.Combine(modsFolder, ".adding-" + mark), old = Path.Combine(modsFolder, ".replaced-" + mark);
            var moved = new List<string>();     // done so far, to undo if a later one fails
            try
            {
                foreach (ZipMod m in mods)
                {
                    string to = Path.Combine(fresh, m.Folder);
                    Unpack(z, m, mods, m.Machine == null ? to : Path.Combine(to, "official", m.Machine), Path.Combine(modsFolder, m.Folder));
                    if (m.Machine != null) WriteWrapper(to, m.Title ?? m.Machine + ", the machine");
                }
                Directory.CreateDirectory(old);
                foreach (ZipMod m in mods)
                {
                    string place = Path.Combine(modsFolder, m.Folder);
                    if (Directory.Exists(place))
                    {
                        if ((File.GetAttributes(place) & FileAttributes.ReparsePoint) != 0) throw new ModZipException("The folder " + m.Folder + " is a link to another place, so it was left alone.");
                        Directory.Move(place, Path.Combine(old, m.Folder));
                    }
                    moved.Add(m.Folder);
                    Directory.Move(Path.Combine(fresh, m.Folder), place);
                }
            }
            catch (Exception)
            {
                foreach (string f in moved)
                {
                    string place = Path.Combine(modsFolder, f), was = Path.Combine(old, f);
                    if (Directory.Exists(place) && (Directory.Exists(was) || !Directory.Exists(Path.Combine(fresh, f)))) Remove(place);
                    if (Directory.Exists(was) && !Directory.Exists(place)) Directory.Move(was, place);
                }
                Remove(fresh);
                if (Directory.Exists(old) && !Directory.EnumerateFileSystemEntries(old).Any()) Remove(old);
                throw;
            }
            Remove(fresh);
            Remove(old);
        }
    }

    static void Unpack(ZipArchive z, ZipMod m, List<ZipMod> all, string to, string current)
    {
        Directory.CreateDirectory(to);
        string root = Path.GetFullPath(to) + Path.DirectorySeparatorChar;
        foreach (ZipArchiveEntry e in z.Entries)
        {
            string path = PathOf(e);
            if (path.EndsWith("/") || !path.StartsWith(m.Inside, StringComparison.OrdinalIgnoreCase)) continue;
            // A mod at the top of the zip must not swallow other mods beside it.
            if (all.Any(o => o != m && o.Inside.Length > m.Inside.Length && path.StartsWith(o.Inside, StringComparison.OrdinalIgnoreCase))) continue;
            string rest = path.Substring(m.Inside.Length);
            if (rest.Split('/').Any(IsHiddenName) || rest.Equals("disabled", StringComparison.OrdinalIgnoreCase)) continue;
            string file = Path.GetFullPath(Path.Combine(to, rest.Replace('/', Path.DirectorySeparatorChar)));
            if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new ModZipException("This zip has a file name that is not safe, so nothing was added.");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            using (Stream s = e.Open())
            using (var f = new FileStream(file, FileMode.CreateNew, FileAccess.Write)) Copy(s, f, e.Length);
        }
        foreach (string keep in new[] { "config.ini", "disabled" })
            // Turned off by the loader after a crash: the new copy may be the one that fixes it.
            if (File.Exists(Path.Combine(current, keep)) && !(keep == "disabled" && File.ReadLines(Path.Combine(current, keep)).Take(1).Any(l => l.StartsWith("crashed:")))) File.Copy(Path.Combine(current, keep), Path.Combine(to, keep), true);
    }

    public static void Remove(string dir)
    {
        if (!Directory.Exists(dir)) return;
        try
        {
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(dir, true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
