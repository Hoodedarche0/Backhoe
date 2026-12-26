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
  - The loader has no way to draw on screen yet. Either find the game's own readout and turn it back on, or add drawing to the loader first.
  - What it did: while drilling, a number showed the current depth and counted up until the hole reached 1.5 m
  - Where: floating right at the side of the drill, like a small display screen, but not part of the drill's model. It stayed up after reaching 1.5 m
  - So it needs text placed in the 3D world at the drill, not a caption at the edge of the screen. First look at how the game draws its own in-world labels
  - Two guides from launch week describe a panel reading "drilling 0.83 m" up to "drilling 1.50 m", one of them placing it at the bottom left. The owner remembers it beside the drill. Footage should settle which
  - Still wanted: footage from before December 10, for size, colour and wording
