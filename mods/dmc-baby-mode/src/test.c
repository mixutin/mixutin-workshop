/* Developer test mode ([test] background=1): the window never takes focus or input, a virtual controller is
 * driven by babymode.cmd, and frames and memory can be dumped. Off by default. */
#include "mod.h"
#include <d3d11.h>
#include <stdio.h>
#include <string.h>
typedef struct { DWORD pkt; WORD btn; BYTE lt,rt; SHORT lx,ly,rx,ry; } XS;
static struct { uint32_t b; int x,y; DWORD until; } Q; static DWORD g_pkt; static int g_dump,g_mashb; static DWORD g_mashu; static unsigned g_n;
static struct { uint32_t root,off,v; char t; } KP[8]; static int g_nk; static FILE*g_trace; static struct { uint32_t root,off; char t; } T[24]; static int g_nt;
static DWORD WINAPI v_get(DWORD i,XS*s){ if(i)return 1167; memset(s,0,sizeof*s); s->pkt=++g_pkt; return 0; }
static DWORD WINAPI v_set(DWORD i,void*v){ (void)v; return i?1167:0; }
static HWND WINAPI v_focus(void){ return g_wnd; }
static BOOL (WINAPI*o_show)(HWND,int); static BOOL (WINAPI*o_pos)(HWND,HWND,int,int,int,int,UINT);
static HWND (WINAPI*o_cw)(DWORD,LPCWSTR,LPCWSTR,DWORD,int,int,int,int,HWND,HMENU,HINSTANCE,LPVOID);
static HWND WINAPI v_cw(DWORD e,LPCWSTR c,LPCWSTR t,DWORD s,int x,int y,int w,int h,HWND p,HMENU m,HINSTANCE i,LPVOID l){ HWND r=o_cw(e|WS_EX_NOACTIVATE,c,t,s&~WS_VISIBLE,40,40,w,h,p,m,i,l); if(!g_wnd)g_wnd=r; LOG("window %dx%d style %lx",w,h,s); return r; }
static BOOL WINAPI v_show(HWND w,int c){ return o_show(w,c?SW_SHOWNOACTIVATE:c); }
static BOOL WINAPI v_pos(HWND w,HWND a,int x,int y,int cx,int cy,UINT f){ (void)a;(void)x;(void)y; return o_pos(w,HWND_BOTTOM,40,40,cx,cy,(f&~SWP_NOZORDER)|SWP_NOACTIVATE); }
static int WINAPI v_cursor(BOOL b){ (void)b; return 0; }
void test_early(void){ hook_iat("CreateWindowExW",v_cw,(void**)&o_cw); hook_iat("ShowWindow",v_show,(void**)&o_show); hook_iat("SetWindowPos",v_pos,(void**)&o_pos); hook_iat("GetFocus",v_focus,NULL); hook_iat("GetForegroundWindow",v_focus,NULL); hook_iat("ShowCursor",v_cursor,NULL); }
static DWORD WINAPI awake(void*u){ (void)u; for(;;){ Sleep(500); if(g_wnd){ SendNotifyMessageW(g_wnd,WM_ACTIVATEAPP,1,0); SendNotifyMessageW(g_wnd,WM_ACTIVATE,1,0); } } }
void test_init(void){ CreateThread(NULL,0,awake,NULL,0,NULL); hook_iat("XInputGetState",v_get,NULL); hook_iat("XInputSetState",v_set,NULL); LOG("background test mode"); }
static int ok(const void*p,size_t n){ MEMORY_BASIC_INFORMATION m; return VirtualQuery(p,&m,sizeof m)&&m.State==MEM_COMMIT&&!(m.Protect&(PAGE_NOACCESS|PAGE_GUARD))&&(uint8_t*)p+n<=(uint8_t*)m.BaseAddress+m.RegionSize; }
static uint8_t*where(uint32_t root,uint32_t off,char mode){ uint8_t*p=g_base+root; if(!root){ if(!g_player)return NULL; p=g_player+off; return ok(p,8)?p:NULL; } if(mode>='a'&&mode<='z'){ if(!ok(p,8))return NULL; p=*(uint8_t**)p; } p+=off; return ok(p,8)?p:NULL; }
/* trace: one line per frame. lower case type = root is a pointer, upper case = root is data. b/w/d/f */
static void trace(uint32_t btn){ int i; uint8_t*p; if(!g_trace)return; fprintf(g_trace,"%lu btn=%x",GetTickCount(),btn); for(i=0;i<g_nt;i++){ p=where(T[i].root,T[i].off,T[i].t); if(!p){ fprintf(g_trace," -"); continue; }
    switch(T[i].t|32){ case 'b':fprintf(g_trace," %x",*p);break; case 'w':fprintf(g_trace," %d",*(int16_t*)p);break; case 'd':fprintf(g_trace," %x",*(uint32_t*)p);break; default:fprintf(g_trace," %.1f",*(float*)p); } } fputc('\n',g_trace); fflush(g_trace); }
void test_pad(Pad*p){ static DWORD next; static int fr; char l[160],m; DWORD now=GetTickCount(); wchar_t w[MAX_PATH]; FILE*f; fr++;
  if((int)(now-next)>=0){ next=now+30; swprintf_s(w,MAX_PATH,L"%s\\babymode%d.cmd",g_dir,g_game); f=_wfopen(w,L"r"); if(f){ while(fgets(l,sizeof l,f)){ unsigned a,b,c; int x,y,ms; float v;
      if(sscanf(l,"pad %x %d %d %d",&a,&x,&y,&ms)==4){ Q.b=a; Q.x=x; Q.y=y; Q.until=now+ms; } else if(sscanf(l,"mash %x %d",&a,&ms)==2){ g_mashb=a; g_mashu=now+ms; }
      else if(!strncmp(l,"dump",4))g_dump=1; else if(sscanf(l,"baby %d",&x)==1)toggle(x);
      else if(!strncmp(l,"trace off",9)){ if(g_trace)fclose(g_trace); g_trace=NULL; g_nt=0; }
      else if(sscanf(l,"trace %c %x %x",&m,&a,&b)==3){ if(g_nt<24){ T[g_nt].t=m; T[g_nt].root=a; T[g_nt++].off=b; } if(!g_trace){ swprintf_s(w,MAX_PATH,L"%s\\babymode%d.trace",g_dir,g_game); g_trace=_wfsopen(w,L"w",0x20); } }
      else if(sscanf(l,"keep %c %x %x %x",&m,&a,&b,&c)==4&&g_nk<8){ KP[g_nk].t=m; KP[g_nk].root=a; KP[g_nk].off=b; KP[g_nk++].v=c; }
      else if(sscanf(l,"poke %c %x %x %x",&m,&a,&b,&c)==4){ uint8_t*q=where(a,b,m); if(q)switch(m|32){ case 'b':*q=(uint8_t)c;break; case 'w':*(uint16_t*)q=(uint16_t)c;break; default:*(uint32_t*)q=c; } LOG("poke %x+%x=%x %s",a,b,c,q?"ok":"bad"); }
      else if(sscanf(l,"pokef %c %x %x %f",&m,&a,&b,&v)==4){ uint8_t*q=where(a,b,m); if(q)*(float*)q=v; }
      else if(sscanf(l,"peek %c %x %x %x",&m,&a,&b,&c)==4){ uint8_t*q=where(a,b,m); char o[800]; int n=0; unsigned i; for(i=0;q&&i<c&&i<256&&ok(q+i,1);i++)n+=sprintf_s(o+n,sizeof o-n,"%02x",q[i]); LOG("peek %x+%x: %s",a,b,q?o:"bad"); } }
      fclose(f); swprintf_s(w,MAX_PATH,L"%s\\babymode%d.cmd",g_dir,g_game); _wremove(w); } }
  { int i; for(i=0;i<g_nk;i++){ uint8_t*q=where(KP[i].root,KP[i].off,KP[i].t); if(q)switch(KP[i].t|32){ case 'b':*q=(uint8_t)KP[i].v;break; case 'w':*(uint16_t*)q=(uint16_t)KP[i].v;break; default:*(uint32_t*)q=KP[i].v; } } }
  if((int)(Q.until-now)>0){ p->btn|=Q.b; if(Q.x||Q.y){ p->lx=(uint8_t)(128+Q.x*127/100); p->ly=(uint8_t)(128-Q.y*127/100); } }
  if((int)(g_mashu-now)>0&&(fr/4)&1)p->btn|=g_mashb; trace(p->btn); }
void test_present(void*sc){ IDXGISwapChain*s=sc; ID3D11Device*d; ID3D11DeviceContext*c; ID3D11Texture2D*t,*q; D3D11_TEXTURE2D_DESC td; D3D11_MAPPED_SUBRESOURCE m; wchar_t w[MAX_PATH]; FILE*f; if(!g_dump)return; g_dump=0;
  IDXGISwapChain_GetDevice(s,&IID_ID3D11Device,(void**)&d); ID3D11Device_GetImmediateContext(d,&c); IDXGISwapChain_GetBuffer(s,0,&IID_ID3D11Texture2D,(void**)&t); ID3D11Texture2D_GetDesc(t,&td);
  td.Usage=D3D11_USAGE_STAGING; td.BindFlags=0; td.CPUAccessFlags=D3D11_CPU_ACCESS_READ; td.MiscFlags=0; if(SUCCEEDED(ID3D11Device_CreateTexture2D(d,&td,NULL,&q))){ ID3D11DeviceContext_CopyResource(c,(void*)q,(void*)t);
    if(SUCCEEDED(ID3D11DeviceContext_Map(c,(void*)q,0,D3D11_MAP_READ,0,&m))){ swprintf_s(w,MAX_PATH,L"%s\\babymode%d-%03u.raw",g_dir,g_game,g_n++); f=_wfopen(w,L"wb"); if(f){ UINT y; fwrite(&td.Width,4,1,f); fwrite(&td.Height,4,1,f); fwrite(&td.Format,4,1,f); for(y=0;y<td.Height;y++)fwrite((char*)m.pData+y*m.RowPitch,4,td.Width,f); fclose(f); } ID3D11DeviceContext_Unmap(c,(void*)q,0); }
    ID3D11Texture2D_Release(q); } ID3D11Texture2D_Release(t); ID3D11DeviceContext_Release(c); ID3D11Device_Release(d); }
