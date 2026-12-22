/* Developer test mode ([test] background=1 in dmc3coop.ini, off by default): the window stays behind other windows and
 * never takes focus, and four pretend controllers are driven by lines in dmc3coop.cmd:
 *   pad <player 0-3> <buttons hex> <lx> <ly> <rx> <ry> <ms>   sticks -100..100
 *   mash <player> <buttons hex> <ms>      plug <player> <0|1> */
#include "mod.h"
#include <stdio.h>
#include <wchar.h>
static struct { WORD b, m; int lx, ly, rx, ry, on; DWORD until, muntil; } P[4]; static HWND g_wnd;
static HWND (WINAPI *o_cw)(DWORD, LPCWSTR, LPCWSTR, DWORD, int, int, int, int, HWND, HMENU, HINSTANCE, LPVOID);
static BOOL (WINAPI *o_show)(HWND, int); static BOOL (WINAPI *o_pos)(HWND, HWND, int, int, int, int, UINT);
static HWND WINAPI v_cw(DWORD e, LPCWSTR c, LPCWSTR t, DWORD s, int x, int y, int w, int h, HWND p, HMENU m, HINSTANCE i, LPVOID l) {
    HWND r = o_cw(e | WS_EX_NOACTIVATE, c, t, s & ~WS_VISIBLE, 40, 40, w, h, p, m, i, l); (void)x; (void)y;
    if (!g_wnd) g_wnd = r; LOG("window %dx%d", w, h); return r; }
static BOOL WINAPI v_show(HWND w, int c) { return o_show(w, c ? SW_SHOWNOACTIVATE : c); }
static BOOL WINAPI v_pos(HWND w, HWND a, int x, int y, int cx, int cy, UINT f) { (void)a; (void)x; (void)y;
    return o_pos(w, HWND_BOTTOM, 40, 40, cx, cy, (f & ~SWP_NOZORDER) | SWP_NOACTIVATE); }
static HWND WINAPI v_focus(void) { return g_wnd; }
static int WINAPI v_cursor(BOOL b) { (void)b; return 0; }
static void read_cmd(void) {
    wchar_t w[MAX_PATH]; char l[160]; FILE *f; DWORD now = GetTickCount();
    swprintf_s(w, MAX_PATH, L"%s\\dmc3coop.cmd", g_dir); f = _wfopen(w, L"r"); if (!f) return;
    while (fgets(l, sizeof l, f)) { unsigned p, b; int a, c, d, e, ms;
        if (sscanf(l, "pad %u %x %d %d %d %d %d", &p, &b, &a, &c, &d, &e, &ms) == 7 && p < 4) { P[p].b = (WORD)b; P[p].lx = a; P[p].ly = c; P[p].rx = d; P[p].ry = e; P[p].until = now + ms; }
        else if (sscanf(l, "mash %u %x %d", &p, &b, &ms) == 3 && p < 4) { P[p].m = (WORD)b; P[p].muntil = now + ms; }
        else if (sscanf(l, "plug %u %d", &p, &a) == 2 && p < 4) P[p].on = a; }
    fclose(f); _wremove(w);
}
/* On a crash: every return address on the stack, as module+offset. */
static LONG WINAPI crash(EXCEPTION_POINTERS *e) { CONTEXT *c = e->ContextRecord; uintptr_t *s = (uintptr_t *)c->Rsp; MEMORY_BASIC_INFORMATION m; int i, n = 0; wchar_t f[MAX_PATH], *b;
    static LONG n3; if (e->ExceptionRecord->ExceptionCode != 0xC0000005 || InterlockedIncrement(&n3) > 3) return EXCEPTION_CONTINUE_SEARCH;
    LOG("CRASH %08lx rip %llx addr %llx rcx %llx rdx %llx", e->ExceptionRecord->ExceptionCode, c->Rip, (unsigned long long)e->ExceptionRecord->ExceptionInformation[1], c->Rcx, c->Rdx);
    for (i = -1; i < 700 && n < 40; i++) { uintptr_t a = i < 0 ? c->Rip : s[i]; if (IsBadReadPtr(&s[i < 0 ? 0 : i], 8)) break;
        if (!VirtualQuery((void *)a, &m, sizeof m) || !(m.Protect & 0xF0) || m.State != MEM_COMMIT) continue;
        if (GetModuleFileNameW((HMODULE)m.AllocationBase, f, MAX_PATH)) { b = wcsrchr(f, L'\\'); LOG("  %ls+%llx", b ? b + 1 : f, (unsigned long long)(a - (uintptr_t)m.AllocationBase)); } else LOG("  code %llx", (unsigned long long)a); n++; }
    return EXCEPTION_CONTINUE_SEARCH; }
static DWORD WINAPI worker(void *u) { int n = 0; (void)u;
    for (;; n++) { Sleep(30); read_cmd(); if (g_wnd && n % 16 == 0) { SendNotifyMessageW(g_wnd, WM_ACTIVATEAPP, 1, 0); SendNotifyMessageW(g_wnd, WM_ACTIVATE, 1, 0); } } }
DWORD test_pad(DWORD i, XState *s) { DWORD now = GetTickCount(); static DWORD pk;
    if (i > 3 || !P[i].on) return ERROR_DEVICE_NOT_CONNECTED;
    ZeroMemory(s, sizeof *s); s->packet = ++pk;
    if ((int)(P[i].until - now) > 0) { s->buttons = P[i].b; s->lx = (SHORT)(P[i].lx * 327); s->ly = (SHORT)(P[i].ly * 327); s->rx = (SHORT)(P[i].rx * 327); s->ry = (SHORT)(P[i].ry * 327); }
    if ((int)(P[i].muntil - now) > 0 && now / 80 & 1) s->buttons |= P[i].m;
    return 0; }
void test_init(void) { int i, n = GetPrivateProfileIntW(L"test", L"pads", 2, g_ini);
    for (i = 0; i < 4; i++) P[i].on = i < n;
    hook_iat("CreateWindowExW", v_cw, (void **)&o_cw); hook_iat("ShowWindow", v_show, (void **)&o_show); hook_iat("SetWindowPos", v_pos, (void **)&o_pos);
    hook_iat("GetFocus", v_focus, NULL); hook_iat("GetForegroundWindow", v_focus, NULL); hook_iat("ShowCursor", v_cursor, NULL);
    AddVectoredExceptionHandler(1, crash); CreateThread(NULL, 0, worker, NULL, 0, NULL); LOG("background test mode, %d pads", n); }
