// The list of mods to get. It comes with the app, and a newer one is read from Backhoe's own GitHub page
// if there is one, so a mod can be listed without a new Backhoe. Whatever it says, only the mods that
// Backhoe knows by itself (ModUpdates.Known) are ever installed from it. The rest are links.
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
    public bool Loader;         // it runs through the other loader
    public bool CanAdd { get { return ModUpdates.IsKnown(Id); } }
    public bool IsHere(List<ModInfo> mods)
    {
        return mods.Any(m => m.Folder.TrimStart('_').Equals(Id, StringComparison.OrdinalIgnoreCase) || m.Machines.Contains(Id, StringComparer.OrdinalIgnoreCase));
    }
}

public static class Catalog
{
    const string Url = "https://raw.githubusercontent.com/Hoodedarche0/Backhoe/main/mods.json";
    const int MaxFile = 1 << 18, MaxMods = 300;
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

    // Every word has to be somewhere in it.
    public static List<CatalogMod> Search(List<CatalogMod> list, string words)
    {
        string[] all = words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return list.Where(m => all.All(w => (m.Name + " " + m.By + " " + m.About + " " + m.Id).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList();
    }
}
