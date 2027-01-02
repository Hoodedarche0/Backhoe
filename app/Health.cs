// Looks for what usually goes wrong, says it in plain words, and offers to fix it where that is safe.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class HealthItem
{
    public string Text, More, FixText;
    public bool Good;
    public Action Fix;        // null if the person has to do it
}

public static class Health
{
    public const string SetupPage = "https://github.com/Hoodedarche0/Backhoe/releases/latest";

    // build: the game's 12 digits, "" if they could not be read, null if nobody has looked yet.
    public static List<HealthItem> Check(ModStore store, List<ModInfo> mods, string build, Version app, Action<string> openPage)
    {
        var list = new List<HealthItem>();
        if (!store.GameFound)
        {
            Bad(list, "The Dirt Town folder was not found.", "Run BackhoeSetup.exe again and choose the folder.", "Get the setup", openPage == null ? (Action)null : delegate { openPage(SetupPage); });
            return list;
        }
        Good(list, "Dirt Town was found.", "");

        string loader = store.LoaderVersion();
        if (loader == null) Bad(list, "The loader is missing, so no mods will run.", "Your mods and settings are still here. If it keeps going missing, see whether your antivirus removed version.dll.", "Put Backhoe back", store.Repair);
        else if (loader == "") Bad(list, "Another mod loader is in the game folder.", "It took Backhoe's place, so your Backhoe mods do nothing. Only one can be there. The other one is set aside, not deleted.", "Put Backhoe back", store.Repair);
        else if (loader != app.ToString()) Bad(list, "The loader is " + loader + ", but this app is " + app + ".", "They should match.", "Put the right one in", store.Repair);
        else Good(list, "Loader " + loader + " is installed.", "");

        if (build == "") Bad(list, "This version of the game is not recognised.", "Mods will stay off, and the game plays as normal. Look for a Backhoe update.", null, null);
        else if (build != null) Good(list, "The game version is " + build + ".", "");

        if (store.LeftOff()) Bad(list, "Mods are left off, after two crashes in a row.", "The game crashed twice while starting. Turn off the mod you added or changed last, then try again.", "Try the mods again", store.TryAgain);

        Guest guest = store.Guest;
        if (guest.Crashed) Bad(list, "The other loader crashed the game, so it was turned off.", "The game crashed while it was starting. Mods that need it do nothing.", "Turn it on again", guest.TurnOn);
        else if (guest.On && guest.Old) Bad(list, "The other loader is not the version this Backhoe goes with.", "That is normal after a Backhoe update. The right one, " + Guest.Version + ", comes from its GitHub page.", "Get the right one", guest.TurnOn);
        else if (guest.On) list.Add(new HealthItem { Good = true, Text = "Mods made for the other loader can run.", More = "Dirt Town Mod Loader " + Guest.Version + " by veilednet, unchanged.", FixText = "Turn it off", Fix = guest.TurnOff });

        if (guest.On) OtherMods.Check(store, mods, list, openPage);

        List<string> needy = mods.Where(m => m.Guest && m.Works && m.WantsLuau).Select(m => m.Name).ToList();
        if (needy.Count > 0 && !guest.Has(Guest.Luau)) Bad(list, string.Join(", ", needy) + (needy.Count == 1 ? " needs" : " need") + " extended Luau, which is off.", "Parts of the mod do nothing without it. It also gives more access to the scripts of anyone whose game you join, so only join people you trust.", "Turn it on", delegate { guest.Set(Guest.Luau, true); });

        // Our own F10 menu stays off while the other loader's is on, so that one key does not open two.
        ModInfo ours = mods.FirstOrDefault(m => !m.Guest && m.Works && m.Folder.Equals("machine-menu", StringComparison.OrdinalIgnoreCase));
        bool twoMenus = ours != null && guest.On && guest.Has(Guest.Menu);
        if (twoMenus) Bad(list, ours.Name + " stays off: the other loader's F10 menu is on.", "Both open with a key and do the same, so only one can be on. Your other mods are not touched.", "Use " + ours.Name, delegate { guest.Set(Guest.Menu, false); });

        List<string> log = store.LastLog();
        foreach (ModInfo m in mods)
        {
            ModInfo mod = m;
            if (m.Misplaced && m.Guest && m.Works) Bad(list, m.Name + " is not where the game looks for it.", "It is a machine for the game itself. Backhoe can put it in the right place.", "Fix it", delegate { store.PlaceMachine(mod); });
            if (m.Refused != null) Bad(list, "The game would not load " + m.Name + ".", m.Refused, "Turn it off", delegate { store.Switch(mod, false); });
            if (m.OffInGame) Bad(list, m.Name + " is switched off in the game.", "Dirt Town has its own switch for machines. In its main menu, open MODS, switch it on there, then start the game again.", null, null);
            if (m.Guest) continue;                       // the other loader keeps its own log
            if (m.Folder.StartsWith("_")) continue;      // turned off on purpose
            if (m.Nested) Bad(list, m.Name + " is one folder too deep, so it will not load.", "", "Fix it", delegate { store.MoveUp(mod); });
            else if (m.Unzipped) Bad(list, m.Name + " was unzipped by hand, so it will not load.", "Remove it here, then use Add a mod with the .zip itself.", "Remove it", delegate { store.Remove(mod); });
            else if (m.OtherLoader) Bad(list, m.Name + " was made for another mod loader.", "Backhoe can run veilednet's loader for it. That is a free download from its GitHub page.", "Turn that on", guest.TurnOn);
            else if (m.Crashed) Bad(list, m.Name + " crashed the game, so it was turned off.", "The game crashed while it was starting. Look for an update, or try it once more.", "Turn it on again", delegate { store.Switch(mod, true); });
            else if (!m.Works && !m.CanSwitch) Bad(list, m.Name + " will not load.", m.State.Replace("Will not load: ", "") + ".", null, null);
            else if (m.Works && !string.IsNullOrEmpty(build) && m.GameBuilds.Count > 0 && !m.GameBuilds.Contains(build))
                Bad(list, m.Name + " is for another version of the game.", "It does nothing until it is updated. The game may have been updated since.", "Turn it off", delegate { store.Switch(mod, false); });
            else if (m.Works && log != null)
            {
                string start = m.Folder + (m.Version == "" ? "" : " " + m.Version) + ": ";
                string said = log.FirstOrDefault(l => l.StartsWith(start, StringComparison.OrdinalIgnoreCase));
                if (said == null || said.EndsWith(": active") || said.Contains("turned off")) continue;
                string reason = log.LastOrDefault(l => l.StartsWith("[" + m.Folder + "] ", StringComparison.OrdinalIgnoreCase));
                if (m == ours && (twoMenus || (reason != null && reason.Contains("other loader's machine menu is on")))) continue;   // said above, or solved since
                Bad(list, m.Name + " did not start the last time you played.", reason != null ? reason.Substring(m.Folder.Length + 3) : said.Substring(start.Length), "Turn it off", delegate { store.Switch(mod, false); });
            }
        }
        if (mods.Count > 0 && list.All(i => i.Good))
        {
            int on = mods.Count(m => m.Works);
            Good(list, on + " of " + mods.Count + (mods.Count == 1 ? " mod is on." : " mods are on."), log == null ? "Start the game once to be sure they run." : on > 0 ? "They started fine the last time you played." : "");
        }
        return list;
    }

    public static void Good(List<HealthItem> l, string text, string more) { l.Add(new HealthItem { Good = true, Text = text, More = more }); }
    public static void Bad(List<HealthItem> l, string text, string more, string fixText, Action fix) { l.Add(new HealthItem { Text = text, More = more, FixText = fixText, Fix = fix }); }
}
