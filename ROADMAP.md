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

## Done in 0.6.0

- [x] Delete backups from inside the app
- [x] Open the mods folder, and list installed mods with their versions
- [x] A logo for the app, the installer and the README

## Later

- [ ] Refine the app window
- [ ] Update the mods for new game builds

## Mod ideas

Each mod gets its own repository, like Big Crew.

- [ ] **Drill depth readout:** bring back the drill's distance indicator, which the December 10 update removed
  - Build `8bc760ee0dcf` still works the depth out: its log text includes "bore %d drilled on to %.2f m". So the number should be readable, and only the display is missing.
  - Settled from a launch-week screenshot (All Things How, quartz pillars guide): it was in the game's own black DRILL panel at the bottom left. First row: a green DRILL badge, then "drilling 1.50 m", then "LMB drill". Second row: SWAP, rock anchor, "Tab swap"
  - Counts up to 1.50 m and stays there while drilling
  - Plan: put the number back into that panel's own text, so the loader does not need to draw anything
