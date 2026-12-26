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
  - Seen in the running game, build `8bc760ee0dcf`: the whole DRILL panel is gone, both with the drill in hand and while drilling. The bottom right now has a small controls card instead: "Drill a hole LMB", "Swap to Tab", "Minimize F1". No depth anywhere
  - **Chosen, in progress.** Plan A: fill in the drill's caption, which is blank while drilling, so the number shows wherever the game puts captions. Check first where that is
  - Alternate, for later. Plan B, to look like the old panel: add drawing to the loader and draw a small DRILL panel at the bottom left
  - Lead, build `8bc760ee0dcf`, from reading the code and not yet tested in the game:
    - `0xd36710` makes the drill's caption ("drill in hand ...") as a std::string. It returns an empty one when the byte at walker `+0x1b50` is 1 to 3, which looks like "drilling now"
    - It is called from one place, `0x128b5e9`. A mod can take over that call and fill in the empty caption
    - "drilling 1.50 m" is 15 characters, which fits inside a std::string without allocating memory
    - Still to find: where the live depth is kept. `0xd30e30` handles the holes and is the place to start
    - The loader needs one new feature first: taking over a call safely, checked like patches are
  - Display only, so it should not affect other players, and only people who want it need it
