// Newer versions of mods, from the mod's own GitHub page.
//
// A mod is a program, so this is as strict as the app's own updates: the zip must come from that
// page's newest release over HTTPS, match the SHA-256 GitHub lists, and hold exactly that mod in
// exactly that version. Nothing is downloaded until the person says yes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

public class ModUpdate
{
    public string Folder, Name;
    public Release Release;
}

public static class ModUpdates
{
    static readonly Regex GitHubPage = new Regex(@"\Ahttps://github\.com/([A-Za-z0-9-]{1,39})/([A-Za-z0-9._-]{1,60}?)/?\z");
    const int MaxZip = 64 << 20;

    // Mods by the maker of Backhoe. Older copies of them do not say where they come from, and only these
    // can be fetched because of a friend's crew code.
    static readonly Dictionary<string, string> Known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "big-crew", "https://github.com/Hoodedarche0/big-crew" },
        { "drill-depth", "https://github.com/Hoodedarche0/drill-depth" },
        { "more-dynamite", "https://github.com/Hoodedarche0/more-dynamite" }
    };

    public static bool IsKnown(string folder) { return Known.ContainsKey(folder); }
    public static bool IsPage(string page) { return GitHubPage.IsMatch(page ?? ""); }

    // Where a mod says it comes from. "" if nowhere we can look.
    public static string PageOf(ModInfo m)
    {
        if (IsPage(m.Page)) return m.Page.TrimEnd('/');
        return Known.ContainsKey(m.Folder) ? Known[m.Folder] : "";
    }

    static Version Number(string s) { Version v; return Version.TryParse(s, out v) ? v : new Version(0, 0, 0); }

    // The newer version of one mod, or null.
    public static ModUpdate Check(string folder, string name, string version, string page)
    {
        Match m = GitHubPage.Match(page);
        if (!m.Success) return null;
        string repo = m.Groups[1].Value + "/" + m.Groups[2].Value;
        return Read(Updater.LatestRelease(repo), folder, name, version, repo);
    }

    public static ModUpdate Read(string json, string folder, string name, string version, string repo)
    {
        Release r = Updater.Read(json, Number(version), repo, folder + ".zip");
        return r == null ? null : new ModUpdate { Folder = folder, Name = name, Release = r };
    }

    // Every mod with a newer version. A mod whose page cannot be read is left out.
    public static List<ModUpdate> Check(IEnumerable<ModInfo> mods, Action<ModInfo, Exception> failed)
    {
        var found = new List<ModUpdate>();
        foreach (ModInfo m in mods.Where(x => x.CanSwitch && PageOf(x) != "").Take(30))
        {
            try
            {
                ModUpdate u = Check(m.Folder, m.Name, m.Version, PageOf(m));
                if (u != null) found.Add(u);
            }
            catch (Exception e) { if (failed != null) failed(m, e); }
        }
        return found;
    }

    // The part of a page that GitHub's own service wants, such as "Hoodedarche0/big-crew".
    public static string RepoOf(ModUpdate u) { return string.Join("/", u.Release.Url.Split('/').Skip(3).Take(2)); }

    // One of the known mods, for someone who does not have it.
    public static ModUpdate Find(string folder)
    {
        return Known.ContainsKey(folder) ? Check(folder, folder, "", Known[folder]) : null;
    }

    // build: the game's version here, or null or "" if that is not known.
    public static void Install(ModUpdate u, ModStore store, string build)
    {
        if (SaveStore.GameIsRunning()) throw new ModZipException("Dirt Town is running. Close the game, then update.");
        string folder = Path.Combine(Path.GetTempPath(), Updater.FolderPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string zip = Path.Combine(folder, "mod.zip");
            using (var to = new FileStream(zip, FileMode.CreateNew, FileAccess.Write, FileShare.None)) Updater.Fetch(u.Release.Url, to, MaxZip, 30000);
            using (var hold = new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (Updater.Sha256Of(hold) != u.Release.Sha256) throw new ModZipException(u.Name + " was damaged or changed on the way, so it was not installed. Try again.");
                List<ZipMod> inside = ModZip.Look(zip);
                if (inside.Count != 1 || !inside[0].Folder.Equals(u.Folder, StringComparison.OrdinalIgnoreCase) || Number(inside[0].Info.Version) != u.Release.Version)
                    throw new ModZipException("The download is not " + u.Name + " " + u.Release.Version + ", so it was not installed.");
                List<string> builds = inside[0].Info.GameBuilds;
                if (!string.IsNullOrEmpty(build) && builds.Count > 0 && !builds.Contains(build))
                    throw new ModZipException(u.Name + " " + u.Release.Version + " is for another version of the game, so yours was left as it is. Let Steam update the game first.");
                ModZip.Add(zip, store.ModsFolder);
            }
        }
        finally { ModZip.Remove(folder); }
    }
}
