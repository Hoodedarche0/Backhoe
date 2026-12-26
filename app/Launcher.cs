// Starts Dirt Town the way Steam does it, so cloud saves, the overlay and joining friends all work.
using System;
using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;

public static class Launcher
{
    const string Game = "steam://rungameid/5275590";

    // Asks Steam to start the game. Null if Steam was asked, or what is wrong.
    public static string Play()
    {
        using (RegistryKey steam = Registry.ClassesRoot.OpenSubKey(@"steam\shell\open\command"))
            if (steam == null) return "Steam was not found on this PC. Open Steam once, then try again.";
        try
        {
            Process p = Process.Start(new ProcessStartInfo(Game) { UseShellExecute = true });
            if (p != null) p.Dispose();
            return null;
        }
        catch (Win32Exception e) { return "Steam could not be opened. Start the game from Steam instead.\n\n" + e.Message; }
    }
}
