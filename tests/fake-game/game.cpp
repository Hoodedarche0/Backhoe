// A tiny stand-in for the game, used to test the loader on real Windows.
// It imports version.dll like the game does, then waits for the test mod to change its limit.
// Exit code: the limit it sees (4 = no mod), or 99 if version.dll did not answer.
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

extern "C" void Main() {
    char path[300];
    unsigned int n = GetSystemDirectoryA(path, 260);
    const char* tail = "\\kernel32.dll";
    while ((path[n++] = *tail++)) {}
    unsigned long unused;
    if (!GetFileVersionInfoSizeA(path, &unused) || *(volatile const char*)&kIds[1] != '0') ExitProcess(99);
    for (int i = 0; i < 100 && Limit() == 4; ++i) Sleep(50);
    ExitProcess((unsigned int)Limit());
}
