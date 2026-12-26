// The few Windows declarations the loader needs. With Visual Studio the real header
// is used. The clang build has no Windows SDK, so it uses these.
#pragma once
#if defined(_MSC_VER) && !defined(__clang__)
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#else
#include <stdint.h>
typedef void* HANDLE; typedef void* HMODULE; typedef void* HINSTANCE; typedef void* LPVOID;
typedef unsigned long DWORD; typedef int BOOL; typedef unsigned int UINT; typedef wchar_t WCHAR;
typedef uint64_t SIZE_T; typedef uint64_t ULONG_PTR;
typedef int64_t (*FARPROC)();
#define WINAPI
#define TRUE 1
#define FALSE 0
#define MAX_PATH 260
#define DLL_PROCESS_ATTACH 1
#define DLL_PROCESS_DETACH 0
#define PAGE_EXECUTE_READWRITE 0x40
#define PAGE_READWRITE 4
#define PAGE_EXECUTE_READ 0x20
#define MEM_COMMIT 0x1000
#define MEM_RESERVE 0x2000
#define INVALID_HANDLE_VALUE ((HANDLE)(intptr_t)-1)
#define GENERIC_READ 0x80000000UL
#define GENERIC_WRITE 0x40000000UL
#define FILE_BEGIN 0
#define CREATE_NEW 1
#define OPEN_ALWAYS 4
#define FILE_SHARE_READ 1
#define CREATE_ALWAYS 2
#define FILE_ATTRIBUTE_NORMAL 0x80
#define FILE_ATTRIBUTE_DIRECTORY 0x10
#define INVALID_FILE_ATTRIBUTES ((DWORD)-1)
#define LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR 0x100
#define LOAD_LIBRARY_SEARCH_SYSTEM32 0x800
#define SEM_FAILCRITICALERRORS 1
struct FILETIME { DWORD lo, hi; };
struct WIN32_FIND_DATAW {
    DWORD dwFileAttributes; FILETIME a, b, c; DWORD sizeHigh, sizeLow, r0, r1;
    WCHAR cFileName[MAX_PATH]; WCHAR cAlternateFileName[14];
};
extern "C" {
__declspec(dllimport) HMODULE GetModuleHandleW(const WCHAR*);
__declspec(dllimport) DWORD GetModuleFileNameW(HMODULE, WCHAR*, DWORD);
__declspec(dllimport) UINT GetSystemDirectoryW(WCHAR*, UINT);
__declspec(dllimport) HMODULE LoadLibraryExW(const WCHAR*, HANDLE, DWORD);
__declspec(dllimport) void Sleep(DWORD);
__declspec(dllimport) BOOL SetThreadErrorMode(DWORD, DWORD*);
__declspec(dllimport) FARPROC GetProcAddress(HMODULE, const char*);
__declspec(dllimport) BOOL DisableThreadLibraryCalls(HMODULE);
__declspec(dllimport) HANDLE CreateThread(void*, SIZE_T, DWORD (*)(LPVOID), LPVOID, DWORD, DWORD*);
__declspec(dllimport) BOOL CloseHandle(HANDLE);
__declspec(dllimport) DWORD GetLastError();
__declspec(dllimport) HANDLE CreateFileW(const WCHAR*, DWORD, DWORD, void*, DWORD, DWORD, HANDLE);
__declspec(dllimport) BOOL WriteFile(HANDLE, const void*, DWORD, DWORD*, void*);
__declspec(dllimport) BOOL ReadFile(HANDLE, void*, DWORD, DWORD*, void*);
__declspec(dllimport) DWORD SetFilePointer(HANDLE, long, long*, DWORD);
__declspec(dllimport) BOOL DeleteFileW(const WCHAR*);
__declspec(dllimport) DWORD GetFileAttributesW(const WCHAR*);
__declspec(dllimport) HANDLE FindFirstFileW(const WCHAR*, WIN32_FIND_DATAW*);
__declspec(dllimport) BOOL FindNextFileW(HANDLE, WIN32_FIND_DATAW*);
__declspec(dllimport) BOOL FindClose(HANDLE);
__declspec(dllimport) UINT GetPrivateProfileIntW(const WCHAR*, const WCHAR*, int, const WCHAR*);
__declspec(dllimport) DWORD GetPrivateProfileStringW(const WCHAR*, const WCHAR*, const WCHAR*, WCHAR*, DWORD, const WCHAR*);
__declspec(dllimport) void* VirtualAlloc(void*, SIZE_T, DWORD, DWORD);
__declspec(dllimport) BOOL VirtualProtect(void*, SIZE_T, DWORD, DWORD*);
__declspec(dllimport) BOOL FlushInstructionCache(HANDLE, const void*, SIZE_T);
__declspec(dllimport) HANDLE GetCurrentProcess();
__declspec(dllimport) int lstrcmpiW(const WCHAR*, const WCHAR*);
}
#endif
