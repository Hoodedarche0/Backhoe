// Starting point for a new mod. Copy this folder, rename the folder and this file to
// your mod's name, and change kMod to match. Folders starting with _ are not built.
#include "../../sdk/mod_loader.h"

static const char kMod[] = "my-mod";

MOD_LOADER_EXPORT int ModLoaderInit(const ModLoaderApi* api) {
    api->Log(kMod, "Hello from my mod.");
    return 1;
}
