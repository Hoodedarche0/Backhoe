// A tiny stand-in for the game, used to test the loader on real Windows.
// It imports version.dll like the game does, then waits for the test mod to change its limit.
// Exit code: the limit it sees (4 = no mod), 60 if the taken-over call is wrong, 99 if version.dll did not answer.
extern "C" {
__declspec(dllimport) void Sleep(unsigned long);
__declspec(dllimport) void ExitProcess(unsigned int);
__declspec(dllimport) unsigned long GetFileVersionInfoSizeA(const char*, unsigned long*);
__declspec(dllimport) unsigned int GetSystemDirectoryA(char*, unsigned int);
}
extern const char kIds[];
const char kIds[] = "\0" "0123456789ab\0" "9.9.9\0";
int Limit();
// mov eax, 4 ; ret ; then bytes the test mod looks for
asm(".text\n.globl \"?Limit@@YAHXZ\"\n\"?Limit@@YAHXZ\":\n .byte 0xb8,4,0,0,0,0xc3\n .ascii \"MODLOADERTEST\"\n");

// A call for the test mod to take over: Outer calls Inner, which returns 100.
int Outer();
asm(".intel_syntax noprefix\n.text\n .ascii \"MODLOADERHOOK\"\n\"?Outer@@YAHXZ\":\n sub rsp, 40\n call inner_100\n add rsp, 40\n ret\n"
    "inner_100:\n mov eax, 100\n ret\n.att_syntax\n.globl \"?Outer@@YAHXZ\"\n");

extern "C" void Main() {
    char path[300];
    unsigned int n = GetSystemDirectoryA(path, 260);
    const char* tail = "\\kernel32.dll";
    while ((path[n++] = *tail++)) {}
    unsigned long unused;
    if (!GetFileVersionInfoSizeA(path, &unused) || *(volatile const char*)&kIds[1] != '0') ExitProcess(99);
    for (int i = 0; i < 100 && Limit() == 4; ++i) Sleep(50);
    // With the test mod, Outer must give 142: the original 100, plus 42 from the mod.
    const int limit = Limit(), outer = Outer();
    ExitProcess(outer == (limit == 4 ? 100 : 142) ? (unsigned int)limit : 60u);
}
