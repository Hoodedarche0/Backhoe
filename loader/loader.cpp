// The loader part of Backhoe, a mod manager for Dirt Town. Built as version.dll and placed next to dirttown.exe.
//
// Windows loads it because the game imports version.dll. It passes those calls to the
// real one in System32, then loads each mods\<name>\<name>.dll. No game file is changed.
#include "win.h"
#include "patch_core.h"

// ---- the real version.dll -------------------------------------------------
#define VERSION_EXPORTS(X) \
    X(0, GetFileVersionInfoA) X(1, GetFileVersionInfoByHandle) X(2, GetFileVersionInfoExA) \
    X(3, GetFileVersionInfoExW) X(4, GetFileVersionInfoSizeA) X(5, GetFileVersionInfoSizeExA) \
    X(6, GetFileVersionInfoSizeExW) X(7, GetFileVersionInfoSizeW) X(8, GetFileVersionInfoW) \
    X(9, VerFindFileA) X(10, VerFindFileW) X(11, VerInstallFileA) X(12, VerInstallFileW) \
    X(13, VerLanguageNameA) X(14, VerLanguageNameW) X(15, VerQueryValueA) X(16, VerQueryValueW)

extern "C" { FARPROC g_real[17]; }   // used by proxy.S
static const char* const kReal[17] = {
#define X(i, n) #n,
    VERSION_EXPORTS(X)
#undef X
};

// The installer and the app look for this text, so it keeps its name. It tells this loader from another one.
extern "C" __declspec(dllexport) const char ModLoaderVersion[];
extern "C" const char ModLoaderVersion[] = "Backhoe Mod Loader 0.16.10";

// ---- small helpers (the loader uses no C runtime) ---------------------------
static WCHAR g_mods[MAX_PATH + 8];          // "<game>\mods\"
static HANDLE g_log = INVALID_HANDLE_VALUE;
static char g_build[13];
static uint8_t* g_game;
static uint32_t g_code_begin, g_code_end;
static PatchLedger g_ledger;
static volatile long g_patching;             // one mod patches at a time

struct Text {                                // bounded text builder
    char s[512]; uint32_t n;
    Text() : n(0) { s[0] = 0; }
    Text& operator<<(const char* t) { while (t && *t && n < sizeof(s) - 1) s[n++] = *t++; s[n] = 0; return *this; }
    Text& operator<<(const WCHAR* t) {
        while (*t && n < sizeof(s) - 1) { s[n++] = *t < 128 ? (char)*t : '?'; ++t; }
        s[n] = 0; return *this;
    }
    Text& num(uint32_t v, uint32_t base) {
        char b[12]; int k = 0;
        do { b[k++] = "0123456789abcdef"[v % base]; v /= base; } while (v);
        while (k && n < sizeof(s) - 1) s[n++] = b[--k];
        s[n] = 0; return *this;
    }
};

static bool Join(WCHAR* out, uint32_t cap, const WCHAR* a, const WCHAR* b, const WCHAR* c = L"", const WCHAR* d = L"") {
    const WCHAR* parts[4] = { a, b, c, d };
    uint32_t n = 0;
    for (int i = 0; i < 4; ++i)
        for (const WCHAR* p = parts[i]; *p; ++p) { if (n + 1 >= cap) return false; out[n++] = *p; }
    out[n] = 0;
    return true;
}
static bool Widen(WCHAR* out, uint32_t cap, const char* s) {
    uint32_t n = 0;
    for (; *s; ++s) { if (n + 1 >= cap || (unsigned char)*s > 127) return false; out[n++] = (WCHAR)*s; }
    out[n] = 0;
    return true;
}
static void Line(const char* text) {
    if (g_log == INVALID_HANDLE_VALUE) return;
    Text t; t << text << "\r\n";
    DWORD done; WriteFile(g_log, t.s, t.n, &done, 0);
}

// ---- what mods get ----------------------------------------------------------
static void ApiLog(const char* mod, const char* text) { Text t; t << "[" << mod << "] " << text; Line(t.s); }

static bool WriteCode(void*, uint8_t* at, const uint8_t* bytes, uint32_t size) {
    DWORD old, ignored;
    if (!VirtualProtect(at, size, PAGE_EXECUTE_READWRITE, &old)) return false;
    // The game may be running this code. Where the bytes share one aligned 8, swap them in one step.
    volatile uint64_t* word = (volatile uint64_t*)((uintptr_t)at & ~(uintptr_t)7);
    const uint32_t shift = (uint32_t)((uintptr_t)at & 7);
    if (shift + size <= 8) {
        uint64_t v = *word;
        for (uint32_t i = 0; i < size; ++i) ((uint8_t*)&v)[shift + i] = bytes[i];
        *word = v;
    } else {
        for (uint32_t i = 0; i < size; ++i) ((volatile uint8_t*)at)[i] = bytes[i];
    }
    VirtualProtect(at, size, old, &ignored);
    FlushInstructionCache(GetCurrentProcess(), at, size);
    return true;
}

#if defined(_MSC_VER) && !defined(__clang__)
static long Exchange(volatile long* v, long n) { return InterlockedExchange(v, n); }
#else
static long Exchange(volatile long* v, long n) { return __atomic_exchange_n(v, n, __ATOMIC_SEQ_CST); }
#endif

static int ApplyLocked(const char* mod, const ModLoaderPatch* p, uint32_t n) {
    uint32_t at = 0;
    const PatchResult r = ApplyPatches(&g_ledger, g_game, g_code_begin, g_code_end, p, n, WriteCode, 0, &at);
    if (r == PATCH_OK) return 1;
    static const char* const why[] = { "", "invalid patch", "the game's code is different here",
                                       "another mod already changed this place", "the memory could not be written" };
    Text t; t << "patch refused at 0x"; t.num(at, 16) << ": " << why[r] << ". Nothing was changed.";
    ApiLog(mod, t.s);
    return 0;
}

static int ApiPatch(const char* mod, const ModLoaderPatch* p, uint32_t n) {
    while (Exchange(&g_patching, 1)) Sleep(1);
    const int ok = ApplyLocked(mod, p, n);
    Exchange(&g_patching, 0);
    return ok;
}

// A page close enough to the game for its calls to reach, for one small jump to a mod. Each jump
// has its own page, so adding one never touches a page the game may be running from.
static uint8_t* NewStubPage() {
    static uintptr_t step = 1;
    for (; step < 0x7000; ++step) {                                    // 64 KB steps, up to about 1.8 GB below
        const uintptr_t down = step << 16;
        if ((uintptr_t)g_game <= down + 0x10000) break;
        uint8_t* page = (uint8_t*)VirtualAlloc(g_game - down, 4096, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
        if (page) { ++step; return page; }
    }
    return 0;
}

static int ApiHookCall(const char* mod, uint32_t call_rva, uint32_t target_rva, void* function, void** original) {
    if (!function || !original) return 0;
    while (Exchange(&g_patching, 1)) Sleep(1);
    int ok = 0;
    DWORD old;
    ModLoaderPatch p;
    uint8_t* stub = NewStubPage();
    if (stub) WriteStub(stub, function);
    if (!stub || !VirtualProtect(stub, 4096, PAGE_EXECUTE_READ, &old) || !CallPatch(call_rva, target_rva, g_game, stub, &p)) {
        ApiLog(mod, "no memory near the game for this change. Nothing was changed.");
    } else {
        FlushInstructionCache(GetCurrentProcess(), stub, 14);
        *original = g_game + target_rva;       // set first: the game may make this call at once
        ok = ApplyLocked(mod, &p, 1);
    }
    Exchange(&g_patching, 0);
    return ok;
}

static int ApiConfigInt(const char* mod, const char* key, int fallback, int low, int high) {
    WCHAR m[96], k[96], path[MAX_PATH * 2];
    if (!Widen(m, 96, mod) || !Widen(k, 96, key) || !Join(path, MAX_PATH * 2, g_mods, m, L"\\config.ini")) return fallback;
    const int v = (int)GetPrivateProfileIntW(L"settings", k, fallback, path);
    return v < low ? low : v > high ? high : v;
}

static ModLoaderApi g_api = { MOD_LOADER_ABI, g_build, 0, ApiLog, ApiPatch, ApiConfigInt, ApiHookCall };

// ---- safe start ---------------------------------------------------------------
static WCHAR g_start_path[MAX_PATH * 2];
static volatile HANDLE g_start = INVALID_HANDLE_VALUE;     // held open, so that a second copy of the game leaves it alone
static StartRecord g_record;
static uint32_t g_loaded;                                   // mods whose code ran

static void WriteRecord(uint16_t phase, const WCHAR* mod, uint32_t crashes) {
    if (g_start == INVALID_HANDLE_VALUE) return;
    for (int i = 0; i < 4; ++i) g_record.mark[i] = (char16_t)"BHS1"[i];
    g_record.crashes = (char16_t)('0' + (crashes > 9 ? 9 : crashes));
    g_record.phase = phase;
    uint32_t i = 0;
    for (; i < 261 && mod[i]; ++i) g_record.mod[i] = (char16_t)mod[i];
    for (; i < 262; ++i) g_record.mod[i] = 0;
    DWORD done;
    SetFilePointer(g_start, 0, 0, FILE_BEGIN);
    WriteFile(g_start, &g_record, sizeof(g_record), &done, 0);
}

static void EndRecord() {
    const HANDLE h = g_start;
    if (h == INVALID_HANDLE_VALUE) return;
    g_start = INVALID_HANDLE_VALUE;
    CloseHandle(h);
    DeleteFileW(g_start_path);
}

static bool TurnOff(const WCHAR* name, const char* why, uint32_t length) {
    WCHAR path[MAX_PATH * 2];
    if (!Join(path, MAX_PATH * 2, g_mods, name, L"\\disabled")) return false;
    const HANDLE off = CreateFileW(path, GENERIC_WRITE, 0, 0, CREATE_NEW, FILE_ATTRIBUTE_NORMAL, 0);
    if (off == INVALID_HANDLE_VALUE) return false;
    DWORD done;
    WriteFile(off, why, length, &done, 0);
    CloseHandle(off);
    return true;
}

static bool Exists(const WCHAR* name, const WCHAR* file) {
    WCHAR path[MAX_PATH * 2];
    return Join(path, MAX_PATH * 2, g_mods, name, file) && GetFileAttributesW(path) != INVALID_FILE_ATTRIBUTES;
}

// Reads what the last start left, and acts on it. True if mods may run.
static bool BeginRecord(uint32_t* crashes) {
    *crashes = 0;
    if (!Join(g_start_path, MAX_PATH * 2, g_mods, L"mod-loader.starting")) return true;
    const HANDLE h = CreateFileW(g_start_path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ, 0, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, 0);
    if (h == INVALID_HANDLE_VALUE) return true;            // another copy is starting, or the folder cannot be written
    g_start = h;
    DWORD size = 0;
    if (!ReadFile(h, &g_record, sizeof(g_record), &size, 0)) size = 0;
    const StartPlan plan = PlanStart(g_record, size);
    if (plan.without) {
        WriteRecord(START_WITHOUT, L"", 0);
        g_start = INVALID_HANDLE_VALUE;                    // stays until someone asks to try again
        CloseHandle(h);
        Line("The game crashed twice in a row while starting with mods, so they are left off.");
        Line("To try them again, open Backhoe and run the health check.");
        return false;
    }
    if (plan.turn_off) {
        WCHAR name[262];
        for (int i = 0; i < 262; ++i) name[i] = (WCHAR)g_record.mod[i];
        static const char why[] = "crashed: the game crashed while this mod was starting, so Backhoe turned it off.\r\n";
        Text t;
        if (TurnOff(name, why, sizeof(why) - 1)) Line((t << name << " was turned off: the game crashed while it was starting.").s);
    }
    if (plan.guest_off) {
        static const char why[] = "crashed: the game crashed while the other loader was starting, so Backhoe turned it off.\r\n";
        if (TurnOff(L".other-loader", why, sizeof(why) - 1)) Line("The other loader was turned off: the game crashed while it was starting.");
    }
    *crashes = plan.crashes;
    return true;
}

// ---- the other loader ---------------------------------------------------------
// veilednet's Dirt Town Mod Loader (MIT licence), unchanged, if the person turned it on in the app.
// Its mods look for these in the version.dll beside the game, so they are passed on. See version.def.
static HMODULE g_guest;
template <class F> static F Guest(const char* name) { return g_guest ? (F)(void*)GetProcAddress(g_guest, name) : 0; }
extern "C" const void* GuestApi(int version) {
    typedef const void* (*Fn)(int);
    Fn f = Guest<Fn>("ModLoaderApi"); return f ? f(version) : 0;
}
extern "C" float GuestNoticeBottom() {
    typedef float (*Fn)();
    Fn f = Guest<Fn>("ModLoaderNoticeBottom"); return f ? f() : 0.0f;
}
extern "C" int GuestMachineDisplay(const char* record, char* out, unsigned n) {
    typedef int (*Fn)(const char*, char*, unsigned);
    Fn f = Guest<Fn>("ModLoaderMachineDisplay"); return f ? f(record, out, n) : 0;
}

// Both loaders look in the same folder. mod.toml belongs to the other one, mod.ini to us.
static bool ForGuest(const WCHAR* name) { return Exists(name, L"\\mod.toml") && !Exists(name, L"\\mod.ini"); }

// Tells the other loader to leave our mods alone. It would count them as its own, and say they are off
// whenever it does not know the version of the game.
static void HideOurs() {
    WCHAR path[MAX_PATH * 2];
    if (!Join(path, MAX_PATH * 2, g_mods, L"*")) return;
    WIN32_FIND_DATAW f;
    HANDLE find = FindFirstFileW(path, &f);
    if (find == INVALID_HANDLE_VALUE) return;
    do {
        if (!(f.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) || f.cFileName[0] == L'.' || f.cFileName[0] == L'_') continue;
        if (!Exists(f.cFileName, L"\\mod.ini") || !Join(path, MAX_PATH * 2, g_mods, f.cFileName, L"\\mod.toml")) continue;
        const HANDLE h = CreateFileW(path, GENERIC_WRITE, 0, 0, CREATE_NEW, FILE_ATTRIBUTE_NORMAL, 0);
        if (h == INVALID_HANDLE_VALUE) continue;            // there already
        static const char text[] = "# Backhoe runs this mod. This keeps the other mod loader from loading it too.\r\nenabled = false\r\n";
        DWORD done;
        WriteFile(h, text, sizeof(text) - 1, &done, 0);
        CloseHandle(h);
    } while (FindNextFileW(find, &f));
    FindClose(find);
}

static void StartGuest(uint32_t crashes) {
    if (!Exists(L".other-loader", L"\\dtml.dll")) return;
    if (Exists(L".other-loader", L"\\disabled")) { Line("The other loader is turned off."); return; }
    WCHAR path[MAX_PATH * 2];
    if (!Join(path, MAX_PATH * 2, g_mods, L".other-loader\\dtml.dll")) return;
    HideOurs();
    WriteRecord(START_GUEST, L"", crashes);
    DWORD mode = 0;
    SetThreadErrorMode(SEM_FAILCRITICALERRORS, &mode);
    g_guest = LoadLibraryExW(path, 0, LOAD_LIBRARY_SEARCH_SYSTEM32);
    SetThreadErrorMode(mode, 0);
    if (g_guest) ++g_loaded;
    Line(g_guest ? "The other loader is started. It keeps its own log, modloader.log." : "The other loader could not be started. Turn it off and on again in Backhoe.");
}

// ---- startup ----------------------------------------------------------------
static bool ReadImage() {
    g_game = (uint8_t*)GetModuleHandleW(0);
    const uint8_t* pe = g_game + *(const int32_t*)(g_game + 0x3c);
    const uint16_t sections = *(const uint16_t*)(pe + 6);
    const uint8_t* sec = pe + 24 + *(const uint16_t*)(pe + 20);
    for (uint16_t i = 0; i < sections; ++i, sec += 40) {
        const uint32_t size = *(const uint32_t*)(sec + 8), rva = *(const uint32_t*)(sec + 12);
        const uint32_t flags = *(const uint32_t*)(sec + 36);
        if ((flags & 0x20000000) && !g_code_end) { g_code_begin = rva; g_code_end = rva + size; }
        if (!g_build[0] && (flags & 0x40000000) && (flags & 0x40) && !(flags & 0x20000000))
            FindBuildId(g_game + rva, size, g_build);
    }
    g_api.game = g_game;
    return g_code_end != 0;
}

static void LoadMod(const WCHAR* name, uint32_t crashes) {
    WCHAR path[MAX_PATH * 2];
    if (!Join(path, MAX_PATH * 2, g_mods, name, L"\\", name) || !Join(path, MAX_PATH * 2, path, L".dll")) return;
    if (GetFileAttributesW(path) == INVALID_FILE_ATTRIBUTES) return;   // not a mod for this loader
    Text t; t << name;
    if (ForGuest(name)) { Line((t << (g_guest ? ": left to the other loader" : ": is for the other loader, which is not on")).s); return; }
    WCHAR ini[MAX_PATH * 2], version[32];
    if (Join(ini, MAX_PATH * 2, g_mods, name, L"\\mod.ini") &&
        GetPrivateProfileStringW(L"mod", L"version", L"", version, 32, ini)) t << " " << version;
    t << ": ";
    WCHAR off[MAX_PATH * 2];
    if (Join(off, MAX_PATH * 2, g_mods, name, L"\\disabled") && GetFileAttributesW(off) != INVALID_FILE_ATTRIBUTES) {
        Line((t << "turned off (disabled file)").s);
        return;
    }
    WriteRecord(START_LOADING, name, crashes);
    // A mod may bring its own DLLs or use Windows ones. The current folder and PATH are never searched.
    // Without this, Windows stops the game with a message box if the file is damaged.
    DWORD mode = 0;
    SetThreadErrorMode(SEM_FAILCRITICALERRORS, &mode);
    HMODULE h = LoadLibraryExW(path, 0, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
    const DWORD error = GetLastError();
    SetThreadErrorMode(mode, 0);
    if (!h) {
        if (error == 193) t << "is damaged or not a 64-bit mod. Download it again.";
        else { t << "could not be loaded, Windows error "; t.num(error, 10); }
        Line(t.s);
        return;
    }
    ++g_loaded;
    typedef int (*InitFn)(const ModLoaderApi*);
    InitFn init = (InitFn)(void*)GetProcAddress(h, "ModLoaderInit");
    if (!init) { Line((t << "is not a mod for this loader (no ModLoaderInit)").s); return; }
    Line((t << (init(&g_api) ? "active" : "loaded but not active, see the lines above")).s);
}

static uint32_t g_crashes;
static bool g_mods_may_run;

// The other loader replaces game files, so it has to be in before the game reads its first one. That
// means inside DllMain, so this part uses nothing but kernel32.
static void Prepare() {
    WCHAR path[MAX_PATH * 2];
    if (Join(path, MAX_PATH * 2, g_mods, L"mod-loader.log"))
        g_log = CreateFileW(path, GENERIC_WRITE, FILE_SHARE_READ, 0, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, 0);
    Text title; Line((title << "Backhoe Mod Manager " << ModLoaderVersion + sizeof("Backhoe Mod Loader ") - 1).s);
    if (!ReadImage()) { Line("The game's code section was not found. No mods loaded."); return; }
    Text t; Line((t << "Game build: " << (g_build[0] ? g_build : "not recognised")).s);

    g_mods_may_run = BeginRecord(&g_crashes);
    if (g_mods_may_run) StartGuest(g_crashes);
}

static DWORD WINAPI Start(LPVOID) {
    if (!g_mods_may_run) return 0;
    WCHAR path[MAX_PATH * 2];
    const uint32_t crashes = g_crashes;
    if (!Join(path, MAX_PATH * 2, g_mods, L"*")) return 0;
    WIN32_FIND_DATAW f;
    HANDLE find = FindFirstFileW(path, &f);
    if (find == INVALID_HANDLE_VALUE) { EndRecord(); return 0; }
    do {
        if ((f.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) && f.cFileName[0] != L'.' && f.cFileName[0] != L'_')
            LoadMod(f.cFileName, crashes);
    } while (FindNextFileW(find, &f));
    FindClose(find);
    Line("Done.");
    if (g_loaded) {
        WriteRecord(START_WATCHING, L"", crashes);
        Sleep(30000);                                      // long enough to reach the menu
    }
    EndRecord();
    return 0;
}

extern "C" BOOL WINAPI DllMain(HINSTANCE self, DWORD why, LPVOID) {
    // Windows calls this when the game closes, but not when it crashes.
    if (why == DLL_PROCESS_DETACH) { EndRecord(); return TRUE; }
    if (why != DLL_PROCESS_ATTACH) return TRUE;
    DisableThreadLibraryCalls((HMODULE)self);

    WCHAR path[MAX_PATH * 2];
    const UINT n = GetSystemDirectoryW(path, MAX_PATH);
    if (!n || n >= MAX_PATH || !Join(path, MAX_PATH * 2, path, L"\\version.dll")) return FALSE;
    HMODULE real = LoadLibraryExW(path, 0, LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!real) return FALSE;
    for (int i = 0; i < 17; ++i) g_real[i] = GetProcAddress(real, kReal[i]);

    // Only act inside the game itself, never in a helper started from the same folder.
    const DWORD len = GetModuleFileNameW(0, path, MAX_PATH);
    if (!len || len >= MAX_PATH) return TRUE;
    DWORD cut = len;
    while (cut && path[cut - 1] != L'\\') --cut;
    if (lstrcmpiW(path + cut, L"dirttown.exe")) return TRUE;
    path[cut] = 0;
    if (!Join(g_mods, MAX_PATH + 8, path, L"mods\\")) return TRUE;

    Prepare();
    // Mods load on a separate thread: loading DLLs inside DllMain can deadlock.
    HANDLE th = CreateThread(0, 0, Start, 0, 0, 0);
    if (th) CloseHandle(th);
    return TRUE;
}
