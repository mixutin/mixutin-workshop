/* dinput8.dll proxy. Patches are applied on the game's DirectInput8Create call, by which time
 * the Steam wrapper has decrypted the code. Nothing on disk is modified. */
#include "mod.h"
#include <stdio.h>
#include <stdarg.h>
#include <string.h>
wchar_t g_dir[MAX_PATH]; void test_early(const wchar_t*);
static FILE *g_log; static HMODULE g_real; static CRITICAL_SECTION g_cs;
void logf_(const char *fmt, ...){ va_list a; if(!g_log)return; EnterCriticalSection(&g_cs); va_start(a,fmt);
  fprintf(g_log,"[%8lu] ",GetTickCount()); vfprintf(g_log,fmt,a); fputc('\n',g_log); fflush(g_log); va_end(a); LeaveCriticalSection(&g_cs); }
int write_code(uint32_t va,const void *expect,const void *data,size_t n){ DWORD o; void *p=(void*)va;
  if(expect&&memcmp(p,expect,n)){ LOG("bytes differ at %08x, not patched",va); return 0; }
  if(!VirtualProtect(p,n,PAGE_EXECUTE_READWRITE,&o))return 0; memcpy(p,data,n); VirtualProtect(p,n,o,&o);
  FlushInstructionCache(GetCurrentProcess(),p,n); return 1; }
int hook_call(uint32_t site,uint32_t target,void *fn){ uint8_t e[5]={0xE8},d[5]={0xE8}; int32_t r=(int32_t)(target-(site+5));
  memcpy(e+1,&r,4); r=(int32_t)((uint32_t)(uintptr_t)fn-(site+5)); memcpy(d+1,&r,4); return write_code(site,e,d,5); }
static FARPROC real(const char *n){ if(!g_real){ wchar_t p[MAX_PATH]; GetSystemDirectoryW(p,MAX_PATH); wcscat_s(p,MAX_PATH,L"\\dinput8.dll"); g_real=LoadLibraryW(p);} return g_real?GetProcAddress(g_real,n):NULL; }
HRESULT WINAPI Proxy_DirectInput8Create(HINSTANCE h,DWORD v,REFIID id,LPVOID *o,LPUNKNOWN u){ static LONG once;
  if(!InterlockedExchange(&once,1)) mod_init();
  { HRESULT (WINAPI *f)(HINSTANCE,DWORD,REFIID,LPVOID*,LPUNKNOWN)=(void*)real("DirectInput8Create"); return f?f(h,v,id,o,u):E_FAIL; } }
HRESULT WINAPI Proxy_DllCanUnloadNow(void){ HRESULT(WINAPI*f)(void)=(void*)real("DllCanUnloadNow"); return f?f():S_FALSE; }
HRESULT WINAPI Proxy_DllGetClassObject(REFCLSID a,REFIID b,LPVOID*c){ HRESULT(WINAPI*f)(REFCLSID,REFIID,LPVOID*)=(void*)real("DllGetClassObject"); return f?f(a,b,c):E_FAIL; }
HRESULT WINAPI Proxy_DllRegisterServer(void){ return E_NOTIMPL; }
HRESULT WINAPI Proxy_DllUnregisterServer(void){ return E_NOTIMPL; }
LPCVOID WINAPI Proxy_GetdfDIJoystick(void){ LPCVOID(WINAPI*f)(void)=(void*)real("GetdfDIJoystick"); return f?f():NULL; }
BOOL WINAPI DllMain(HINSTANCE h,DWORD r,LPVOID x){ (void)x; if(r==DLL_PROCESS_ATTACH){ wchar_t p[MAX_PATH],*s; DisableThreadLibraryCalls(h); InitializeCriticalSection(&g_cs);
    GetModuleFileNameW(h,g_dir,MAX_PATH); s=wcsrchr(g_dir,L'\\'); if(s)*s=0; swprintf_s(p,MAX_PATH,L"%s\\lsw4p.log",g_dir); g_log=_wfsopen(p,L"w",0x20); LOG("lsw4p loaded"); swprintf_s(p,MAX_PATH,L"%s\\lsw4p.ini",g_dir); test_early(p); } return TRUE; }
