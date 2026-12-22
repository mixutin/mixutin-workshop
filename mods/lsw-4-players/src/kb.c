/* Keyboard players. Every physical keyboard (Raw Input, grouped by device) can become one of the four XInput pads the
 * game knows, next to real controllers. Keys without a physical keyboard behind them (a Remote Play friend) count as
 * one more keyboard. The game's own two keyboard layouts are switched off meanwhile, or one key would do two things. */
#include "game.h"
#include <cfgmgr32.h>
#include <initguid.h>
#include <devpkey.h>
#include <string.h>
#pragma comment(lib,"cfgmgr32.lib")
typedef struct { DWORD pkt; WORD btn; BYTE lt,rt; SHORT lx,ly,rx,ry; } XS;
typedef DWORD(WINAPI*XGET)(DWORD,XS*); typedef DWORD(WINAPI*XSET)(DWORD,void*); typedef DWORD(WINAPI*XCAPS)(DWORD,DWORD,BYTE*);
int g_kb_on; extern int g_bg; int dev_taken(int d); int in_menu(void);
static XGET o_get; static XSET o_set; static XCAPS o_caps;
enum { UP,DOWN,LEFT,RIGHT,JUMP,ATTACK,SPECIAL,SWAP,PREV,NEXT,NACT };
static const char *const ACT[NACT]={"up","down","left","right","jump","attack","special","swap","previous","next"};
static const char *const DEF[NACT]={"W,Up","S,Down","A,Left","D,Right","Space","J","K,Backspace","L","Q","E"};
static const WORD BTN[NACT]={0,0,0,0,0x1000,0x4000,0x2000,0x8000,0x0100,0x0200};
static BYTE g_key[NACT][3];
#define NKB 8
typedef struct { wchar_t id[80]; volatile LONG down[256],latch[256]; BYTE prev[256]; volatile LONG live; int slot,wait,pulse; WORD pulse_btn,ent,esc,btn; SHORT x,y; DWORD until[256]; } KB;
static KB g_kb[NKB]; static volatile LONG g_nkb; static CRITICAL_SECTION g_cs; static KB *g_remote;
static struct { int kind,n; } V[4];            /* what the game sees as pad 0-3: 0 nothing, 1 controller n, 2 keyboard n */
static int g_pc[4]; 
static HWND g_wnd;

static KB *group(const wchar_t*id){ int i; KB*r=NULL; EnterCriticalSection(&g_cs); for(i=0;i<g_nkb;i++)if(!wcscmp(g_kb[i].id,id)){ r=&g_kb[i]; break; }
  if(!r&&g_nkb<NKB){ r=&g_kb[g_nkb]; wcsncpy_s(r->id,80,id,_TRUNCATE); r->slot=-1; r->live=1; InterlockedIncrement(&g_nkb); LOG("keyboard %d: %ls",(int)(r-g_kb)+1,id); } LeaveCriticalSection(&g_cs); return r; }
/* One physical keyboard often shows up as several devices; Windows gives them all the same container id. */
static struct { HANDLE h; KB*k; } g_h[32]; static int g_nh;
static KB *device(HANDLE h){ wchar_t nm[300],inst[200],id[80]; UINT n=300; ULONG cb; DEVPROPTYPE t; DEVINST di; GUID c; int i; if(!h)return g_remote;
  for(i=0;i<g_nh;i++)if(g_h[i].h==h)return g_h[i].k;
  if((int)GetRawInputDeviceInfoW(h,RIDI_DEVICENAME,nm,&n)<=0)return NULL; cb=sizeof inst; wcsncpy_s(id,80,nm,_TRUNCATE);
  if(CM_Get_Device_Interface_PropertyW(nm,&DEVPKEY_Device_InstanceId,&t,(BYTE*)inst,&cb,0)==CR_SUCCESS&&CM_Locate_DevNodeW(&di,inst,0)==CR_SUCCESS){ cb=sizeof c;
    if(CM_Get_DevNode_PropertyW(di,&DEVPKEY_Device_ContainerId,&t,(BYTE*)&c,&cb,0)==CR_SUCCESS&&(c.Data1|c.Data2|c.Data3))swprintf_s(id,80,L"%08lx-%04x-%04x-%02x%02x%02x%02x%02x%02x%02x%02x",c.Data1,c.Data2,c.Data3,c.Data4[0],c.Data4[1],c.Data4[2],c.Data4[3],c.Data4[4],c.Data4[5],c.Data4[6],c.Data4[7]);
    else { DEVINST p=di; wchar_t w[200]; wcsncpy_s(id,80,inst,_TRUNCATE); for(i=0;i<5;i++){ if(CM_Get_Device_IDW(p,w,200,0)!=CR_SUCCESS)break; if(!_wcsnicmp(w,L"USB\\VID",7)&&!wcsstr(w,L"&MI_")){ wcsncpy_s(id,80,w,_TRUNCATE); break; } if(CM_Get_Parent(&p,p,0)!=CR_SUCCESS)break; } } } /* built in: no container of its own */
  if(g_nh==32)g_nh=0; g_h[g_nh].h=h; g_h[g_nh].k=group(id); return g_h[g_nh++].k; }
static void key(KB*k,int vk,int down){ if(!k||vk<=0||vk>254)return; if(down){ k->live=1; if(!InterlockedExchange(&k->down[vk],1))InterlockedExchange(&k->latch[vk],1); } else InterlockedExchange(&k->down[vk],0); }
static int focused(void){ DWORD p=0; GetWindowThreadProcessId(GetForegroundWindow(),&p); return p==GetCurrentProcessId(); }
static void listen(void){ RAWINPUTDEVICE d[16]; UINT n=16,i,c=GetRegisteredRawInputDevices(d,&n,sizeof d[0]); if(c!=(UINT)-1)for(i=0;i<c;i++)if(d[i].usUsagePage==1&&d[i].usUsage==6&&d[i].hwndTarget==g_wnd)return;
  d[0].usUsagePage=1; d[0].usUsage=6; d[0].dwFlags=RIDEV_INPUTSINK|RIDEV_DEVNOTIFY; d[0].hwndTarget=g_wnd; LOG("keyboard listening: %d",RegisterRawInputDevices(d,1,sizeof d[0])); }
static LRESULT CALLBACK proc(HWND w,UINT m,WPARAM a,LPARAM b){ int i;
  if(m==WM_INPUT){ union { RAWINPUT r; BYTE b[256]; } u; UINT n=sizeof u; if((int)GetRawInputData((HRAWINPUT)b,RID_INPUT,&u,&n,sizeof(RAWINPUTHEADER))>0&&u.r.header.dwType==RIM_TYPEKEYBOARD){
      int vk=u.r.data.keyboard.VKey,dn=!(u.r.data.keyboard.Flags&RI_KEY_BREAK); if(g_bg&&vk==VK_F24)LOG("probe key: device %p down %d",u.r.header.hDevice,dn);
      if(vk<255&&(!dn||focused())){ key(device(u.r.header.hDevice),vk,dn); } } }
  else if(m==WM_INPUT_DEVICE_CHANGE&&a==GIDC_REMOVAL){ for(i=0;i<g_nh;i++)if(g_h[i].h==(HANDLE)b){ int v; if(g_h[i].k)for(v=0;v<256;v++)InterlockedExchange(&g_h[i].k->down[v],0); { KB*k=g_h[i].k; g_h[i]=g_h[--g_nh]; for(v=0;v<g_nh;v++)if(g_h[v].k==k)k=NULL; if(k&&k!=g_remote){ k->live=0; LOG("keyboard %d unplugged",(int)(k-g_kb)+1); } } break; } }
  else if(m==WM_TIMER)listen();
  return DefWindowProcW(w,m,a,b); }
static DWORD WINAPI reader(void*x){ WNDCLASSW c={0}; MSG m; (void)x; c.lpfnWndProc=proc; c.hInstance=GetModuleHandleW(NULL); c.lpszClassName=L"lsw4p_keys"; RegisterClassW(&c);
  g_wnd=CreateWindowW(c.lpszClassName,L"",0,0,0,0,0,HWND_MESSAGE,NULL,c.hInstance,NULL); if(!g_wnd){ LOG("keyboard window failed"); return 0; } listen(); SetTimer(g_wnd,1,500,NULL); while(GetMessageW(&m,NULL,0,0)>0)DispatchMessageW(&m); return 0; }

/* The game's own keyboard read is replaced by "nothing pressed". Its DirectInput keyboard is released too: while acquired
 * it takes the process's one Raw Input registration away from us. */
static uint8_t g_none[256];
static uint32_t __fastcall h_keys(uint32_t self,int edx){ static uint32_t last; uint32_t d=G32(self+0x24); (void)edx; G32(self+0x28)=d!=0;
  if(d&&d!=last){ last=d; ((HRESULT(__stdcall*)(uint32_t))G32(G32(d)+0x20))(d); if(g_wnd)PostMessageW(g_wnd,WM_TIMER,1,0); LOG("game keyboard released"); } memset(g_none,0,256); return (uint32_t)g_none; }
int pad_live(int d){ return d>=0&&d<4&&((V[d].kind==2&&g_kb[V[d].n].live)||(V[d].kind==1&&g_pc[V[d].n])); }
static int place(int kind,int n,int push){ int i,best=-1; if(kind==1&&!V[n].kind)best=n; for(i=0;i<4&&best<0;i++)if(!V[i].kind)best=i;
  for(i=0;i<4&&best<0;i++)if(!pad_live(i)&&!dev_taken(i))best=i;            /* unplugged and unused */
  if(push)for(i=3;i>=0&&best<0;i--)if(!dev_taken(i))best=i;             /* idle: whoever presses first plays */
  if(push)for(i=0;i<4&&best<0;i++)if(!pad_live(i))best=i; if(best<0)return -1;                    /* unplugged for good: carry on as that player */
  if(V[best].kind==2)g_kb[V[best].n].slot=-1; V[best].kind=kind; V[best].n=n; LOG("pad %d is now %s %d",best,kind==1?"controller":"keyboard",n+1); return best; }
static int where(int n){ int i; for(i=0;i<4;i++)if(V[i].kind==1&&V[i].n==n)return i; return -1; }
static void pads(DWORD now){ static DWORD next; static int turn,init; int n; XS s; if(!init){ init=1; next=now; } for(n=0;n<4;n++){ int probe=g_pc[n]||((int)(now-next)>=0&&turn==n); if(!probe)continue;
    g_pc[n]=o_get(n,&s)==0; if(g_pc[n]&&where(n)<0)place(1,n,s.btn!=0); }
  if((int)(now-next)>=0){ next=now+250; turn=(turn+1)&3; } }
static void setup(void){ uint32_t b=G32(0x2975144); int i; if(!b)return; for(i=0;i<4;i++){ uint32_t s=b+0x4e34+i*0x17c; char*m; BYTE c[20]; if(G32(s)==6&&G32(s+8)==0x28e045e)continue; memset(c,0xff,20); c[0]=c[1]=1; c[2]=c[3]=0; c[5]=0xf3;
    G32(s)=6; *(BYTE*)(s+0x2d)=0; *(BYTE*)(s+0x1c)=0x40; ((void(__stdcall*)(void*,uint32_t))0x6D47A0)(c,s); G32(s+8)=0x28e045e;
    m=((char*(__fastcall*)(uint32_t,int,int,int,int))0x6D43E0)(b,0,7,i,(int)G32(b+0x6604)); if(!m)m=((char*(__fastcall*)(uint32_t,int,int,int,int))0x6D43E0)(b,0,7,i,-1);
    if(m)((void(__fastcall*)(uint32_t,int,char*,int,int,int,int))0x6D45F0)(b,0,m,i,*(short*)(m+0x5e),0,0); LOG("pad %d ready: buttons %d map %p",i,*(short*)(s+0x18),m); }
  G32(0x29755dc)=4; }
/* Once per frame. */
void kb_frame(void){ DWORD now=GetTickCount(); int i,a,j,f,menu; if(!g_kb_on)return; setup(); pads(now); f=focused(); menu=in_menu(); 
  for(i=0;i<g_nkb;i++){ KB*k=&g_kb[i]; BYTE cur[256],rise[256]; int act[NACT],x,y; WORD b=0;
    for(a=0;a<256;a++){ LONG l; if(k->until[a]&&(int)(now-k->until[a])>=0){ k->until[a]=0; k->down[a]=0; } if(!f&&!g_bg){ k->down[a]=0; k->latch[a]=0; } l=InterlockedExchange(&k->latch[a],0); cur[a]=(BYTE)(k->down[a]||l); rise[a]=cur[a]&&!k->prev[a]; k->prev[a]=cur[a]; }
    if(cur[VK_MENU]||cur[VK_LMENU])rise[VK_RETURN]=0;
    if(rise[VK_RETURN])k->ent=menu?0x1000:0x0010; if(!cur[VK_RETURN])k->ent=0; if(rise[VK_ESCAPE])k->esc=menu==2?0x2000:0x0010; if(!cur[VK_ESCAPE])k->esc=0;
    if(k->slot<0){ if(rise[VK_RETURN]){ k->slot=place(2,i,1); k->pulse_btn=k->ent; k->wait=3; k->pulse=k->slot>=0&&dev_taken(k->slot)?0:3; /* taking over a seat: Enter must not pause */ if(k->slot<0)LOG("keyboard %d: all four places are taken",i+1); } k->ent=k->esc=0; if(k->slot<0)continue; }
    if(k->wait){ k->wait--; k->btn=0; k->x=k->y=0; k->ent=k->esc=0; continue; } if(k->pulse){ k->pulse--; k->btn=k->pulse_btn; continue; }
    for(a=0;a<NACT;a++){ act[a]=0; for(j=0;j<3;j++)if(g_key[a][j]&&cur[g_key[a][j]])act[a]=1; if(act[a])b|=BTN[a]; }
    x=act[RIGHT]-act[LEFT]; y=act[UP]-act[DOWN]; k->x=(SHORT)(x*(x&&y?23170:32767)); k->y=(SHORT)(y*(x&&y?23170:32767)); k->btn=b|k->ent|k->esc; } }
static DWORD WINAPI v_get(DWORD i,XS*s){ static DWORD pkt; if(i>3||!V[i].kind||(V[i].kind==2&&!g_kb[V[i].n].live))return 1167; if(V[i].kind==1){ DWORD r=o_get(V[i].n,s); if(r)g_pc[V[i].n]=0; return r; }
  memset(s,0,sizeof*s); s->btn=g_kb[V[i].n].btn; s->lx=g_kb[V[i].n].x; s->ly=g_kb[V[i].n].y; s->pkt=++pkt; return 0; }
static DWORD WINAPI v_set(DWORD i,void*v){ if(i>3||!V[i].kind)return 1167; return V[i].kind==1?o_set(V[i].n,v):0; }
static DWORD WINAPI v_caps(DWORD i,DWORD f,BYTE*c){ if(i>3||!V[i].kind)return 1167; if(V[i].kind==1)return o_caps(V[i].n,f,c); memset(c,0xff,20); c[0]=c[1]=1; c[2]=c[3]=0; c[5]=0xf3; return 0; }
static void*iat(uint32_t a,void*fn){ DWORD o; void*r=*(void**)a; if(!VirtualProtect((void*)a,4,PAGE_READWRITE,&o))return NULL; *(void**)a=fn; VirtualProtect((void*)a,4,o,&o); return r; }

static int parse(const char*s){ static const struct { const char*n; BYTE v; } N[]={{"space",VK_SPACE},{"up",VK_UP},{"down",VK_DOWN},{"left",VK_LEFT},{"right",VK_RIGHT},{"shift",VK_SHIFT},{"ctrl",VK_CONTROL},{"tab",VK_TAB},{"backspace",VK_BACK},{"delete",VK_DELETE},{"insert",VK_INSERT},{"home",VK_HOME},{"end",VK_END},{"pageup",VK_PRIOR},{"pagedown",VK_NEXT}}; int i;
  if(s[0]&&!s[1]){ char c=(char)(s[0]&~0x20); if(c>='A'&&c<='Z')return c; if(s[0]>='0'&&s[0]<='9')return s[0]; }
  if(!_strnicmp(s,"num",3)&&s[3]>='0'&&s[3]<='9'&&!s[4])return VK_NUMPAD0+s[3]-'0'; for(i=0;i<sizeof N/sizeof*N;i++)if(!_stricmp(s,N[i].n))return N[i].v; return 0; }
void kb_test(int g,int vk,int ms){ wchar_t id[12]; KB*k; if(g<0||g>3||vk<1||vk>254)return; swprintf_s(id,12,L"test %d",g); k=g?group(id):g_remote; if(k){ k->until[vk]=GetTickCount()+ms; key(k,vk,1); } }
void kb_unplug(int g){ wchar_t id[12]; KB*k; swprintf_s(id,12,L"test %d",g); k=group(id); if(k)k->live=0; }
void kb_init(const wchar_t*ini){ int a,n=0; char ia[MAX_PATH]; static const uint32_t S[4]={0x6D7978,0x6D8781,0x6D935D,0x6DAAF0}; g_kb_on=GetPrivateProfileIntW(L"keyboards",L"enabled",1,ini); if(!g_kb_on)return;
  WideCharToMultiByte(CP_ACP,0,ini,-1,ia,MAX_PATH,NULL,NULL); InitializeCriticalSection(&g_cs); g_remote=group(L"remote");
  for(a=0;a<NACT;a++){ char v[64],*t,*c=NULL; int j=0; GetPrivateProfileStringA("keys",ACT[a],DEF[a],v,sizeof v,ia); for(t=strtok_s(v,", ",&c);t&&j<3;t=strtok_s(NULL,", ",&c)){ int k=parse(t); if(k)g_key[a][j++]=(BYTE)k; else LOG("unknown key '%s' for %s",t,ACT[a]); } }
  for(a=0;a<4;a++)n+=hook_call(S[a],0x6D5990,h_keys);
  o_caps=(XCAPS)iat(0x7512A4,v_caps); o_get=(XGET)iat(0x7512A8,v_get); o_set=(XSET)iat(0x7512AC,v_set);
  LOG("keyboards on: hooks %d of 4, xinput %d",n,o_get&&o_set&&o_caps); CloseHandle(CreateThread(NULL,0,reader,NULL,0,NULL)); }
