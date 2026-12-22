/* dinput8.dll proxy. Patches go in on the game's own DirectInput8Create call, when the Steam wrapper
 * has already unpacked the code. Memory only: nothing on disk is changed. */
#include "mod.h"
#include <stdio.h>
#include <stdarg.h>
#include <string.h>
#include <stdlib.h>
#include <ctype.h>
#include <share.h>
uint8_t *g_base; wchar_t g_dir[MAX_PATH],g_ini[MAX_PATH]; int g_on,g_test,g_game,g_hold,g_old; uint8_t *g_player; HWND g_wnd;
static FILE *g_log; static HMODULE g_real; static CRITICAL_SECTION g_cs; static const Game *G;
static int g_key,g_padtoggle,g_sound;
void logf_(const char *fmt,...){ va_list a; if(!g_log)return; EnterCriticalSection(&g_cs); va_start(a,fmt);
  fprintf(g_log,"[%8lu] ",GetTickCount()); vfprintf(g_log,fmt,a); fputc('\n',g_log); fflush(g_log); va_end(a); LeaveCriticalSection(&g_cs); }
int write_code(uint32_t rva,const void *expect,const void *data,size_t n){ DWORD o; uint8_t *p=g_base+rva;
  if(expect&&memcmp(p,expect,n)){ LOG("bytes differ at %x, not patched",rva); return 0; }
  if(!VirtualProtect(p,n,PAGE_EXECUTE_READWRITE,&o))return 0; memcpy(p,data,n); VirtualProtect(p,n,o,&o);
  FlushInstructionCache(GetCurrentProcess(),p,n); return 1; }
void *near_alloc(size_t n){ static uint8_t *pg; static size_t used; void*r;
  if(!pg){ uint8_t *a=g_base; int i; for(i=0;i<0x4000&&!pg;i++){ a-=0x10000; pg=VirtualAlloc(a,0x1000,MEM_RESERVE|MEM_COMMIT,PAGE_EXECUTE_READWRITE); } if(!pg)return NULL; }
  n=(n+15)&~(size_t)15; if(used+n>0x1000)return NULL; r=pg+used; used+=n; return r; }
int hook_rel32(uint32_t site,uint32_t target,void*fn,void**orig){ uint8_t *s=g_base+site,*t; int32_t r; 
  if((s[0]!=0xE8&&s[0]!=0xE9)||(memcpy(&r,s+1,4),site+5+r!=target)){ LOG("no call to %x at %x",target,site); return 0; }
  t=near_alloc(14); if(!t)return 0; t[0]=0xFF; t[1]=0x25; memset(t+2,0,4); memcpy(t+6,&fn,8);
  if(orig)*orig=g_base+target; r=(int32_t)(t-(s+5)); return write_code(site+1,NULL,&r,4); }
int redirect_rip(uint32_t rva,int off,int len,uint32_t old,void*nw){ int32_t r; memcpy(&r,g_base+rva+off,4);
  if(rva+len+r!=old){ LOG("no use of %x at %x",old,rva); return 0; }
  r=(int32_t)((uint8_t*)nw-(g_base+rva+len)); return write_code(rva+off,NULL,&r,4); }
int hook_iat(const char*fn,void*repl,void**orig){ IMAGE_NT_HEADERS*nt=(void*)(g_base+((IMAGE_DOS_HEADER*)g_base)->e_lfanew);
  IMAGE_IMPORT_DESCRIPTOR*d=(void*)(g_base+nt->OptionalHeader.DataDirectory[1].VirtualAddress); DWORD o;
  for(;d->Name;d++){ uint64_t*n=(void*)(g_base+(d->OriginalFirstThunk?d->OriginalFirstThunk:d->FirstThunk)); void**f=(void*)(g_base+d->FirstThunk);
    for(;*n;n++,f++) if(!(*n>>63)&&!strcmp((char*)g_base+*n+2,fn)){ VirtualProtect(f,8,PAGE_READWRITE,&o); if(orig)*orig=*f; *f=repl; VirtualProtect(f,8,o,&o); return 1; } }
  return 0; }
static FARPROC real(const char *n){ if(!g_real){ wchar_t p[MAX_PATH]; GetSystemDirectoryW(p,MAX_PATH); wcscat_s(p,MAX_PATH,L"\\dinput8.dll"); g_real=LoadLibraryW(p); } return g_real?GetProcAddress(g_real,n):NULL; }

/* A key by name, with the names the Workshop app uses: F8, B, 5, Num5, Space... A longer number is a Windows key code. */
int key_code(const char*n){ static const struct { const char*n; int k; } K[]={{"Space",VK_SPACE},{"Up",VK_UP},{"Down",VK_DOWN},{"Left",VK_LEFT},{"Right",VK_RIGHT},{"Shift",VK_SHIFT},{"Ctrl",VK_CONTROL},{"Tab",VK_TAB},{"Backspace",VK_BACK},{"Delete",VK_DELETE},{"Insert",VK_INSERT},{"Home",VK_HOME},{"End",VK_END},{"PageUp",VK_PRIOR},{"PageDown",VK_NEXT}};
  int i; if(!n[0])return 0; if(!n[1])return isalnum((unsigned char)n[0])?toupper((unsigned char)n[0]):0;
  if((n[0]|32)=='f'&&isdigit((unsigned char)n[1])){ i=atoi(n+1); return i>=1&&i<=24?VK_F1+i-1:0; }
  if(!_strnicmp(n,"Num",3)&&isdigit((unsigned char)n[3])&&!n[4])return VK_NUMPAD0+n[3]-'0';
  for(i=0;i<(int)(sizeof K/sizeof*K);i++)if(!_stricmp(n,K[i].n))return K[i].k;
  i=atoi(n); return i>0&&i<255?i:0; }

/* Short two-note sound, up for on and down for off. */
static void chirp(int up){ static uint8_t w[2][44+2*8820]; uint8_t*b=w[up]; int i,n=8820; if(!g_sound)return;
  if(!b[0]){ uint32_t v; memcpy(b,"RIFF",4); v=36+2*n; memcpy(b+4,&v,4); memcpy(b+8,"WAVEfmt \x10\0\0\0\1\0\1\0",16); v=44100; memcpy(b+24,&v,4); v=88200; memcpy(b+28,&v,4); memcpy(b+32,"\2\0\x10\0data",8); v=2*n; memcpy(b+40,&v,4);
    for(i=0;i<n;i++){ int hi=(i>=n/2)==up,per=hi?50:75,ph=i%per,k=i%(n/2),e=(n/2-k)*3000/(n/2); int16_t s=(int16_t)((ph<per/2?4*ph-per:3*per-4*ph)*e/per); memcpy(b+44+2*i,&s,2); } }
  PlaySoundW((void*)b,NULL,SND_MEMORY|SND_ASYNC|SND_NODEFAULT); }
void toggle(int on){ g_on=on; if(G->set)G->set(on); LOG("baby mode %s",on?"on":"off"); }
static int focused(void){ DWORD pid=0; GetWindowThreadProcessId(GetForegroundWindow(),&pid); return pid==GetCurrentProcessId(); }
void pad_frame(Pad*p){ static int kd,pd; int k,b; if(g_test)test_pad(p);
  k=g_key&&(GetAsyncKeyState(g_key)&0x8000)&&focused(); b=g_padtoggle&&(p->btn&(L3|R3))==(L3|R3);
  if((k&&!kd)||(b&&!pd)){ toggle(!g_on); chirp(g_on); toast(g_on?"BABY MODE ON":"BABY MODE OFF"); }
  kd=k; pd=b; G->frame(p,g_on); }

/* Holding attack counts as pressing it over and over. A normal tap is passed through as it is. */
void hold_repeat(Pad*p,uint32_t attack){ static int n; if(!g_hold||!attack||!(p->btn&attack)){ n=0; return; } if(++n>10&&(n/3)&1)p->btn&=~attack; }

void mod_init(void){ static const Game*all[]={&dmc1,&dmc2,&dmc3}; wchar_t n[MAX_PATH],*s; char e[MAX_PATH]; int i; uint32_t ts;
  GetModuleFileNameW(NULL,n,MAX_PATH); s=wcsrchr(n,L'\\'); sprintf_s(e,sizeof e,"%ls",s?s+1:n); g_base=(uint8_t*)GetModuleHandleW(NULL);
  ts=((IMAGE_NT_HEADERS*)(g_base+((IMAGE_DOS_HEADER*)g_base)->e_lfanew))->FileHeader.TimeDateStamp;
  for(i=0;i<3;i++) if(!_stricmp(e,all[i]->exe)) G=all[i];
  if(!G)return; /* the launcher */
  g_old=ts==G->stamp[1]; if(!g_old&&ts!=G->stamp[0]){ LOG("%s is a different version (%08x), doing nothing",e,ts); return; }
  g_game=G->id; { wchar_t w[32]; char c[32]; GetPrivateProfileStringW(L"baby",L"key",L"F8",w,32,g_ini); sprintf_s(c,sizeof c,"%ls",w); g_key=key_code(c); if(!g_key)LOG("unknown key \"%s\", the keyboard switch is off",c); } g_padtoggle=GetPrivateProfileIntW(L"baby",L"pad_toggle",1,g_ini);
  g_sound=GetPrivateProfileIntW(L"baby",L"sound",1,g_ini); g_hold=GetPrivateProfileIntW(L"baby",L"hold",1,g_ini);
  swprintf_s(n,MAX_PATH,L"dmc%d",g_game); toast_init(); if(g_test)test_init();
  if(!G->init()){ LOG("%s: could not install",e); return; }
  toggle(GetPrivateProfileIntW(L"baby",L"enabled",1,g_ini)&&GetPrivateProfileIntW(L"games",n,1,g_ini)); if(g_on)toast("BABY MODE ON"); LOG("%s ready (%s version)",e,g_old?"2018":"2026"); }

HRESULT WINAPI Proxy_DirectInput8Create(HINSTANCE h,DWORD v,REFIID id,LPVOID *o,LPUNKNOWN u){ static LONG once; HRESULT (WINAPI *f)(HINSTANCE,DWORD,REFIID,LPVOID*,LPUNKNOWN);
  if(!InterlockedExchange(&once,1)) mod_init(); f=(void*)real("DirectInput8Create"); return f?f(h,v,id,o,u):E_FAIL; }
HRESULT WINAPI Proxy_DllCanUnloadNow(void){ HRESULT(WINAPI*f)(void)=(void*)real("DllCanUnloadNow"); return f?f():S_FALSE; }
HRESULT WINAPI Proxy_DllGetClassObject(REFCLSID a,REFIID b,LPVOID*c){ HRESULT(WINAPI*f)(REFCLSID,REFIID,LPVOID*)=(void*)real("DllGetClassObject"); return f?f(a,b,c):E_FAIL; }
HRESULT WINAPI Proxy_DllRegisterServer(void){ return E_NOTIMPL; }
HRESULT WINAPI Proxy_DllUnregisterServer(void){ return E_NOTIMPL; }
LPCVOID WINAPI Proxy_GetdfDIJoystick(void){ LPCVOID(WINAPI*f)(void)=(void*)real("GetdfDIJoystick"); return f?f():NULL; }
BOOL WINAPI DllMain(HINSTANCE h,DWORD r,LPVOID x){ (void)x; if(r==DLL_PROCESS_ATTACH){ wchar_t p[MAX_PATH],*s; DisableThreadLibraryCalls(h); InitializeCriticalSection(&g_cs);
    g_base=(uint8_t*)GetModuleHandleW(NULL); GetModuleFileNameW(h,g_dir,MAX_PATH); s=wcsrchr(g_dir,L'\\'); if(s)*s=0; swprintf_s(g_ini,MAX_PATH,L"%s\\babymode.ini",g_dir);
    if(!GetModuleHandleW(L"dmcLauncher.exe")){ swprintf_s(p,MAX_PATH,L"%s\\babymode.log",g_dir); g_log=_wfsopen(p,L"w",_SH_DENYWR); if(!g_log){ swprintf_s(p,MAX_PATH,L"%s\\babymode-%lu.log",g_dir,GetCurrentProcessId()); if(GetPrivateProfileIntW(L"test",L"background",0,g_ini))g_log=_wfsopen(p,L"w",_SH_DENYWR); } LOG("babymode loaded"); g_test=GetPrivateProfileIntW(L"test",L"background",0,g_ini); if(g_test)test_early(); } } return TRUE; }
