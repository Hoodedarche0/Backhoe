# To do

## Before going public

- [x] First real launch with Dirt Town: loader and Big Crew both start (0.4.0)
- [x] Solo: play a world with the mods on, save and reload
- [ ] Two players, with the guest not using the mod
- [ ] A session with 5 or more players
- [ ] Restore a real save and see how Steam Cloud reacts
- [ ] Move the repositories to an account that is not tied to the owner, if wanted
- [ ] **Code signing**, so Windows stops showing "Unknown publisher"
  - Sign `ModLoaderSetup.exe`, the uninstaller, `ModLoader.exe` and `version.dll`, all in the GitHub build
  - SignPath Foundation: free, needs a public open source repository, shows "SignPath Foundation" as the publisher. Check first that they accept a mod loader.
  - Azure Artifact Signing: about 10 USD a month, needs a verified legal name, which appears in the signature
  - Either way the SmartScreen warning fades with downloads over time. It does not stop on day one.
- [ ] **Keep Microsoft Defender happy.** There is no Defender certificate to buy. What helps:
  - Code signing, above
  - Send each public release to Microsoft for review at https://www.microsoft.com/wdsi/filesubmission, as the software developer. It needs a Microsoft account
  - Every GitHub build is scanned with Defender, so a detection shows up before friends see it

## Done in 0.7.0

- [x] Mods can take over a game call safely (HookCall)
- [x] Every build is scanned with Microsoft Defender

## Done in 0.6.0

- [x] Delete backups from inside the app
- [x] Open the mods folder, and list installed mods with their versions
- [x] A logo for the app, the installer and the README

## Later

- [ ] **On and off button for each mod** in the Mods tab
  - Adds or removes the `disabled` file the loader already looks for, so the loader itself does not change
  - Say that it takes effect the next time the game starts, and show that clearly if the game is running
  - Only for mods that can load. A broken one keeps its explanation instead
- [ ] Refine the app window
- [ ] Update the mods for new game builds

## Mod ideas

Each mod gets its own repository, like Big Crew.

- [ ] **Drill Depth 0.1.0:** shows "drilling 0.84 m" while drilling, as the game did before December 10. Built, and right against the game file
  - [ ] See it in the running game: does it show, and where
  - [x] Put it in its own private repository
  - [ ] Alternate, for later: bring back the look of the old black DRILL panel at the bottom left. The loader has to learn to draw on screen first, which other mods could use too
