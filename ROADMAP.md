# To do

## Before going public

- [x] First real launch with Dirt Town: loader and Big Crew both start (0.4.0)
- [x] Solo: play a world with the mods on, save and reload
- [ ] Two players, with the guest not using the mod
- [x] A fifth player joined, December 25 2026, and the game ran smoothly
  - From the host's debug dump, about 45 seconds after the fifth joined: 141 frames a second, 2.7 ms of the 16.7 ms a game step may take, no packets lost, 100 to 107 ms ping, and direct links between all guests
  - Host upload: 130 KB/s on average, about 1.1 MB/s for a few seconds as someone joins
  - Everyone joined through Steam's normal join, with no problems
  - All five had the loader and Big Crew installed, so this did not test guests without the mod
- [x] The fifth player left and rejoined, December 25 2026: back in the same place in the crew, records received 8.2 seconds after joining, linked to everyone again, no errors
  - The dump, about ten minutes after the fifth first joined: 99 frames a second, 3 ms of the 16.7 ms a game step may take, no packets lost
- [ ] Load a save made with five players, with the full crew and then with fewer people
- [ ] Five players for an hour or more
- [ ] Six to eight players
- [x] Restored a real save with the app, December 25 2026
- [ ] See how Steam Cloud reacts to a restored save
- [x] The repositories stay on the current account. The public name is StressfulGengar
- [ ] **Code signing, with SignPath Foundation. No new version goes out until this is done** (decided December 25 2026)
  - Sign `ModLoaderSetup.exe`, the uninstaller, `ModLoader.exe` and `version.dll`, all in the GitHub build
  - SignPath Foundation, free: the only route found that does not show the owner's name. Windows shows "SignPath Foundation". They decide case by case, so ask first whether a mod loader is acceptable, given their rule against tools that get around security
  - Azure Artifact Signing, about 10 USD a month: open to individuals in Canada, but shows the verified legal name. No custom name
  - Certum Open Source, about 49 EUR a year: also shows the legal name, and is hard to use from a GitHub build
  - None of them, EV certificates included, removes the SmartScreen warning on day one. It fades as downloads build up
  - Needed for SignPath:
    - [ ] A public repository, on the current GitHub account (Hoodedarche0). Private until the owner says so
    - [ ] A first release in the form to be signed. It has to be unsigned, so it can be the current 0.8.0
    - [x] A code signing policy and privacy statement in the README
    - [x] Product name and version inside `version.dll`. The app has them already
    - [ ] Two-factor sign-in on GitHub and SignPath
- [ ] **Keep Microsoft Defender happy.** There is no Defender certificate to buy. What helps:
  - Code signing, above
  - Send each public release to Microsoft for review at https://www.microsoft.com/wdsi/filesubmission, as the software developer. It needs a Microsoft account
  - Every GitHub build is scanned with Defender, so a detection shows up before friends see it

## Done in 0.8.0

- [x] A switch for each mod in the Mods tab
- [x] New look: job site picture, tool belt tabs, paper job notes, rolling wheel while it works

## Done in 0.7.0

- [x] Mods can take over a game call safely (HookCall)
- [x] Every build is scanned with Microsoft Defender

## Done in 0.6.0

- [x] Delete backups from inside the app
- [x] Open the mods folder, and list installed mods with their versions
- [x] A logo for the app, the installer and the README

## Later

- [ ] **Tell people about updates, and install them from the app**
  - When the app opens, not the game: look for a newer version, show "Version X is ready", and update only if the person says yes. One click downloads the installer and runs it, which also backs up saves
  - Later the same for mods, which each need a place in `mod.ini` to say where they come from
  - Has to wait until the repositories are public. People cannot see releases of a private one
  - Safety first, because it runs a downloaded program: only from this repository over HTTPS, and only if its signature or checksum is right. Best done after code signing
  - No connection, or GitHub not answering, must never get in the way. A setting turns the check off
  - Update SECURITY.md, which now says nothing goes online. The loader inside the game stays offline
  - Release pages are needed first: publishing one has not worked from the current setup yet
- [ ] Leave the game's `dumps` and `log` folders out of save backups. They are not saves, they add up, and dumps hold the Steam account number
- [ ] Update the mods for new game builds

## Mod ideas

Each mod gets its own repository, like Big Crew.

- [ ] **Drill Depth 0.1.0:** shows "drilling 0.84 m" while drilling, as the game did before December 10. Built, and right against the game file
  - [ ] See it in the running game: does it show, and where
  - [x] Put it in its own private repository
  - [ ] Alternate, for later: bring back the look of the old black DRILL panel at the bottom left. The loader has to learn to draw on screen first, which other mods could use too
- [ ] **More Dynamite 0.1.0:** 12 loaded charges at once instead of 3, or any number from 3 to 99. Built, and right against the game file
  - The limit is per player. Everyone needs the mod, because each game refuses the others' charges over its own limit. Players may use different numbers
  - [ ] Try it in the running game: alone with 6 and 12, then in co-op, and see how a big blast runs
  - [ ] Put it in its own private repository
- [ ] **Rescue crane:** lift, carry and right stuck machines
  - The game loads vehicle mods itself, and joining a session downloads the host's. This needs no Mod Loader
  - The parts exist in the game's mod format: hinges, sliders, rams, a winch with a remote, tow rings. Moving parts are described in text files and scripts, not hand animated
  - Start from the developers' example mods zip (the MODS page in the game, or their Discord). Its pickup truck has the winch, its excavator the turning cab and arm
  - Find out first: can the winch line lift a hanging machine safely, or only pull one along the ground
  - Try the Workshop's recovery vehicles before building, to see what is missing
- [ ] **Bigger dump trucks**
  - Same mod format, and simpler than the crane: the example mods include the game's own articulated hauler
  - Maz Haulers 2.0 on the Workshop already has six trucks. Try it before building, and make what it lacks, such as a rigid quarry truck
  - Find out first: how much loose dirt a bed can carry before the game slows down, above all in co-op
- [ ] **Paver:** lay asphalt over gravel and dirt roads
  - The game already has asphalt as a ground material and a roller. The machine is an ordinary vehicle mod
  - The hard part is laying the asphalt: nothing found so far lets a plain vehicle mod add ground, so it needs a Mod Loader mod too
  - The new ground has to match for every player and survive saving. Expect everyone in the session to need it
  - First step: find the game's own call that places ground, and lay one test strip by hand, before any 3D work
  - Others have done it (PAVER 6908, CZ 580 on Nexus), but for a different loader. Ours and theirs both use `version.dll`, so only one can be installed
- Rules for vehicle mods: our own models, no real brand names or logos, and no parts from other people's mods unless their licence allows it
