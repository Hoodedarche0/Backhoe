// Asks for the other loader's interface the way its own mods do.
#include <windows.h>
#include <stdio.h>
#include "modloader.h"
// The start of Backhoe's own table (sdk/mod_loader.h), which cannot be included beside theirs.
struct BackhoeApi { unsigned abi; const char* build_id; unsigned char* game; void (*Log)(const char*, const char*); };
extern "C" __declspec(dllexport) int ModLoaderInit(const BackhoeApi* api) {
    const MLApi* ml = MLBind();
    char s[200];
    if (!ml) { api->Log("bridge-test", "no interface"); return 0; }
    snprintf(s, sizeof s, "interface %d, loader %s, game %s", ml->version, ml->loader_version, ml->version >= 3 ? ml->game_id : "?");
    api->Log("bridge-test", s);
    ml->Log("bridge-test", "hello from a mod on the other side");
    return 1;
}
