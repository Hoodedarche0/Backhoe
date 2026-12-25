# To do

## Before going public

- [x] First real launch with Dirt Town: loader and Big Crew both start (0.4.0)
- [ ] Play a world with the mods on, then a session with 5 or more players
- [ ] Restore a real save with Save Manager and see how Steam Cloud reacts
- [ ] Move the repositories to an account that is not tied to the owner, if wanted
- [ ] **Code signing**, so Windows stops showing "Unknown publisher"
  - Sign `ModLoaderSetup.exe`, the uninstaller, `DirtTownSaveManager.exe` and `version.dll`, all in the GitHub build
  - SignPath Foundation: free, needs a public open source repository, shows "SignPath Foundation" as the publisher. Check first that they accept a mod loader.
  - Azure Artifact Signing: about 10 USD a month, needs a verified legal name, which appears in the signature
  - Either way the SmartScreen warning fades with downloads over time. It does not stop on day one.

## Done in 0.5.0

- [x] Delete backups from inside Save Manager
- [x] A logo for the app, the installer and the README

## Later

- [ ] Refine the Save Manager window
- [ ] Update the mods for new game builds
