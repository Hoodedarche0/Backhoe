// Huge thanks to veilednet: Backhoe would not be possible without this.
// veilednet's Dirt Town Mod Loader (MIT licence), run unchanged as a part of Backhoe, for the mods that
// need it. It is downloaded from its own GitHub page the first time someone wants it. Only this exact
// file is accepted. Our loader starts it, see loader.cpp.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

public class Guest
{
    public const string Version = "4.1.7", Page = "https://github.com/veilednet/DirtTownModLoader";
    const string Url = Page + "/releases/download/v4.1.7/DirtTownModLoader_4.1.7.zip";
    const string ZipHash = "d657b3ab307b13b81f8377df8770f6385509606c31dc9e58e806862c1ae46ff8";
    const string DllHash = "90115d0d75cc6f46056d542453b0d03fa08b2d05c9fc9c0cb5353668b6a1c473";

    readonly string dir, configs;
    public Guest(string game) { dir = Path.Combine(game, "mods", ".other-loader"); configs = Path.Combine(game, "mod_configs"); }

    string Dll { get { return Path.Combine(dir, "dtml.dll"); } }
    string Mark { get { return Path.Combine(dir, "disabled"); } }
    public bool Installed { get { return File.Exists(Dll); } }
    public bool On { get { return Installed && !File.Exists(Mark); } }
    public bool Crashed
    {
        get
        {
            try { return Installed && File.Exists(Mark) && File.ReadAllText(Mark).StartsWith("crashed:"); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
    // The file there is not the one this Backhoe goes with, for example after a Backhoe update.
    public bool Old { get { return Installed && Hash(File.ReadAllBytes(Dll)) != DllHash; } }

    static string Hash(byte[] b) { using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(b).Select(x => x.ToString("x2"))); }

    public void TurnOn()
    {
        if (SaveStore.GameIsRunning()) throw new IOException("Dirt Town is running. Close the game first.");
        if (!Installed || Old)
        {
            var zip = new MemoryStream();
            Updater.Fetch(Url, zip, 4 << 20, 30000);
            if (Hash(zip.ToArray()) != ZipHash) throw new InvalidDataException("The download is not the file it should be, so it was not used.");
            byte[] dll, licence;
            using (var z = new ZipArchive(zip, ZipArchiveMode.Read))
            {
                dll = Read(z, "version.dll");
                licence = Read(z, "licenses/Dirt Town Mod Loader.txt");
                byte[] imgui = Read(z, "licenses/Dear ImGui.txt");
                licence = licence.Concat(Encoding.ASCII.GetBytes("\r\n\r\n")).Concat(imgui).ToArray();
            }
            if (Hash(dll) != DllHash) throw new InvalidDataException("The download is not the file it should be, so it was not used.");
            Directory.CreateDirectory(dir);
            ModSettings.Put(Path.Combine(dir, "LICENSES.txt"), licence);
            ModSettings.Put(Dll, dll);
        }
        // Its F10 machine menu can hand out any machine. Off, unless the person already has a file that says otherwise.
        if (!File.Exists(Ini)) Set(Menu, false);
        if (File.Exists(Mark)) File.Delete(Mark);
    }

    public const string Menu = "spawner", Luau = "extended luau";
    string Ini { get { return Path.Combine(configs, "mod_loader.ini"); } }
    // The loader takes "Extended_Luau" for "extended luau".
    static string KeyOf(string line)
    {
        int eq = line.IndexOf('=');
        if (eq < 1 || line.TrimStart().StartsWith("#") || line.TrimStart().StartsWith(";")) return "";
        return string.Join(" ", line.Substring(0, eq).Split(new[] { ' ', '\t', '_' }, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
    }

    // One of its on and off settings, as the loader reads it.
    public bool Has(string key)
    {
        string value = null;
        try { if (File.Exists(Ini)) value = File.ReadAllLines(Ini).Where(l => KeyOf(l) == key).Select(l => l.Substring(l.IndexOf('=') + 1).Trim().ToLowerInvariant()).LastOrDefault(); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return value == null ? key == Menu : value == "true" || value == "yes" || value == "on" || value == "1";
    }

    // Changes that line and leaves the rest of the file alone.
    public void Set(string key, bool on)
    {
        Encoding bytes = Encoding.GetEncoding(28591);
        string text = File.Exists(Ini) ? bytes.GetString(File.ReadAllBytes(Ini)) : "";
        // Under this comment of its older versions, the loader turns the menu back on by itself.
        text = text.Replace("# Enable the optional machine menu. Restart after changing this.", "# The F10 machine menu. Set false to turn it off. Restart after changing this.");
        var lines = text.Split('\n').ToList();
        string now = key + " = " + (on ? "true" : "false");
        bool found = false;
        for (int i = 0; i < lines.Count; i++) if (KeyOf(lines[i]) == key) { lines[i] = now + (lines[i].EndsWith("\r") ? "\r" : ""); found = true; }
        text = string.Join("\n", lines);
        if (!found) text = text.TrimEnd() + (text.Trim() == "" ? "" : "\r\n") + now + "\r\n";
        Directory.CreateDirectory(configs);
        ModSettings.Put(Ini, bytes.GetBytes(text));
    }

    // What a mod.toml says about it. There is no key for this, so authors write it in words.
    public static bool Wants(string toml)
    {
        return Regex.IsMatch(toml, @"extended[ _]luau", RegexOptions.IgnoreCase) && !Regex.IsMatch(toml, @"(\bnot?\b|n't|\bwithout\b)[^.\r\n]{0,25}extended[ _]luau", RegexOptions.IgnoreCase);
    }

    public void TurnOff()
    {
        if (SaveStore.GameIsRunning()) throw new IOException("Dirt Town is running. Close the game first.");
        if (On) File.WriteAllText(Mark, "");
    }

    static byte[] Read(ZipArchive z, string name)
    {
        ZipArchiveEntry e = z.GetEntry(name);
        if (e == null) throw new InvalidDataException("The download is not the file it should be, so it was not used.");
        using (Stream s = e.Open())
        using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
    }
}
