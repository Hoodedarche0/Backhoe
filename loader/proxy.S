# Each export jumps to the real function in System32's version.dll. Order matches loader.cpp.
.intel_syntax noprefix
.text
.globl proxy_GetFileVersionInfoA
proxy_GetFileVersionInfoA:
    jmp qword ptr [rip + g_real + 0]
.globl proxy_GetFileVersionInfoByHandle
proxy_GetFileVersionInfoByHandle:
    jmp qword ptr [rip + g_real + 8]
.globl proxy_GetFileVersionInfoExA
proxy_GetFileVersionInfoExA:
    jmp qword ptr [rip + g_real + 16]
.globl proxy_GetFileVersionInfoExW
proxy_GetFileVersionInfoExW:
    jmp qword ptr [rip + g_real + 24]
.globl proxy_GetFileVersionInfoSizeA
proxy_GetFileVersionInfoSizeA:
    jmp qword ptr [rip + g_real + 32]
.globl proxy_GetFileVersionInfoSizeExA
proxy_GetFileVersionInfoSizeExA:
    jmp qword ptr [rip + g_real + 40]
.globl proxy_GetFileVersionInfoSizeExW
proxy_GetFileVersionInfoSizeExW:
    jmp qword ptr [rip + g_real + 48]
.globl proxy_GetFileVersionInfoSizeW
proxy_GetFileVersionInfoSizeW:
    jmp qword ptr [rip + g_real + 56]
.globl proxy_GetFileVersionInfoW
proxy_GetFileVersionInfoW:
    jmp qword ptr [rip + g_real + 64]
.globl proxy_VerFindFileA
proxy_VerFindFileA:
    jmp qword ptr [rip + g_real + 72]
.globl proxy_VerFindFileW
proxy_VerFindFileW:
    jmp qword ptr [rip + g_real + 80]
.globl proxy_VerInstallFileA
proxy_VerInstallFileA:
    jmp qword ptr [rip + g_real + 88]
.globl proxy_VerInstallFileW
proxy_VerInstallFileW:
    jmp qword ptr [rip + g_real + 96]
.globl proxy_VerLanguageNameA
proxy_VerLanguageNameA:
    jmp qword ptr [rip + g_real + 104]
.globl proxy_VerLanguageNameW
proxy_VerLanguageNameW:
    jmp qword ptr [rip + g_real + 112]
.globl proxy_VerQueryValueA
proxy_VerQueryValueA:
    jmp qword ptr [rip + g_real + 120]
.globl proxy_VerQueryValueW
proxy_VerQueryValueW:
    jmp qword ptr [rip + g_real + 128]
