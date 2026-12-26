// Changes the stand-in game's limit from 4 to the number in config.ini. Only used by the tests.
#include "mod_loader.h"
static const char kMod[] = "test-mod";
static const char kMark[] = "MODLOADERTEST";

typedef int (*OuterFn)();
static OuterFn g_inner;
static int Inner() { return g_inner() + 42; }

static uint32_t Find(const uint8_t* game, const char* mark) {
    for (uint32_t at = 0x1000; at < 0x1f00; ++at) {
        uint32_t k = 0;
        while (k < 13 && game[at + k] == (uint8_t)mark[k]) ++k;
        if (k == 13) return at;
    }
    return 0;
}

MOD_LOADER_EXPORT int ModLoaderInit(const ModLoaderApi* api) {
    if (!ModLoaderSame(api->build_id, "0123456789ab")) { api->Log(kMod, "wrong build id"); return 0; }
    const uint8_t limit = (uint8_t)api->ConfigInt(kMod, "limit", 0, 0, 8);
    if (api->ConfigInt(kMod, "crash", 0, 0, 1)) *(volatile int*)8 = 1;      // for the safe start tests
    // sub rsp, 40 (4 bytes) ; call Inner
    const uint32_t hook = Find(api->game, "MODLOADERHOOK"), at = Find(api->game, kMark);
    if (!hook || !at || api->abi < 2) { api->Log(kMod, "marker not found"); return 0; }
    const uint32_t call = hook + 13 + 4, target = call + 5 + *(const uint32_t*)(api->game + call + 1);
    void* none = 0;
    if (api->HookCall(kMod, call, target + 1, (void*)&Inner, &none)) return 0;       // must be refused: it calls target
    if (!api->HookCall(kMod, call, target, (void*)&Inner, (void**)&g_inner)) return 0;
    if (api->HookCall(kMod, call, target, (void*)&Inner, &none)) return 0;           // must be refused: already taken

    const ModLoaderPatch wrong = { at - 6, 5, { 0xb8, 9, 0, 0, 0 }, { 0xb8, 1, 0, 0, 0 } };
    if (api->Patch(kMod, &wrong, 1)) return 0;       // must be refused: the game holds a 4, not a 9
    const ModLoaderPatch right = { at - 6, 5, { 0xb8, 4, 0, 0, 0 }, { 0xb8, limit, 0, 0, 0 } };
    return api->Patch(kMod, &right, 1);
}
