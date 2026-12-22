/* Loads DMC3 Crimson next to the untouched game. This DLL stands in for xinput9_1_0.dll and passes every controller
 * call on. In dmc3.exe it waits until Steam's own startup check has finished and the game's real code starts, checks
 * that the code is the version Crimson was made for, and then loads Crimson.dll. No game file is changed. */
#include "mod.h"
#include <stdio.h>
#include <stdarg.h>
#include <string.h>
#include <share.h>
#include <intrin.h>
uint8_t *g_base; wchar_t g_dir[MAX_PATH], g_ini[MAX_PATH]; int g_test;
static FILE *g_log; static HMODULE g_real; static CRITICAL_SECTION g_cs;

void logf_(const char *fmt, ...) {
    va_list a;
    if (!g_log) return;
    EnterCriticalSection(&g_cs);
    va_start(a, fmt);
    fprintf(g_log, "[%8lu] ", GetTickCount()); vfprintf(g_log, fmt, a); fputc('\n', g_log); fflush(g_log);
    va_end(a);
    LeaveCriticalSection(&g_cs);
}

int hook_iat(const char *fn, void *repl, void **orig) {
    IMAGE_NT_HEADERS *nt = (void *)(g_base + ((IMAGE_DOS_HEADER *)g_base)->e_lfanew);
    IMAGE_IMPORT_DESCRIPTOR *d = (void *)(g_base + nt->OptionalHeader.DataDirectory[1].VirtualAddress);
    DWORD o;
    for (; d->Name; d++) {
        uint64_t *n = (void *)(g_base + (d->OriginalFirstThunk ? d->OriginalFirstThunk : d->FirstThunk));
        void **f = (void *)(g_base + d->FirstThunk);
        for (; *n; n++, f++)
            if (!(*n >> 63) && !strcmp((char *)g_base + *n + 2, fn)) {
                if (!VirtualProtect(f, 8, PAGE_READWRITE, &o)) return 0;
                if (orig) *orig = *f;
                *f = repl;
                VirtualProtect(f, 8, o, &o);
                return 1;
            }
    }
    return 0;
}

/* A few places Crimson relies on. If any differs, this is another build of the game and nothing is loaded. */
static const struct { uint32_t rva; uint8_t n, b[8]; } CHECK[] = {
    {0x1E0BB2, 8, {0xF3,0x0F,0x58,0x89,0xB8,0x3E,0,0}}, {0x215DEB, 6, {0x0F,0x86,0x95,1,0,0}},
    {0x1FC5D5, 5, {0xE8,0xD6,0x13,0x13,0}},             {0x1FA50D, 8, {0x66,0x41,0x89,0x88,0xC0,0,0,0}},
    {0x20BCF8, 7, {0xC6,0x83,0x10,0x3E,0,0,1}},         {0x27E850, 7, {0x66,0x89,0x86,0x3C,0x69,0,0}},
};
static void load_crimson(void) {
    wchar_t p[MAX_PATH]; int i;
    for (i = 0; i < (int)(sizeof CHECK / sizeof *CHECK); i++)
        if (memcmp(g_base + CHECK[i].rva, CHECK[i].b, CHECK[i].n)) {
            LOG("this version of dmc3.exe isn't supported (%x differs), playing without the mod", CHECK[i].rva); return; }
    LOG("game version ok");
    if (!GetPrivateProfileIntW(L"coop", L"enabled", 1, g_ini)) { LOG("turned off in dmc3coop.ini"); return; }
    if (GetModuleHandleW(L"Crimson.dll")) { LOG("Crimson is already loaded"); return; }
    swprintf_s(p, MAX_PATH, L"%s\\Crimson.dll", g_dir);
    LOG(LoadLibraryW(p) ? "Crimson loaded" : "could not load Crimson.dll, error %lu", GetLastError());
}

/* The first few things the game's own startup code calls, all before its constructors run. Whichever comes first loads
 * Crimson. Calls from Steam's wrapper are ignored: they don't return into the game's code section. */
static void started(uint8_t *ret, const char *by) {
    static LONG once; IMAGE_NT_HEADERS *nt = (void *)(g_base + ((IMAGE_DOS_HEADER *)g_base)->e_lfanew); IMAGE_SECTION_HEADER *s = IMAGE_FIRST_SECTION(nt);
    if (ret < g_base + s->VirtualAddress || ret >= g_base + s->VirtualAddress + s->Misc.VirtualSize || InterlockedExchange(&once, 1)) return;
    LOG("game code started (%s)", by); load_crimson();
}
static void (WINAPI *o_time)(LPFILETIME); static void (WINAPI *o_slist)(PSLIST_HEADER); static int (__cdecl *o_fmode)(int);
static void WINAPI h_time(LPFILETIME t) { started(_ReturnAddress(), "time"); o_time(t); }
static void WINAPI h_slist(PSLIST_HEADER h) { started(_ReturnAddress(), "list"); o_slist(h); }
static int __cdecl h_fmode(int m) { started(_ReturnAddress(), "fmode"); return o_fmode(m); }

static FARPROC real(const char *n) {
    if (!g_real) { wchar_t p[MAX_PATH]; GetSystemDirectoryW(p, MAX_PATH); wcscat_s(p, MAX_PATH, L"\\xinput9_1_0.dll"); g_real = LoadLibraryW(p); }
    return g_real ? GetProcAddress(g_real, n) : NULL;
}
DWORD WINAPI Proxy_XInputGetState(DWORD i, XState *s) {
    static DWORD (WINAPI *f)(DWORD, XState *);
    if (g_test) return test_pad(i, s);
    if (!f) f = (void *)real("XInputGetState");
    return f ? f(i, s) : ERROR_DEVICE_NOT_CONNECTED;
}
DWORD WINAPI Proxy_XInputSetState(DWORD i, void *v) {
    static DWORD (WINAPI *f)(DWORD, void *);
    if (g_test) return 0;
    if (!f) f = (void *)real("XInputSetState");
    return f ? f(i, v) : ERROR_DEVICE_NOT_CONNECTED;
}
DWORD WINAPI Proxy_XInputGetCapabilities(DWORD i, DWORD fl, void *c) {
    static DWORD (WINAPI *f)(DWORD, DWORD, void *);
    if (g_test) { XState t; if (c) memset(c, 0, 20); return test_pad(i, &t); }
    if (!f) f = (void *)real("XInputGetCapabilities");
    return f ? f(i, fl, c) : ERROR_DEVICE_NOT_CONNECTED;
}
DWORD WINAPI Proxy_XInputGetDSoundAudioDeviceGuids(DWORD i, GUID *a, GUID *b) {
    static DWORD (WINAPI *f)(DWORD, GUID *, GUID *);
    if (!f) f = (void *)real("XInputGetDSoundAudioDeviceGuids");
    return f ? f(i, a, b) : ERROR_DEVICE_NOT_CONNECTED;
}

BOOL WINAPI DllMain(HINSTANCE h, DWORD why, LPVOID x) {
    (void)x;
    if (why == DLL_PROCESS_ATTACH) {
        wchar_t p[MAX_PATH], *s;
        DisableThreadLibraryCalls(h); InitializeCriticalSection(&g_cs);
        g_base = (uint8_t *)GetModuleHandleW(NULL);
        if (g_base != (uint8_t *)GetModuleHandleW(L"dmc3.exe")) return TRUE; /* DMC1, DMC2, launcher: controllers only */
        GetModuleFileNameW(h, g_dir, MAX_PATH); s = wcsrchr(g_dir, L'\\'); if (s) *s = 0;
        swprintf_s(g_ini, MAX_PATH, L"%s\\dmc3coop.ini", g_dir);
        swprintf_s(p, MAX_PATH, L"%s\\dmc3coop.log", g_dir); g_log = _wfsopen(p, L"w", _SH_DENYWR);
        LOG("dmc3coop loaded");
        g_test = GetPrivateProfileIntW(L"test", L"background", 0, g_ini);
        if (g_test) test_init();
        if (!(hook_iat("GetSystemTimeAsFileTime", h_time, (void **)&o_time) | hook_iat("_set_fmode", h_fmode, (void **)&o_fmode) | hook_iat("InitializeSListHead", h_slist, (void **)&o_slist))) LOG("could not hook the game's startup");
    }
    return TRUE;
}
