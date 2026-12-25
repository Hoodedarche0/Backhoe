# Security

**Found a problem?** Please use the repository's private "Report a vulnerability" option under the Security tab, if it is on, or contact the owner privately.

## What to know

- **Mods run as you.** A mod is a normal program inside the game. It can read your files and use your network connection. The loader does not and cannot sandbox it.
- **Do not run the game as administrator.** The mods folder can be changed by any program running under your account, so an elevated game would give those programs admin rights.
- **The loader has no network code** and never downloads or updates anything.
- **The installer is not code signed.** Only use one that came from this repository's own builds.

## How it is protected

- The real `version.dll` is loaded from System32 by full path. A mod's own DLLs are looked up only in its folder and System32.
- Patches are checked byte by byte, limited to the game's code, and applied all together or not at all.
- The installer works for the current user only and never asks for admin rights.
- Build steps are pinned to exact versions, with read-only access except when publishing a release.
