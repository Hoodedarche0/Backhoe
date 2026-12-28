// Says in plain words why a download will not work as a mod, and what to do about it.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

public static class ZipHelp
{
    // A file that does not open as a zip.
    public static string NotAZip(string file)
    {
        var b = new byte[512];
        int n = 0;
        try { using (FileStream s = File.OpenRead(file)) n = s.Read(b, 0, b.Length); }
        catch (IOException) { return "The file could not be read. It may still be downloading. Wait until it is done, then try again."; }
        catch (UnauthorizedAccessException) { return "Windows does not let Backhoe read this file."; }
        string start = Encoding.GetEncoding(28591).GetString(b, 0, n);
        if (n == 0) return "This file is empty. Download it again.";
        if (start.StartsWith("Rar!")) return Packed(".rar");
        if (start.StartsWith("7z\xBC\xAF")) return Packed(".7z");
        if (start.StartsWith("MZ")) return "This is a program, not a zip file. Backhoe never runs a mod's own installer. See whether its page has a .zip.";
        if (Regex.IsMatch(start, @"\A[\s\xEF\xBB\xBF]*<(!doctype|html|head|\?xml)", RegexOptions.IgnoreCase))
            return "This is a web page, not a zip file. The site probably wanted you to sign in first. Download the mod from its page again.";
        if (start.StartsWith("PK")) return "This is not a zip file that can be read. It is damaged or only half downloaded. Download it again.";
        return "This is not a zip file, or it is damaged. Download it again.";
    }

    static string Packed(string kind)
    {
        return "This is a " + kind + " file, not a zip file, so Backhoe cannot open it. Unpack it with 7-Zip, make a .zip of what was inside, and add that. Or ask the person who made it for a .zip.";
    }

    // A zip that opens, with nothing in it that is a mod.
    public static string NoMod(List<string> files)
    {
        Func<string, bool> any = pattern => files.Any(f => Regex.IsMatch(f, pattern, RegexOptions.IgnoreCase));
        const string none = "There is no Backhoe mod in this zip";
        if (files.Count == 0) return "This zip is empty. Download it again.";
        if (any(@"(\A|/)version\.dll\z")) return "This is a mod loader, not a mod. It would take Backhoe's place and stop your mods. If a mod told you to get it, add that mod to Backhoe instead.";
        string inner = files.FirstOrDefault(f => Regex.IsMatch(f, @"\.(zip|rar|7z)\z", RegexOptions.IgnoreCase));
        if (inner != null) return none + ", but there is another file to unpack: " + Path.GetFileName(inner) + ". Unzip this one first, then add the one inside.";
        if (any(@"\.exe\z|\.msi\z")) return none + ", only a program. Backhoe never runs a mod's own installer. See whether its page has a .zip without one.";
        if (any(@"\.(cpp|cc|c|h|hpp|cs|rs|sln|vcxproj)\z")) return none + ". This is the source code, not the finished mod. On GitHub, get the file under Releases, not the green Code button.";
        if (any(@"\.save\z")) return none + ". It holds a saved game. Backhoe only restores backups it made itself.";
        if (any(@"\.dll\z")) return none + ". It holds a .dll, but not one that Backhoe or Dirt Town can use. It may be for another game.";
        if (any(@"\.(luau|mesh)\z")) return none + ". It has parts of a machine, but its mod.toml is missing. Download it again, or tell the person who made it.";
        if (files.All(f => Regex.IsMatch(f, @"\.(png|jpe?g|gif|webp|bmp|txt|md|pdf|html?|url)\z", RegexOptions.IgnoreCase))) return none + ", only pictures and text. The mod itself is probably another download on the same page.";
        return none + ".";
    }

    // What will keep a mod for the other loader from working, although it can be added.
    // build: the game's 12 digits, or null or "" if not known.
    public static List<string> Trouble(ZipArchive z, string build, Func<ZipArchiveEntry, IEnumerable<string>> lines)
    {
        var said = new List<string>();
        List<string> names = z.Entries.Select(e => e.FullName.Replace('\\', '/')).ToList();
        foreach (ZipArchiveEntry e in z.Entries.Where(e => e.Name.Equals("mod.toml", StringComparison.OrdinalIgnoreCase) && e.Length < 65536).Take(20))
        {
            string path = e.FullName.Replace('\\', '/'), folder = path.Substring(0, path.Length - e.Name.Length);
            List<string> top = lines(e).Select(l => l.Trim().TrimStart('\uFEFF')).TakeWhile(l => !l.StartsWith("[")).ToList();
            var info = new ModInfo { Name = folder.TrimEnd('/').Split('/').Last() };
            ModStore.ReadToml(top, info);
            string name = info.Name == "" ? "This mod" : info.Name;
            List<string> builds = Values(top, "game");
            if (!string.IsNullOrEmpty(build) && builds.Count > 0 && builds.All(b => Regex.IsMatch(b, @"\A[0-9a-f]{12}\z")) && !builds.Contains(build))
                said.Add(name + " is for another version of the game than yours. It will do nothing until one of them is updated.");
            Version wants, has = Version.Parse(Guest.Version);
            string loader = Values(top, "loader").FirstOrDefault() ?? "";
            if (Version.TryParse(loader, out wants) && wants > has) said.Add(name + " needs version " + loader + " of the other loader. Backhoe has " + has + ". Look for a Backhoe update.");
            foreach (string need in Values(top, "needs").Where(n => Path.GetFileName(n) == n && n.Contains(".")))
                if (!names.Any(n => n.Equals(folder + need, StringComparison.OrdinalIgnoreCase))) said.Add(name + " is missing its file " + need + ". Download it again.");
        }
        return said.Distinct().ToList();
    }

    // key = "a" or key = ["a", "b"], on one line
    static List<string> Values(List<string> top, string key)
    {
        string line = top.FirstOrDefault(l => Regex.IsMatch(l, "\\A" + key + "\\s*="));
        return line == null ? new List<string>() : Regex.Matches(line.Substring(line.IndexOf('=')), "\"([^\"]{1,80})\"").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
    }

    // The game's own reason for refusing a machine, made shorter: after the part that matters it lists
    // everything it does know.
    public static string Refusal(string reason)
    {
        string first = reason.Split(new[] { ": an item reads", ": a mod reads" }, StringSplitOptions.None)[0].Trim().TrimEnd('.');
        if (first.Length > 160) first = first.Substring(0, 160).Trim() + "...";
        return "The game says: " + first + "." + (first.Contains("unknown key") ? " It is probably made for a newer version of the game." : "");
    }
}
