// The list of mods to get. It comes with the app, and a newer one is read from Backhoe's own GitHub page
// if there is one, so a mod can be listed without a new Backhoe. Two kinds of mods can be added with a click:
// the ones Backhoe knows by itself (ModUpdates.Known), and ones where the list has the SHA-256 of the exact
// zip that was looked at, on the maker's own GitHub page. The rest are links.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public class CatalogMod
{
    public string Id, Name, By, About, Page;
    public string File = "", Sha256 = "";       // the zip that was looked at, or ""
    public List<string> Tags = new List<string>();
    public bool Loader;         // it runs through the other loader
    public bool CanAdd { get { return ModUpdates.IsKnown(Id) || File != ""; } }
    public bool IsHere(List<ModInfo> mods) { return Mine(mods) != null; }
    public ModInfo Mine(List<ModInfo> mods)
    {
        return mods.FirstOrDefault(m => m.Folder.TrimStart('_').Equals(Id, StringComparison.OrdinalIgnoreCase) || m.Machines.Contains(Id, StringComparer.OrdinalIgnoreCase));
    }
}

public static class Catalog
{
    const string Url = "https://raw.githubusercontent.com/Hoodedarche0/Backhoe/main/mods.json";
    // A form on Backhoe's GitHub page. Nothing is listed until it was looked at.
    public const string AskForAPlace = "https://github.com/Hoodedarche0/Backhoe/issues/new?template=list-a-mod.yml";
    const int MaxFile = 1 << 18, MaxMods = 300, MaxZip = 64 << 20;
    static readonly Regex GoodTag = new Regex(@"\A[a-z][a-z -]{1,18}\z"), GoodSha = new Regex(@"\A[0-9a-f]{64}\z"), GoodFile = new Regex(@"\A/releases/download/[A-Za-z0-9._-]{1,60}/[A-Za-z0-9._-]{1,120}\.zip\z");
    static readonly Regex GoodPage = new Regex(@"\Ahttps://(github\.com/[A-Za-z0-9-]{1,39}/[A-Za-z0-9._-]{1,60}|www\.nexusmods\.com/dirttown/mods/[0-9]{1,7}|steamcommunity\.com/sharedfiles/filedetails/\?id=[0-9]{1,12})\z");

    public static List<CatalogMod> BuiltIn()
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("mods.json"))
        using (var r = new StreamReader(s)) return Read(r.ReadToEnd());
    }

    // The newest list, or the one that came with the app if there is no internet.
    public static List<CatalogMod> Newest()
    {
        try
        {
            var to = new MemoryStream();
            Updater.Fetch(Url, to, MaxFile, 8000);
            List<CatalogMod> list = Read(Encoding.UTF8.GetString(to.ToArray()));
            if (list.Count > 0) return list;
        }
        catch (Exception) { }       // whatever it was, the list in the app is still good
        return BuiltIn();
    }

    // Anything that does not look right is left out.
    public static List<CatalogMod> Read(string json)
    {
        var list = new List<CatalogMod>();
        var all = new JavaScriptSerializer { MaxJsonLength = MaxFile }.DeserializeObject(json) as Dictionary<string, object>;
        object mods;
        if (all == null || !all.TryGetValue("mods", out mods) || !(mods is IEnumerable)) return list;
        foreach (object o in (IEnumerable)mods)
        {
            var d = o as Dictionary<string, object>;
            if (d == null || list.Count >= MaxMods) continue;
            var m = new CatalogMod { Id = Text(d, "id", 60), Name = Text(d, "name", 50), By = Text(d, "by", 40), About = Text(d, "about", 160), Page = Text(d, "page", 160) };
            object loader;
            m.Loader = d.TryGetValue("loader", out loader) && loader is bool && (bool)loader;
            if (m.Id == "" || m.Name == "" || !GoodPage.IsMatch(m.Page) || list.Any(x => x.Id.Equals(m.Id, StringComparison.OrdinalIgnoreCase))) continue;
            object tags;
            if (d.TryGetValue("tags", out tags) && tags is IEnumerable && !(tags is string))
                m.Tags = ((IEnumerable)tags).OfType<string>().Where(t => GoodTag.IsMatch(t)).Distinct().Take(4).ToList();
            // Only from the same page the person is shown, and only with a checksum.
            string file = Text(d, "file", 300), sha = Text(d, "sha256", 64);
            if (m.Page.StartsWith("https://github.com/") && file.StartsWith(m.Page + "/") && GoodFile.IsMatch(file.Substring(m.Page.Length)) && GoodSha.IsMatch(sha)) { m.File = file; m.Sha256 = sha; }
            list.Add(m);
        }
        return list;
    }

    static string Text(Dictionary<string, object> d, string key, int most)
    {
        object v;
        string s = d.TryGetValue(key, out v) ? v as string ?? "" : "";
        s = new string(s.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return s.Length > most ? s.Substring(0, most).Trim() : s;
    }

    // The zip of a mod by someone else, in a new folder. Only the exact file that was looked at.
    public static string Fetch(CatalogMod m, string folder)
    {
        string zip = Path.Combine(folder, m.File.Substring(m.File.LastIndexOf('/') + 1));
        using (var to = new FileStream(zip, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
        {
            Updater.Fetch(m.File, to, MaxZip, 30000);
            to.Position = 0;
            if (Updater.Sha256Of(to) != m.Sha256) throw new ModZipException("The file on " + m.Name + "'s page is not the one that was checked for this list, so it was not added.\n\nIts maker may have changed it. You can still get it from its page.");
        }
        return zip;
    }

    // How often each mod was downloaded from GitHub. Other places do not say. Kept until Backhoe closes,
    // because GitHub only answers so many questions an hour.
    static readonly Dictionary<string, long> counts = new Dictionary<string, long>();
    public static Dictionary<string, long> Downloads(List<CatalogMod> list)
    {
        lock (counts)
        {
            foreach (CatalogMod m in list.Where(x => x.Page.StartsWith("https://github.com/") && !counts.ContainsKey(x.Id)).Take(15).ToList())
            {
                try
                {
                    var to = new MemoryStream();
                    Updater.Fetch("https://api.github.com/repos/" + m.Page.Substring("https://github.com/".Length) + "/releases?per_page=30", to, 4 << 20, 8000);
                    counts[m.Id] = CountDownloads(Encoding.UTF8.GetString(to.ToArray()));
                }
                catch (Exception) { }       // then there is no number to show
            }
            return new Dictionary<string, long>(counts);
        }
    }

    public static long CountDownloads(string json)
    {
        var all = new JavaScriptSerializer { MaxJsonLength = 4 << 20 }.DeserializeObject(json) as IEnumerable;
        long n = 0;
        if (all == null || all is string) return 0;
        foreach (var r in all.OfType<Dictionary<string, object>>())
        {
            object files;
            if (!r.TryGetValue("assets", out files) || !(files is IEnumerable)) continue;
            foreach (var f in ((IEnumerable)files).OfType<Dictionary<string, object>>())
            {
                object name, count;
                if (f.TryGetValue("name", out name) && (name as string ?? "").EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && f.TryGetValue("download_count", out count) && count is int && (int)count > 0) n += (int)count;
            }
        }
        return n;
    }

    // Every word has to be somewhere in it. tag: "" for all.
    public static List<CatalogMod> Search(List<CatalogMod> list, string words, string tag = "")
    {
        string[] all = words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return list.Where(m => (tag == "" || m.Tags.Contains(tag)) && all.All(w => (m.Name + " " + m.By + " " + m.About + " " + m.Id + " " + string.Join(" ", m.Tags)).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList();
    }
}
