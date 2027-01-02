# To do

## Testing and trust

- [x] First real launch with Dirt Town: loader and Big Crew both start (0.4.0)
- [x] Solo: play a world with the mods on, save and reload
- [x] 24 charges in one blast with the other loader and ROADZILLA on, December 28 2026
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
- [x] 24 charges in one blast in the real game, December 27 2026
- [ ] Six to eight players
- [ ] Safe start with a real crash of the real game. Tested with the stand-in game so far
- [x] Restored a real save with the app, December 25 2026
- [ ] See how Steam Cloud reacts to a restored save
- [x] The repositories stay on the current account. The public name is StressfulGengar
- [ ] **Code signing. Shelved for later** (decided December 25 2026). Versions go out unsigned until then
  - Sign `BackhoeSetup.exe`, the uninstaller, `Backhoe.exe` and `version.dll`, all in the GitHub build
  - SignPath Foundation, free: the only route found that does not show the owner's name. Windows shows "SignPath Foundation". They decide case by case, so ask first whether a mod loader is acceptable, given their rule against tools that get around security
  - Azure Artifact Signing, about 10 USD a month: open to individuals in Canada, but shows the verified legal name. No custom name
  - Certum Open Source, about 49 EUR a year: also shows the legal name, and is hard to use from a GitHub build
  - None of them, EV certificates included, removes the SmartScreen warning on day one. It fades as downloads build up
  - Needed for SignPath:
    - [x] A code signing policy and privacy statement in the README
    - [x] Product name and version inside `version.dll`. The app has them already
    - [ ] Two-factor sign-in on GitHub and SignPath
    - [ ] Signs that the project is known and trusted: their form requires links to downloads, discussions or articles
    - [ ] A name that a web search finds. Backhoe Mod Manager is distinct, but nothing public mentions it yet
    - [ ] Make the app refuse unsigned updates once releases are signed, in `app/Updater.cs`
    - [ ] The owner fills in https://signpath.org/apply. It asks for a first and last name, an email, and agreement to their code of conduct
- [ ] **Keep Microsoft Defender happy.** There is no Defender certificate to buy. What helps:
  - Code signing, above
  - Send each public release to Microsoft for review at https://www.microsoft.com/wdsi/filesubmission, as the software developer. It needs a Microsoft account
  - Every GitHub build is scanned with Defender, so a detection shows up before friends see it

## Done in 0.18.0

- [x] **Get mods:** a list with a search box, read from `mods.json` in this repository, so a mod can be listed without a new Backhoe. Ours are added with one click. Others open their own page: only their authors hand out their files
- [x] **Discover:** grow Get mods into a place where anyone's mod can be listed (asked for on December 28 2026)
  - Each mod shows its maker, what it does, tags and how often it was downloaded, with a search box and an install or on/off button
  - A mod maker asks for a place with a form on this GitHub page. Nothing is listed until it was looked at
  - Files stay with their maker. One click installs only from a maker's own GitHub release, and only the exact file that was looked at (its SHA-256 is in the list). Others open their page
  - The sidebar look (Discover, Library, Settings) comes with 0.20.0
- [x] **Steam mods on the Mods tab:** a second sheet with the mods the game looks after by itself, from the Workshop and its own mods folder, with their state in the game. To look at only (asked for on December 28 2026)
- [x] **Say why a zip will not work**, before it is added, and why the game refused a machine (asked for on December 28 2026)
- [x] The Health check points out two F10 menus, and picks one with a click

## Done in 0.17.0

- [x] Runs mods made for veilednet's Dirt Town Mod Loader, by starting it, unchanged, as a part of Backhoe. ROADZILLA, F10 and our three mods ran together in the real game on December 27 2026
  - A new version of it means: test it, then change the version and both checksums in `app/Guest.cs`
- [x] Settings for its F10 menu and extended Luau, and a warning when a mod needs that
- [x] Puts machines for the game's own MODS page where they belong
- [x] Says so when a machine is switched off in the game, or a mod was unzipped by hand

## Done in 0.16.0

- [x] One click puts the loader back when it is missing or another one took its place, and Play warns first
- [x] **Refresh** on the Mods and Saves tabs, which says what changed

## Done in 0.15.0

- [x] New name: Backhoe Mod Manager. That is how it is presented from now on. The loader is one part of it
  - The installer's hidden product name stays "Backhoe Mod Loader" for good: versions up to 0.14.0 refuse to update from anything else. SignPath wants one product name in every file, so settle this before signing
- [x] Play backs up the saves first, if they changed, and keeps the newest 10
- [x] Remove a mod from the app
- [x] What is new, before updating
- [x] A warning on Play when the game was updated and the mods were not

## Done in 0.19.0

- [x] **Missing mods:** some mods need another one, such as Concrete and Asphalt, which needs Hand Tools. Say which one is missing or off
- [x] **Settings for the other loader's mods,** in the same Settings window
- [x] **Newer other loader:** 4.1.9 instead of 4.1.7
- [x] **Clash warnings:** say when two mods are known not to work together
- [x] **Turn all mods on or off**
- [x] **Report a problem:** one button that makes a zip with the loader log, the mod list and the game version. No names and no Steam IDs

## 0.20.0: how it looks

- [ ] A pass over the colours, the theme and the layout of the whole app (asked for on December 28 2026)
  - **The dirt theme stays.** It is key to the game. This pass makes it better, it does not replace it

## 0.21.0

- [ ] **Our own F10 machine menu**, as a separate mod. veilednet (Dirt Town Mod Loader) and Strxggle (Vehicle Spawn Menu) both gave full permission to use their mods and data, on December 28 2026, and ask for credit
  - Name both in the mod's list entry, its README, its licence notes and its release notes
  - Public game version only at first. Stays off when the other loader's F10 menu is on
- [ ] **Share the other loader's mods too:** name them in the crew code, with a link to each page. Never the files
- [ ] **Play with a preset:** pick one beside the Play button
- [ ] **Name your backups**
- [ ] **Go back a version:** keep the last copy of each mod, in case an update misbehaves
- [ ] Say which mods do nothing with friends, and warn when sharing mods with a crew
- [ ] List Hand Tools, Concrete and Asphalt, Extended Toolbelt, Burn Piles and Rock Shotgun in Discover

## After that

- [ ] Notice a crew code on the clipboard, and open Share my mods with it filled in
- [ ] Warn before playing without Big Crew if a save had more than four players. Find out first whether the save says so
- [ ] Show each mod's logo and one line about it in the list
- [ ] Offer to tidy up older automatic backups, after asking
- [ ] Real screenshots on the GitHub page, with real mods
- [ ] An in-game menu, to change settings without restarting. The biggest one: it has to draw inside the game, and each mod must be able to change while it runs
- [ ] Steam Deck and Linux, only if someone needs it
- [ ] Code signing, see above

## Done in 0.14.0

- [x] Safe start: turn off a mod that crashes the game while loading, and start without mods after two early crashes in a row
  - The game's own "crash: abort" ends like a normal exit, so it is not counted
- [x] Presets
- [x] Crew codes: settings by name, and a button to use a friend's

## Done in 0.13.0

- [x] Change a mod's settings in the app

## Done in 0.12.0

- [x] Mods can be updated from the app
- [x] A list of your mods to share, with names, versions and links
- [x] Get missing or older mods from a friend's crew code, for our own mods only
- [x] Mods for other loaders are recognised and left out

## Done in 0.11.0

- [x] A Play button that starts the game through Steam. Confirmed on a real PC, December 25 2026

## Done in 0.10.0

- [x] Add a mod from its zip, with a button or by dropping it on the window
- [x] Crew code, to compare mods with friends
- [x] Health check, with fixes for some problems

## Done in 0.9.1, the first public version

- [x] The app looks for a newer version when it opens, and installs it only if the person says yes. Can be turned off
  - It checks the address, the checksum and the version, and any signature. Unsigned files are accepted for now
  - After each release, a build machine updates an old version from GitHub to prove it works
- [x] Debug dumps and logs are left out of save backups
- [x] New name: Backhoe, in full Backhoe Mod Loader. Installs over the old one. `mod-loader.log` and what mods see keep their names, so existing mods work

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

- [ ] Ideas from looking at Dirt Town Universal Mod Loader (smallloopworks, Nexus 77), the closest to Backhoe. Ideas only: it has no open source licence, and its page asks for permission. In this order
  - Starting another loader's `version.dll` beside ours is risky, so not planned
  - Learn from its comments: an unknown game build and antivirus alarms are what people hit most. Both belong in the health check and the README
- [ ] Put `page` in Drill Depth's `mod.ini` with its next version
- [ ] Update the mods for new game builds

## Mod ideas

Each mod gets its own repository, like Big Crew.

**When the game allows 8 players by itself.** Expected soon, not announced where we could check it.

- [ ] First, on the new build: compare every address of all three mods, and test them. Until then they turn themselves off
- [ ] Big Crew has no job left at 8. Look at going past it, up to 16
  - In build `8bc760ee0dcf`, 8 is built in: 8 player bodies per site, per-player data in groups of 8, and player numbers checked against 7 in the links, map marks, machine requests and list clean-up
  - Find out whether the update made room for more than 8. If not, every fixed group of 8 has to be found and made bigger, in what is sent, saved and shown. A missed one can damage a save
  - Try 9 before 16, on a copied save. Watch the host's upload, which already reached 1.1 MB/s as a fifth player joined
- [ ] Check what saves made with Big Crew do in the new version
- [x] Read staging5 build `d92831bb5c11` (December 26 2026, Steam 27700264). Read only, nothing tried in the game
  - **It still allows 4 players**, and still makes 8 player bodies (`0xe7cab4`). All three mods can be ported. Every address moved, and will again in the release
  - Big Crew: host check `0xb68a7e`, its messages `0xb6d0ad` and `0xb6d0c3`; guest check `0xb63091`, its message `0xb6375d`; player list warning `0xb67ac0`, its message `0xb67ac8`
  - More Dynamite: settings call `0x6f648e` to `0x746a50`; check on a loaded charge `0xcb72ed`, reading site+`0xe100` into r10d, not r9d
  - Drill Depth: caption call `0x11610c5` to `0xdb7010`; tool at site+`0x820`, deepest at site+`0xe0e8`. The drill's state is behind a pointer now, at site+`0xae0`: phase at +`0x20`. Find where it keeps the progress
  - This player's number is at site+`0x11b14`
  - [x] More Dynamite 0.1.3 and Drill Depth 0.1.2 work with it. The drill's progress is at +`0x2c4` in that record
  - [ ] Big Crew 0.1.4 is ready and tested against both versions, but not published yet
  - [ ] Try all three in a running staging5 game
  - `big-crew/tools/find_checks.py` finds none of the three checks there. Teach it the new shapes

**Next mod ideas**, after checking what others have made and what the developers plan (snow next, then forestry, roads, mining, racing and mud)

- [ ] Blast timing: a set delay between charges, in More Dynamite
- [ ] Shift report: tonnes, earnings and trip times, shown in Backhoe after playing
- [ ] Contract board: new jobs in the game's own job format
- [ ] Crew bonus for more than 4 players. It stops at 2x now. The update may change this, so wait for it
- [ ] Crew ping: a marker everyone sees. Wait for the update too

- [x] **Big Crew 0.1.2:** public since December 25 2026

- [x] **Drill Depth 0.1.1:** shows "drilling 0.84 m" while drilling, as the game did before December 10. Built, and right against the game file
  - [x] Seen in the running game, December 25 2026. It shows just above the tool belt
  - [x] Public since December 25 2026
- [ ] **More Dynamite 0.1.1:** 12 loaded charges at once instead of 3, or any number from 3 to 99. Built, and right against the game file
  - The limit is per player. Everyone needs the mod, because each game refuses the others' charges over its own limit. Players may use different numbers
  - [x] 6 charges alone, December 25 2026: all went off within a third of a second, the slowest game step took 7.1 of the 16.7 ms allowed, no errors
  - [x] 12 charges alone, December 25 2026: all went off within 0.6 seconds, a 13th was refused, the slowest game step took 8.5 of the 16.7 ms allowed, no errors
  - [ ] In co-op, with several people's charges
  - [x] Public since December 25 2026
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
