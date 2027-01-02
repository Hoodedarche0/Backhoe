// A zip to send along with a question: which versions, which mods, what the Health check says, and the two
// loaders' logs. Names of Windows accounts, Steam IDs and game accounts are taken out first.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

public static class Report
{
    public const string Page = "https://github.com/Hoodedarche0/Backhoe/issues/new?template=problem.yml";
    const int MaxLog = 1 << 20;

    public static string Clean(string text)
    {
        text = Regex.Replace(text, @"(?i)([a-z]:[\\/]+(?:users|documents and settings)[\\/]+)[^\\/\r\n""':*?<>|]+", "$1someone");
        text = Regex.Replace(text, @"(?i)(Dirt Town[\\/]+)[0-9]{3,12}(?=[\\/]|\b)", "$1account");
        text = Regex.Replace(text, @"\b7656119[0-9]{10}\b", "steam-id");
        foreach (string name in new[] { Environment.UserName, Environment.MachineName }.Where(n => n.Length > 2)) text = Regex.Replace(text, @"(?i)(?<![A-Za-z0-9])" + Regex.Escape(name) + @"(?![A-Za-z0-9])", "someone");
        return text;
    }

    public static string Words(ModStore mods, string build, Version app, List<HealthItem> health)
    {
        var s = new StringBuilder();
        object name = null, number = null;
        try
        {
            const string key = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            name = Registry.GetValue(key, "ProductName", ""); number = Registry.GetValue(key, "CurrentBuild", "");
        }
        catch (Exception) { }
        s.AppendLine("Backhoe " + app + ", loader " + (mods.LoaderVersion() ?? "missing") + ", other loader " + (!mods.Guest.Installed ? "not here" : (mods.Guest.Old ? "another version than " : "") + Guest.Version + (mods.Guest.On ? ", on" : ", off")));
        s.AppendLine("Dirt Town " + (string.IsNullOrEmpty(build) ? "not recognised" : build));
        int n;     // Windows 11 still calls itself 10 here
        s.AppendLine((int.TryParse(number as string, out n) && n >= 22000 ? (name as string ?? "").Replace("Windows 10", "Windows 11") : name) + ", build " + number);
        s.AppendLine().AppendLine("MODS");
        foreach (ModInfo m in mods.List()) s.AppendLine("- " + m.Name + (m.Version == "" ? "" : " " + m.Version) + " [" + m.Folder + "]: " + m.State);
        s.AppendLine().AppendLine("IN THE GAME");
        foreach (GameMod m in GameMods.List()) s.AppendLine("- " + m.Name + (m.Steam == "" ? "" : " [" + m.Steam + "]") + ": " + m.About);
        s.AppendLine().AppendLine("HEALTH CHECK");
        foreach (HealthItem h in health) s.AppendLine((h.Good ? "ok       " : "problem  ") + h.Text + (string.IsNullOrEmpty(h.More) ? "" : " " + h.More));
        return s.ToString();
    }

    public static void Make(string zip, ModStore mods, string build, Version app, List<HealthItem> health)
    {
        using (var z = new ZipArchive(new FileStream(zip, FileMode.CreateNew), ZipArchiveMode.Create))
        {
            Add(z, "report.txt", Words(mods, build, app, health));
            foreach (string log in new[] { "mod-loader.log", "modloader.log" })
            {
                string text = Tail(Path.Combine(mods.ModsFolder, log));
                if (text != null) Add(z, log, text);
            }
        }
    }

    static void Add(ZipArchive z, string name, string text)
    {
        using (var w = new StreamWriter(z.CreateEntry(name).Open(), new UTF8Encoding(false))) w.Write(Clean(text));
    }

    // The end of it, if it is long. The game may be writing it.
    static string Tail(string file)
    {
        if (!File.Exists(file)) return null;
        using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            bool cut = s.Length > MaxLog;
            if (cut) s.Seek(-MaxLog, SeekOrigin.End);
            using (var r = new StreamReader(s)) return (cut ? "(the beginning is left out)\r\n" + r.ReadLine() + "\r\n" : "") + r.ReadToEnd();
        }
    }
}
