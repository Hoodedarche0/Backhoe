# Security

**Found a problem?** Please use the repository's private "Report a vulnerability" option under the Security tab, if it is on, or contact the owner privately.

## What to know

- **Mods run as you.** A mod is a normal program inside the game. It can read your files and use your network connection. The loader does not and cannot sandbox it.
- **Do not run the game as administrator.** The mods folder can be changed by any program running under your account, so an elevated game would give those programs admin rights.
- **The loader inside the game has no network code.** Only the Backhoe app goes online, to look on GitHub for newer versions of itself and of your mods. That can be turned off.
- **The installer is not code signed.** Only use one that came from this repository's own builds.

## How it is protected

- An update runs only if you say yes, and only if the file comes from this repository's releases over HTTPS, matches the SHA-256 GitHub lists, and is this product in the version that was offered.
- Releases are not signed yet, so updates are only as safe as the GitHub account that publishes them. It uses two-factor sign-in.
- The real `version.dll` is loaded from System32 by full path. A mod's own DLLs are looked up only in its folder and System32.
- A mod's zip is checked before it is unpacked: every file name, the sizes, and that it holds a Backhoe mod. It is unpacked to one side and moved into place only when complete. This does not tell you whether a mod is trustworthy.
- A mod update comes only from the GitHub page the mod itself names, after you say yes. It must match the SHA-256 GitHub lists and be that mod in that version. Whoever controls that page controls the mod.
- A crew code is only text about mods. Comparing one never downloads, opens or changes anything. **Get** fetches only the mods made by the maker of Backhoe, whatever the code says.
- Patches are checked byte by byte, limited to the game's code, and applied all together or not at all.
- The installer works for the current user only and never asks for admin rights.
- Build steps are pinned to exact versions, with read-only access except when publishing a release.
