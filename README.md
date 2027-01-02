<img src="assets/logo.png" width="96" alt="Backhoe logo: a digging bucket carrying a block">

# Backhoe

**The mod manager for [Dirt Town](https://store.steampowered.com/app/5275590/Dirt_Town/).** Add, update, share and switch mods, back up your saves, and play, all from one window. No game files are changed. One small installer, Windows 10 and 11.

> **Early test build.** Every change is tested automatically on Windows with a stand-in game. It has also run the real game, with five players. Expect rough edges, and tell us about them under Issues.

## A huge thank you

**Backhoe would not be possible without these two.** They worked out how Dirt Town ticks, shared what they built, and gave their blessing for Backhoe to build on it:

- **[veilednet](https://github.com/veilednet)**, for [Dirt Town Mod Loader](https://github.com/veilednet/DirtTownModLoader). It is what lets Backhoe run ROADZILLA and so many other mods.
- **Strxggle**, for [Vehicle Spawn Menu](https://www.nexusmods.com/dirttown/mods/62), where the F10 machine menu began.

If you enjoy Backhoe, please visit their pages and leave them some love too.

## Install

1. Close Dirt Town.
2. Download and run [`BackhoeSetup.exe`](https://github.com/Hoodedarche0/Backhoe/releases/latest). It finds your Dirt Town folder through Steam. If it picks the wrong one, choose the folder that contains `dirttown.exe`.
3. Start the game, then open `mods\mod-loader.log` in the game folder. It lists the game build and every mod it loaded.

Windows may say **"Windows protected your PC"** because the installer is not code signed. If you got it from this repository, choose **More info**, then **Run anyway**.

There is no admin prompt. Backhoe installs for your Windows account only.

## Play

Open Backhoe and click **Play**. It starts the game through Steam, so cloud saves and joining friends work as always. Starting it from Steam yourself works too: your mods run either way.

**Play** does two more things for you:

- It backs up your saves first, if anything changed since the last backup. The newest 10 of these are kept. They are marked "Before playing", and other backups are never removed.
- It warns you if the game was updated, or is about to be, and your mods are not ready for it. Those mods do nothing until they are updated. The game itself plays as normal.

## Back up and restore saves

Close the game, open **Backhoe Mod Manager** from the desktop or Start menu, and use the **Saves** tab.

- **Back up my saves now** makes a new dated backup.
- **Restore the selected backup** puts that one back. It asks first.
- **Delete the selected backup** sends one to the Recycle Bin. It asks first, and never touches your current saves.

It is hard to go wrong:

- Your current saves are backed up before every restore. To undo a restore, restore the backup marked "Before a restore".
- The buttons are off while the game is running.
- If a copy fails or the PC loses power part way, your saves stay as they were, or are put right the next time you open Backhoe.
- Apart from old "Before playing" ones, backups are only deleted when you ask, not even by uninstalling.

If Steam asks which saves to keep after a restore, choose the ones on this PC.

Running setup also makes a backup before it changes anything. Backups cover every Steam account on this Windows account: saves, your own sites, progress, paint and settings. Photos, movies, downloaded mods, logs and debug dumps are not included, and a restore leaves them alone. Everything is in `%APPDATA%\Dirt Town Save Backups`.

Copying `version.dll` in by hand does not make a backup or add the app. Use the installer.

## Add a mod

Click **Discover** on the **Mods** tab to look through mods by anyone. Search, or pick a kind. Backhoe adds some with one click and opens the page of the others.

**Made a mod?** [Ask for a place in the list](https://github.com/Hoodedarche0/Backhoe/issues/new?template=list-a-mod.yml). Your files stay on your own page.

To add a zip you have, drop the mod's zip on the window, or click **Add a mod**. Close the game first. Adding a newer version of a mod keeps your settings.

Mods are programs with full access to your files. Only add ones you trust, and do not run the game as administrator. See [SECURITY.md](SECURITY.md).

Flip the switch next to a mod to turn it on or off. It counts from the next time the game starts.

Click **Settings** on a mod to change how it works, such as the number of charges in More Dynamite. Mods without settings do not have the button. Changes count the next time the game starts.

Click **Steam mods** to see the mods and maps you have from the Steam Workshop, and why the game is not using one. Backhoe never changes those. **Open its page** opens one in Steam.

**Presets** saves the mods that are on, with their settings, under a name, so you can switch between a solo set and a crew set. Using a preset never installs or removes a mod.

**Refresh**, or F5, looks again and tells you what changed. On the Mods tab it also checks for updates. On the Saves tab it also says whether your saves are newer than your last backup.

**Remove the selected mod** sends a mod and its settings to the Recycle Bin. It asks first.

### If the game crashes while starting

- If a mod crashes the game while it is loading, the loader turns that mod off at the next start. The Mods tab says so, and you can turn it on again
- If the game crashes twice in a row within 30 seconds of starting, it starts without mods. Open the **Health check** and click **Try the mods again** when you are ready
- This works even if you start the game from Steam. It cannot see a crash where the game decides to stop by itself, because that looks like closing it

You can also do it by hand. **Open the mods folder** takes you there. It should look like this:

```
Dirt Town\
  dirttown.exe
  version.dll          <- the loader
  mods\
    mod-loader.log
    big-crew\
      big-crew.dll     <- same name as its folder
      config.ini       <- its settings, if it has any
      disabled         <- an empty file with this name turns the mod off
```

## Play with friends

Some mods, such as Big Crew, need everyone in the session to have them. Click **Share mods**:

- **Copy list** or **Save list** makes a list to read, with the name, version and download page of each mod you have on.
- **Copy crew code** makes a short code. Friends paste it into the same window and click **Compare** to see which mods are missing, turned off, or different from yours. **Get** then adds missing or older copies of Big Crew, Drill Depth and More Dynamite. Other mods they add themselves. **Use their settings** copies your settings for the mods you both have, after asking.

Neither holds anything about you or your PC. Comparing a code never downloads or changes anything by itself.

## Health check

If something is wrong, the top of the **Mods** tab says so. Click **Show me** or **Health check** for the list. Backhoe can fix some problems for you, such as a mod in the wrong folder. It also says when a mod needs another one that is missing or off, when one is there twice, and when two are known not to go together.

To see whether a mod causes a problem, click **Turn all off** on the Mods tab and play. The same button turns the same ones back on.

**Still stuck?** In the Health check, click **Make a report to send**. It saves a zip with your versions, your list of mods, the health check and the logs of the two loaders. Nothing is sent by itself. Backhoe takes out your Windows name and Steam ID, but look inside before you share it.

## Updates

Backhoe looks for a newer version when you open it. If there is one, a yellow button appears at the bottom of the window. Click it to see what changed. Nothing is installed until you say yes.

An update backs up your saves, keeps your mods and settings, and opens Backhoe again when it is done. Close the game first. **Turn off update checks** is at the bottom of the window.

**Mods too:** if a mod has a newer version, the **Mods** tab says so. Click **Update** to see what changed and get it. Your settings are kept. This works for mods that say which GitHub page they come from.

## Uninstall

Close the game, then use **Settings > Apps > Installed apps** (Windows 11), **Settings > Apps** (Windows 10) or **Control Panel > Programs and Features**. Look for **Backhoe Mod Manager**.

Your saves and save backups are not touched. Your mods stay in the `mods` folder and do nothing without the loader. Delete the folder if you do not want them.

## Other mod loaders

Backhoe comes with its own mod loader, the small `version.dll` in the game's folder. Dirt Town can only use one, so two loaders cannot run together. If setup finds another one, it sets it aside and puts it back when you uninstall. If another loader takes Backhoe's place later, or the file goes missing, your mods stop without a word in the game. Backhoe says so on the Mods tab and when you click **Play**, and one click puts it back.

### Mods made for Dirt Town Mod Loader

Some mods, such as ROADZILLA, are made for [Dirt Town Mod Loader](https://github.com/veilednet/DirtTownModLoader) by veilednet. Backhoe can run that loader, unchanged, as a part of itself, next to your Backhoe mods.

- Drop the mod's **.zip** on the Mods tab, without unzipping it. Backhoe asks before it gets the other loader from its own GitHub page, and accepts only the exact file it was tested with. If a zip comes with an install script, do not run the script
- Machines packed for the game's own MODS page work the same way: drop the .zip, and Backhoe puts them where the game looks
- Do not copy that loader's `version.dll` into the game yourself. It would take Backhoe's place
- Machines also have a switch in the game, on the **MODS** page of its main menu. Both have to be on
- Click **Settings** next to one of these mods to change its keys and other settings. Most count right away, even while you play
- Its F10 machine menu starts off. To use it, click **Settings** next to one of these mods, then **The other loader's settings**
- Some of these mods need its **extended Luau** setting. Backhoe tells you and offers to turn it on. It also gives more access to the scripts of anyone whose game you join, so only join people you trust
- Its author says that playing online with these mods is not supported yet
- To stop using it, click **Turn it off** in the Health check. Machines it added to the game stay there: switch them off on the game's MODS page

Dirt Town Mod Loader is by veilednet, under the MIT licence. It is not part of Backhoe's download. Its licence is saved beside it, in `mods\.other-loader`.

## If something goes wrong

| What you see | What to do |
| --- | --- |
| No `mod-loader.log` | The loader did not start. Run setup again and check the folder. |
| "Game build: not recognised" | The game changed how it stores its version. The loader needs an update. |
| "the game's code is different here" | The game was updated. That mod needs an update. Nothing was changed. |
| "another mod already changed this place" | Two mods clash. Turn one off. |
| The game will not start | Uninstall the loader, or delete `version.dll`, then try again. |

## Make a mod

1. Copy `mods/_template`. Give the folder and the `.cpp` file your mod's name.
2. Write your mod. The whole API is one short header, [`sdk/mod_loader.h`](sdk/mod_loader.h): write to the log, read a setting, patch the game in memory, and take over one of its calls.
3. Put your mod's name and version in `mod.ini`. The app and the log show them. If it only works on some game versions, list them under `game_build`. To let Backhoe update it, put its GitHub page under `page`, and give each release a tag such as `v1.2.0` and a zip named after the mod's folder.
4. If it has settings, put their values in `config.ini` and describe them in `settings.ini`. The template shows how. Backhoe makes the settings window from that.
5. Run `python build.py`. Your mod is in `dist/mods`.

Every patch lists the bytes it expects to find. The loader applies all of a mod's patches or none, and refuses if the game or another mod does not match.

## Build

You need Python 3.8+, LLVM and, for the installer, Inno Setup 6.3+:

```
winget install LLVM.LLVM
winget install JRSoftware.InnoSetup
python build.py
powershell -ExecutionPolicy Bypass -File app\build.ps1
"%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" installer\mod-loader.iss
```

The installer is `dist\BackhoeSetup.exe`. GitHub Actions also builds and tests it on every push. To publish the version in the code, run the **build** workflow by hand from the Actions tab, with **publish** ticked.

## Code signing policy

Releases are not signed yet. That is planned for later. Until then, Windows warns about the installer the first time you run it.

- **Who does what:** [StressfulGengar](https://github.com/Hoodedarche0) maintains the project, reviews every change and approves every release.
- **What gets signed:** only files that GitHub Actions builds from the source in this repository.
- **Changes to your PC:** setup adds `version.dll` and a `mods` folder to the game's folder, the Backhoe app, its shortcuts and an entry in Windows' list of apps. Uninstalling removes them, except your mods and save backups.

## Privacy

Backhoe collects nothing about you, and has no accounts or statistics. Its log and your save backups stay on your PC.

When you open the app, it asks GitHub for the newest version of Backhoe and of your mods that have a GitHub page, and for the list of changes when you look at an update. No information about you or your PC is added to that request, but GitHub sees your IP address, as any website does ([GitHub's privacy statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement)). You can turn this off at the bottom of the window. The loader inside the game never goes online. Mods are separate programs and can behave differently.

## Licence

[MIT](LICENSE). Unofficial, and not connected to Skyturns. No game files are included, and none should ever be committed here.
