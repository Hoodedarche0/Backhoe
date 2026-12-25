// Changes the stand-in game's limit from 4 to the number in config.ini. Only used by the tests.
#include "mod_loader.h"
static const char kMod[] = "test-mod";
static const char kMark[] = "MODLOADERTEST";

MOD_LOADER_EXPORT int ModLoaderInit(const ModLoaderApi* api) {
    if (!ModLoaderSame(api->build_id, "0123456789ab")) { api->Log(kMod, "wrong build id"); return 0; }
    const uint8_t limit = (uint8_t)api->ConfigInt(kMod, "limit", 0, 0, 8);
    for (uint32_t at = 0x1000; at < 0x1f00; ++at) {
        uint32_t k = 0;
        while (k < 13 && api->game[at + k] == (uint8_t)kMark[k]) ++k;
        if (k < 13) continue;
        const ModLoaderPatch wrong = { at - 6, 5, { 0xb8, 9, 0, 0, 0 }, { 0xb8, 1, 0, 0, 0 } };
        if (api->Patch(kMod, &wrong, 1)) return 0;   // must be refused: the game holds a 4, not a 9
        const ModLoaderPatch right = { at - 6, 5, { 0xb8, 4, 0, 0, 0 }, { 0xb8, limit, 0, 0, 0 } };
        return api->Patch(kMod, &right, 1);
    }
    api->Log(kMod, "marker not found");
    return 0;
}
