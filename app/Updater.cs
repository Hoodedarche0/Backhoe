// Looks for a newer Backhoe on its GitHub page, downloads it and starts its installer.
//
// This runs a downloaded program, so it is strict. The file must come from this project's own
// releases over HTTPS, match the SHA-256 that GitHub lists, and say that it is this product in the
// version that was offered. If anything is off, nothing is run.
//
// Releases are not signed yet, so an unsigned file is accepted. One that does have a signature must
// have a good one, by SignPath Foundation. Once releases are signed, refuse Signature.None too.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

public class Release
{
    public Version Version;
    public string Url, Sha256;
}

public static class Updater
{
    public const string Repo = "Hoodedarche0/Backhoe";
    const string FileName = "BackhoeSetup.exe", Signer = "SignPath Foundation";
    const string Settings = @"HKEY_CURRENT_USER\Software\Mod Loader for Dirt Town";
    // Versions 0.9.1 to 0.14.0 only accept an installer with the first name, so the installer keeps it.
    static readonly string[] Products = { "Backhoe Mod Loader", "Backhoe Mod Manager" };
    public const string FolderPrefix = "BackhoeUpdate-";
    const int MaxInfo = 1 << 20, MaxSetup = 64 << 20;

    public static Version Current
    {
        get { Version v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, v.Build); }
    }

    // On unless the person turned it off.
    public static bool Enabled
    {
        get { object v = Registry.GetValue(Settings, "CheckForUpdates", 1); return !(v is int) || (int)v != 0; }
        set { Registry.SetValue(Settings, "CheckForUpdates", value ? 1 : 0, RegistryValueKind.DWord); }
    }

    // The newer version, or null if this one is the newest.
    public static Release Check() { return Read(LatestRelease(Repo), Current); }
    public static Release Read(string json, Version current) { return Read(json, current, Repo, FileName); }

    // What changed after one version, up to and including another. Newest first, as plain text.
    public static string Notes(string repo, Version from, Version to)
    {
        using (var memory = new MemoryStream())
        {
            Fetch("https://api.github.com/repos/" + repo + "/releases?per_page=15", memory, MaxInfo, 10000);
            return ReadNotes(Encoding.UTF8.GetString(memory.ToArray()), from, to);
        }
    }

    public static string ReadNotes(string json, Version from, Version to)
    {
        var all = new JavaScriptSerializer { MaxJsonLength = MaxInfo }.DeserializeObject(json) as IEnumerable;
        if (all == null || all is string) throw new InvalidDataException("GitHub's answer could not be read.");
        var found = new List<KeyValuePair<Version, string>>();
        foreach (var r in all.OfType<Dictionary<string, object>>())
        {
            Version v;
            string tag = Get(r, "tag_name") as string ?? "";
            if (!tag.StartsWith("v") || !Version.TryParse(tag.Substring(1), out v) || v <= from || v > to) continue;
            if (Equals(Get(r, "draft"), true) || Equals(Get(r, "prerelease"), true)) continue;
            found.Add(new KeyValuePair<Version, string>(v, Plain(Get(r, "body") as string ?? "")));
        }
        return string.Join("\r\n\r\n", found.OrderByDescending(f => f.Key).Select(f => "Version " + f.Key + "\r\n\r\n" + (f.Value == "" ? "No notes." : f.Value)));
    }

    // Release notes without their formatting, and without the part about how to install.
    static string Plain(string text)
    {
        if (text.Length > 6000) text = text.Substring(0, 6000);
        text = text.Replace("\r", "");
        int how = text.IndexOf("**Already have", StringComparison.Ordinal);
        if (how >= 0) text = text.Substring(0, how);
        text = Regex.Replace(text, @"\[([^\]\n]*)\]\([^)\n]*\)", "$1").Replace("**", "").Replace("`", "");
        text = new string(text.Where(c => c == '\n' || (!char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format)).ToArray());
        return text.Trim().Replace("\n", "\r\n");
    }

    // What GitHub says about the newest release of a repository, such as "Hoodedarche0/Backhoe".
    public static string LatestRelease(string repo)
    {
        using (var memory = new MemoryStream())
        {
            Fetch("https://api.github.com/repos/" + repo + "/releases/latest", memory, MaxInfo, 10000);
            return Encoding.UTF8.GetString(memory.ToArray());
        }
    }

    public static Release Read(string json, Version current, string repo, string fileName)
    {
        var info = new JavaScriptSerializer { MaxJsonLength = MaxInfo }.DeserializeObject(json) as Dictionary<string, object>;
        if (info == null) throw new InvalidDataException("GitHub's answer could not be read.");
        if (Equals(Get(info, "draft"), true) || Equals(Get(info, "prerelease"), true)) return null;
        Match tag = Regex.Match(Get(info, "tag_name") as string ?? "", @"\Av([0-9]{1,5})\.([0-9]{1,5})\.([0-9]{1,5})\z");
        if (!tag.Success) throw new InvalidDataException("The newest release has no version number.");
        var version = new Version(int.Parse(tag.Groups[1].Value), int.Parse(tag.Groups[2].Value), int.Parse(tag.Groups[3].Value));
        if (version <= current) return null;

        var assets = Get(info, "assets") as IEnumerable;
        Dictionary<string, object> file = assets == null ? null : assets.OfType<Dictionary<string, object>>().FirstOrDefault(a => fileName.Equals(Get(a, "name") as string, StringComparison.OrdinalIgnoreCase));
        if (file == null) throw new InvalidDataException("The newest release does not have the file.");
        string url = Get(file, "browser_download_url") as string ?? "";
        if (!url.Equals("https://github.com/" + repo + "/releases/download/" + tag.Value + "/" + fileName, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The download is not where it should be.");
        Match digest = Regex.Match(Get(file, "digest") as string ?? "", @"\Asha256:([0-9a-f]{64})\z");
        if (!digest.Success) throw new InvalidDataException("The download has no checksum.");
        return new Release { Version = version, Url = url, Sha256 = digest.Groups[1].Value };
    }

    static object Get(Dictionary<string, object> d, string key) { object v; return d.TryGetValue(key, out v) ? v : null; }

    // Downloads, checks and starts the installer. It waits for this window to close, and opens it again after.
    public static void Install(Release release)
    {
        // A new folder with a random name, so nothing can be waiting in it for the installer to pick up.
        string folder = Path.Combine(Path.GetTempPath(), FolderPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, FileName);
        using (var to = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None)) Fetch(release.Url, to, MaxSetup, 30000);
        // Held open from the check until it runs, so it cannot be swapped in between.
        using (var hold = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            string problem = Problem(hold, file, release.Sha256, release.Version);
            if (problem != null)
                throw new InvalidDataException("The update did not pass its safety check, so it was not installed. Nothing has changed.\n\n" + problem);
            Process.Start(new ProcessStartInfo(file, "/SILENT /NORESTART /UPDATE=1") { UseShellExecute = false, WorkingDirectory = folder }).Dispose();
        }
    }

    public static string Sha256Of(Stream content)
    {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(content)).Replace("-", "").ToLowerInvariant();
    }

    // What is wrong with a downloaded installer, or null if nothing is.
    public static string Problem(Stream content, string file, string sha256, Version version)
    {
        if (Sha256Of(content) != sha256) return "The file is damaged or was changed on the way.";
        Signature signature = CheckSignature(file);
        if (signature == Signature.Bad) return "The file's signature is not valid.";
        if (signature == Signature.Good)
            using (var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(file)))
                if (cert.GetNameInfo(X509NameType.SimpleName, false) != Signer) return "The file was signed by someone else.";
        FileVersionInfo info = FileVersionInfo.GetVersionInfo(file);
        if (!Products.Contains((info.ProductName ?? "").Trim())) return "The file is a different program.";
        if (new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart) != version) return "The file is a different version.";
        return null;
    }

    // Installers from earlier updates. One that is still running is left for next time.
    public static void CleanUp()
    {
        try
        {
            foreach (string d in Directory.GetDirectories(Path.GetTempPath(), FolderPrefix + "*"))
                if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0)
                    try { Directory.Delete(d, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static void Fetch(string url, Stream to, int most, int timeout)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var ask = (HttpWebRequest)WebRequest.Create(url);
        ask.UserAgent = "Backhoe";      // GitHub wants a name. Nothing about the person or PC is sent.
        ask.Timeout = ask.ReadWriteTimeout = timeout;
        ask.MaximumAutomaticRedirections = 5;
        using (var answer = (HttpWebResponse)ask.GetResponse())
        {
            Uri from = answer.ResponseUri;
            if (from.Scheme != "https" || !(from.Host == "api.github.com" || from.Host == "github.com" || from.Host.EndsWith(".githubusercontent.com")))
                throw new InvalidDataException("The download came from an unexpected place.");
            using (Stream s = answer.GetResponseStream())
            {
                var part = new byte[65536];
                int n, total = 0;
                while ((n = s.Read(part, 0, part.Length)) > 0)
                {
                    if ((total += n) > most) throw new InvalidDataException("The download is far too big.");
                    to.Write(part, 0, n);
                }
            }
        }
    }

    // ---- Windows' own signature check, the one Explorer uses
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileInfoW { public int Size; public string Path; public IntPtr File, Subject; }

    [StructLayout(LayoutKind.Sequential)]
    struct TrustData
    {
        public int Size; public IntPtr Policy, Sip; public int Ui, Revocation, Choice; public IntPtr File;
        public int Action; public IntPtr State, Url; public int Flags, Context; public IntPtr Settings;
    }

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);

    enum Signature { None, Good, Bad }

    // A signed program says in its header where the signature is.
    static bool HasSignature(string path)
    {
        using (var r = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)))
        {
            r.BaseStream.Position = 0x3c;
            uint pe = r.ReadUInt32();
            r.BaseStream.Position = pe;
            if (r.ReadUInt32() != 0x4550) throw new InvalidDataException("The file is not a program.");
            r.BaseStream.Position = pe + 24;
            int directories = r.ReadUInt16() == 0x20b ? 112 : 96;
            r.BaseStream.Position = pe + 24 + directories + 4 * 8;
            return r.ReadUInt32() != 0 || r.ReadUInt32() != 0;
        }
    }

    static Signature CheckSignature(string path)
    {
        // Windows can answer "not signed" for a file whose signature is broken, so look for one here first.
        if (!HasSignature(path)) return Signature.None;
        var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        var file = new FileInfoW { Size = Marshal.SizeOf(typeof(FileInfoW)), Path = path };
        IntPtr p = Marshal.AllocHGlobal(file.Size);
        try
        {
            Marshal.StructureToPtr(file, p, false);
            // No windows, check the file, keep no state, trust only what is right for running programs.
            var data = new TrustData { Size = Marshal.SizeOf(typeof(TrustData)), Ui = 2, Revocation = 0, Choice = 1, File = p, Action = 0, Flags = 0x100 };
            return WinVerifyTrust(new IntPtr(-1), ref action, ref data) == 0 ? Signature.Good : Signature.Bad;
        }
        finally { Marshal.DestroyStructure(p, typeof(FileInfoW)); Marshal.FreeHGlobal(p); }
    }
}
