/* Developer test mode ([test] background=1): window that never takes focus, four virtual XInput pads driven by
 * lsw4p.cmd, frame dumps on request. Off by default. Windowed-mode approach after LEGO Star Wars Online (MIT). */
#include "game.h"
#include <d3d9.h>
#include <stdlib.h>
#include <string.h>
int g_bg; void players_state(void); void kb_test(int,int,int); void kb_unplug(int); extern int g_dump;
typedef struct { DWORD pkt; WORD btn; BYTE lt,rt; SHORT lx,ly,rx,ry; } XS;
static struct { WORD b; SHORT x,y; DWORD until; DWORD pkt; } g_pad[4];
static unsigned g_conn=15;
static DWORD WINAPI v_get(DWORD i,XS*s){ if(i>3||!(g_conn>>i&1))return 1167; memset(s,0,sizeof*s); if((int)(g_pad[i].until-GetTickCount())>0){ s->btn=g_pad[i].b; s->lx=g_pad[i].x; s->ly=g_pad[i].y; } s->pkt=++g_pad[i].pkt; return 0; }
static DWORD WINAPI v_set(DWORD i,void*v){ (void)v; return i>3||!(g_conn>>i&1)?1167:0; }
static DWORD WINAPI v_caps(DWORD i,DWORD f,BYTE*c){ (void)f; if(i>3||!(g_conn>>i&1))return 1167; memset(c,0,20); c[0]=1; c[1]=1; memset(c+4,0xff,16); c[5]=0xf3; return 0; }
static void iat(uint32_t a,void*fn,void**old){ DWORD o; if(!VirtualProtect((void*)a,4,PAGE_READWRITE,&o)){ LOG("iat %x protect failed",a); return; } if(old&&*old==NULL)*old=*(void**)a; *(void**)a=fn; VirtualProtect((void*)a,4,o,&o); }
static IDirect3D9*(WINAPI*o_c9)(UINT); static HRESULT(STDMETHODCALLTYPE*o_cd)(IDirect3D9*,UINT,D3DDEVTYPE,HWND,DWORD,D3DPRESENT_PARAMETERS*,IDirect3DDevice9**);
void test_windowed(HWND w,D3DPRESENT_PARAMETERS*p){ LONG st; RECT r={0,0,0,0}; if(!g_bg||!p)return; p->Windowed=TRUE; p->FullScreen_RefreshRateInHz=0;
  *(volatile uint8_t*)(0x29765C8+0x65C)=1; *(volatile uint8_t*)(0x29765C8+0x66E)=1; if(!w)w=p->hDeviceWindow; if(!w)return;
  st=(GetWindowLongW(w,GWL_STYLE)&~WS_POPUP)|WS_CAPTION|WS_SYSMENU|WS_MINIMIZEBOX; SetWindowLongW(w,GWL_STYLE,st); r.right=p->BackBufferWidth; r.bottom=p->BackBufferHeight; AdjustWindowRect(&r,st,FALSE);
  SetWindowPos(w,HWND_BOTTOM,60,60,r.right-r.left,r.bottom-r.top,SWP_FRAMECHANGED|SWP_NOACTIVATE|SWP_SHOWWINDOW); }
static HRESULT STDMETHODCALLTYPE h_cd(IDirect3D9*d,UINT a,D3DDEVTYPE t,HWND w,DWORD f,D3DPRESENT_PARAMETERS*p,IDirect3DDevice9**o){ HRESULT r; test_windowed(w,p); r=o_cd(d,a,t,w,f,p,o); LOG("CreateDevice %08lx %ux%u windowed %d",r,p->BackBufferWidth,p->BackBufferHeight,p->Windowed); return r; }
static IDirect3D9*WINAPI h_c9(UINT v){ IDirect3D9*d=o_c9(v); if(d){ void**vt=*(void***)d; DWORD o; if(vt[16]!=(void*)h_cd&&VirtualProtect(vt+16,4,PAGE_READWRITE,&o)){ o_cd=vt[16]; vt[16]=h_cd; VirtualProtect(vt+16,4,o,&o); } } LOG("Direct3DCreate9 hooked"); return d; }
void test_early(const wchar_t*ini){ g_bg=GetPrivateProfileIntW(L"test",L"background",0,ini); if(!g_bg)return; g_conn=GetPrivateProfileIntW(L"test",L"pads",15,ini); iat(0x7512E8,h_c9,(void**)&o_c9); }
void test_init(void){ if(!g_bg)return; iat(0x7512A8,v_get,NULL); iat(0x7512AC,v_set,NULL); iat(0x7512A4,v_caps,NULL); LOG("background test mode: virtual pads on"); }
void test_frame(void){ static DWORD next; wchar_t p[MAX_PATH]; FILE*f; char l[128]; DWORD now=GetTickCount(); if(!g_bg)return; if(!next)next=now;
  G32(0x2975C24)=1; G32(0x827610)=1; if((int)(now-next)<0)return; next=now+50; swprintf_s(p,MAX_PATH,L"%s\\lsw4p.cmd",g_dir); f=_wfopen(p,L"r"); if(!f)return;
  while(fgets(l,sizeof l,f)){ int i,x,y,ms; unsigned b; float v,w; if(sscanf(l,"pad %d %x %d %d %d",&i,&b,&x,&y,&ms)==5&&i>=0&&i<4){ g_pad[i].b=(WORD)b; g_pad[i].x=(SHORT)x; g_pad[i].y=(SHORT)y; g_pad[i].until=now+ms; }
    else if(sscanf(l,"key %d %d %d",&i,&x,&ms)==3)kb_test(i,x,ms); else if(sscanf(l,"conn %x",&b)==1)g_conn=b; else if(sscanf(l,"unplug %d",&i)==1)kb_unplug(i);
    else if(!strncmp(l,"dump",4))g_dump=1; else if(!strncmp(l,"state",5))players_state(); else if(sscanf(l,"hurt %d",&i)==1&&i<4&&SLOTS[i]){ x=((int(__cdecl*)(int,uint32_t,int,int,int,int))0x438230)(0,SLOTS[i],1,0,0,1); LOG("hurt P%d -> %d",i+1,x); }
    else if(sscanf(l,"coin %d %d",&i,&x)==2&&i<4&&SLOTS[i])((void(__cdecl*)(uint32_t,uint32_t,int,int,uint32_t))0x46B1D0)(G32(0x802C54),SLOTS[i]+0x5C,x,0,SLOTS[i]);
    else if(sscanf(l,"icons %x",&b)==1){ extern int g_icons; g_icons=(int)b; }
    else if(sscanf(l,"put %d %f %f",&i,&v,&w)==3&&i<4&&SLOTS[i]){ GF(SLOTS[i]+0x5C)+=v; GF(SLOTS[i]+0x64)+=w; }
    else if(!strncmp(l,"level ",6)){ uint32_t lv; l[strcspn(l,"\r\n")]=0; lv=((uint32_t(__cdecl*)(const char*,int))0x578DA0)(l+6,0); LOG("level %s = %08x",l+6,lv); if(lv){ ((void(__cdecl*)(uint32_t))0x57A6D0)(lv); G32(0x950770)=1; } }
    else if(sscanf(l,"views %d",&i)==1)g_views=i; else if(sscanf(l,"test %d",&i)==1)g_test=i;
    else if(sscanf(l,"poke %x %x",&b,&i)==2)G32(b)=i; else if(sscanf(l,"pokef %x %f",&b,&v)==2)GF(b)=v; }
  fclose(f); _wremove(p); }
