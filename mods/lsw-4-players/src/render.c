/* Split screen: for each view, set camera -> build scene -> flush without Present -> copy to a tile.
 * The tiles are then laid out on the back buffer and the game's HUD and Present run as normal. */
#include "game.h"
#include <d3d9.h>
#include <string.h>
void test_windowed(HWND w,D3DPRESENT_PARAMETERS*p); void test_frame(void); void kb_frame(void);
int split_now(void); const float*view_matrix(int v); void ring_end(void); int view_slot(int v); extern float g_eye[7]; extern int g_nview;
#define DRAW_WORLD 0x4927F0u
#define FLUSH      0x60AFF0u
#define PRESENT    0x6DFD40u
#define SETCAM     0x603CC0u
static IDirect3DSurface9 *g_tile[4]; static UINT g_w,g_h; static int g_view=-1, g_split_done, g_pending; static uint32_t g_frames,g_err;
static HRESULT (STDMETHODCALLTYPE *o_Reset)(IDirect3DDevice9*,D3DPRESENT_PARAMETERS*);
static void drop_tiles(void){ int i; for(i=0;i<4;i++) if(g_tile[i]){ IDirect3DSurface9_Release(g_tile[i]); g_tile[i]=NULL; } g_w=g_h=0; }
static HRESULT STDMETHODCALLTYPE h_Reset(IDirect3DDevice9*d,D3DPRESENT_PARAMETERS*p){ HRESULT r; drop_tiles(); test_windowed(NULL,p); r=o_Reset(d,p); LOG("device reset %08lx %ux%u windowed %d",r,p->BackBufferWidth,p->BackBufferHeight,p->Windowed); return r; }
static void hook_reset(IDirect3DDevice9*d){ void **vt=*(void***)d; DWORD o; if(vt[16]==(void*)h_Reset)return; if(!VirtualProtect(vt+16,4,PAGE_READWRITE,&o))return; o_Reset=vt[16]; vt[16]=h_Reset; VirtualProtect(vt+16,4,o,&o); LOG("Reset hooked"); }
static IDirect3DDevice9 *dev(void){ return (IDirect3DDevice9*)G32(A_DEVICE); }
static int tiles_ok(void){ IDirect3DDevice9*d=dev(); IDirect3DSurface9*b=NULL; D3DSURFACE_DESC s; int i; HRESULT r=S_OK;
  if(!d||IDirect3DDevice9_TestCooperativeLevel(d)!=D3D_OK)return 0; hook_reset(d);
  if(FAILED(IDirect3DDevice9_GetBackBuffer(d,0,0,D3DBACKBUFFER_TYPE_MONO,&b)))return 0;
  IDirect3DSurface9_GetDesc(b,&s); IDirect3DSurface9_Release(b);
  if(s.Width!=g_w||s.Height!=g_h){ drop_tiles(); for(i=0;i<4&&SUCCEEDED(r);i++) r=IDirect3DDevice9_CreateRenderTarget(d,s.Width/2,s.Height/2,s.Format,D3DMULTISAMPLE_NONE,0,FALSE,&g_tile[i],NULL);
    LOG("tiles for %ux%u fmt %d msaa %d: %08lx",s.Width,s.Height,s.Format,s.MultiSampleType,r); if(FAILED(r)){ drop_tiles(); return 0; } g_w=s.Width; g_h=s.Height; }
  return 1; }
static void copy(int v,int to_screen){ IDirect3DDevice9*d=dev(); IDirect3DSurface9*b=NULL; HRESULT r; RECT q;
  if(FAILED(IDirect3DDevice9_GetBackBuffer(d,0,0,D3DBACKBUFFER_TYPE_MONO,&b)))return;
  q.left=(v&1)*(g_w/2); q.top=(v>>1)*(g_h/2); q.right=q.left+g_w/2; q.bottom=q.top+g_h/2;
  r=to_screen?IDirect3DDevice9_StretchRect(d,g_tile[v],NULL,b,&q,D3DTEXF_NONE):IDirect3DDevice9_StretchRect(d,b,NULL,g_tile[v],NULL,D3DTEXF_LINEAR);
  if(FAILED(r)&&g_err++<8) LOG("StretchRect view %d dir %d failed %08lx",v,to_screen,r); IDirect3DSurface9_Release(b); }
/* F8: dump every stage of one frame as BMP into the game folder (debug aid) */
int g_dump; static HRESULT (WINAPI *p_save)(const char*,int,IDirect3DSurface9*,const void*,const RECT*);
static void dump_surf(const char*n,IDirect3DSurface9*x){ char f[MAX_PATH]; D3DSURFACE_DESC s; HRESULT r; if(!x)return; IDirect3DSurface9_GetDesc(x,&s);
  if(!p_save){ HMODULE m=GetModuleHandleW(L"d3dx9_35.dll"); if(m)p_save=(void*)GetProcAddress(m,"D3DXSaveSurfaceToFileA"); }
  sprintf(f,"%ls\\lsw4p_%s.bmp",g_dir,n); r=p_save?p_save(f,0,x,NULL,NULL):E_FAIL; LOG("dump %s %ux%u fmt %d save %08lx",n,s.Width,s.Height,s.Format,r); }
static void dump_stage(const char*n){ IDirect3DDevice9*d=dev(); IDirect3DSurface9*b=NULL,*t=NULL; char x[64]; if(!g_dump)return;
  IDirect3DDevice9_GetBackBuffer(d,0,0,D3DBACKBUFFER_TYPE_MONO,&b); IDirect3DDevice9_GetRenderTarget(d,0,&t); LOG("%s: RT0 %s back buffer",n,b==t?"is":"IS NOT");
  sprintf(x,"%s_bb",n); dump_surf(x,b); if(t&&t!=b){ sprintf(x,"%s_rt",n); dump_surf(x,t); } if(b)IDirect3DSurface9_Release(b); if(t)IDirect3DSurface9_Release(t); }
static void __cdecl h_present(uint32_t a,uint32_t b){ ring_end(); if(g_view<0){ kb_frame(); test_frame(); } if(g_view>=0){ char n[16]; sprintf(n,"view%d",g_view); dump_stage(n); copy(g_view,0); if(g_dump){ strcat(n,"_tile"); dump_surf(n,g_tile[g_view]); } return; } g_pending=0; dump_stage("final"); g_dump=0; g_split_done=0; ((void(__cdecl*)(uint32_t,uint32_t))PRESENT)(a,b); }
static void __cdecl h_clear(uint32_t n,const void*r,uint32_t f,uint32_t c,float z,uint32_t st){ /* keep tiles: HUD pass must not clear colour */
  if(g_dump)LOG("clear flags %x colour %08x view %d split %d",f,c,g_view,g_split_done);
  if(g_split_done&&g_view<0){ f&=~1u; if(!f)return; } ((void(__cdecl*)(uint32_t,const void*,uint32_t,uint32_t,float,uint32_t))0x6E45E0)(n,r,f,c,z,st); }
/* The HUD pass picks its own target (often off-screen, resolved later): put the tiles there, once. */
static void place_tiles(void){ IDirect3DDevice9*d=dev(); IDirect3DSurface9*t=NULL; D3DSURFACE_DESC s; RECT q; int v,n=g_pending; HRESULT r;
  if(g_view>=0||!n)return; g_pending=0; if(FAILED(IDirect3DDevice9_GetRenderTarget(d,0,&t))||!t)return; IDirect3DSurface9_GetDesc(t,&s);
  IDirect3DDevice9_ColorFill(d,t,NULL,0xff000000);
  for(v=0;v<n;v++){ int p=g_test?v:view_slot(v); q.left=(p&1)*(s.Width/2); q.top=(p>>1)*(s.Height/2); q.right=q.left+s.Width/2; q.bottom=q.top+s.Height/2;
    r=IDirect3DDevice9_StretchRect(d,g_tile[v],NULL,t,&q,D3DTEXF_LINEAR); if(FAILED(r)&&g_err++<8)LOG("place tile %d on %ux%u fmt %d: %08lx",v,s.Width,s.Height,s.Format,r); }
  dump_stage("placed"); IDirect3DSurface9_Release(t); }
static void __cdecl h_target_a(void){ ((void(__cdecl*)(void))0x6DFD80)(); place_tiles(); }
static void __cdecl h_target_b(void){ ((void(__cdecl*)(void))0x6DFD70)(); place_tiles(); }
static void draw_world(uint32_t w){ uint32_t f=DRAW_WORLD; __asm { mov esi,w
    call f } }
static void set_matrix(const float *m){ memcpy((void*)G32(A_VIEWM),m,120); ((void(__cdecl*)(uint32_t))SETCAM)(G32(A_VIEWM)); }
static void __cdecl draw_all(uint32_t world){ float base[30],m[30],dt; int v,n=g_views,sp;
  { static int was; int k=(GetAsyncKeyState(VK_F8)&0x8000)!=0; if(k&&!was)g_dump=1; was=k; }
  g_frames++;
  if(G32(A_VIEWM)){ float*e=(float*)G32(A_VIEWM); g_eye[0]=e[12]; g_eye[1]=e[13]; g_eye[2]=e[14]; g_eye[3]=e[8]; g_eye[4]=e[9]; g_eye[5]=e[10]; g_eye[6]=GF(0x80B75C); }
  sp=split_now(); if(!g_test)n=sp?g_nview:1;
  if(n<2||!G32(A_P1)||G32(A_CUT)||!G32(A_VIEWM)||!tiles_ok()){ draw_world(world); return; }
  memcpy(base,(void*)G32(A_VIEWM),120); dt=GF(A_DT);
  for(v=0;v<n;v++){ memcpy(m,g_test?base:view_matrix(v),120); if(g_test){ m[12]+=base[0]*(v-1.5f)*0.6f; m[13]+=(v&1)*0.3f; m[14]+=base[2]*(v-1.5f)*0.6f; }
    set_matrix(m); if(v)GF(A_DT)=0.0f; draw_world(world); g_view=v; ((void(__cdecl*)(void))0x5DE1A0)(); ((int(__cdecl*)(uint32_t))FLUSH)(1); ((void(__cdecl*)(void))0x5DE1B0)(); g_view=-1; }
  GF(A_DT)=dt; set_matrix(base); g_split_done=1; g_pending=n;
  if(g_frames%600==1) LOG("split frame %u, slots %u",g_frames,G32(A_NSLOT)); }
static __declspec(naked) void h_draw(void){ __asm { pushad
    push esi
    call draw_all
    add esp,4
    popad
    ret } }
void render_init(void){ int a=hook_call(0x60B57A,PRESENT,h_present), b=a&&hook_call(0x49356B,DRAW_WORLD,h_draw); LOG("render hooks: %d %d clear %d",a,b,hook_call(0x60B3A1,0x6E45E0,h_clear)); LOG("target hooks: %d %d",hook_call(0x60B2FB,0x6DFD80,h_target_a),hook_call(0x60B302,0x6DFD70,h_target_b)); }

/* A red portrait ring for player 3: the blue ring's texture with red and blue swapped, put in place of the spare
 * (copper) ring's texture only from the end of the 2D pass until the frame is shown. */
typedef HRESULT(WINAPI*LSFS)(IDirect3DSurface9*,const PALETTEENTRY*,const RECT*,IDirect3DSurface9*,const PALETTEENTRY*,const RECT*,DWORD,D3DCOLOR);
static uint32_t g_ro,g_rold; static IDirect3DTexture9*g_red;
static uint32_t ring_tex(int icon){ uint32_t t=G32(0x802C54)?G32(G32(0x802C54)+0x2AC0):0,sc,q,r,m; int id; if(!t)return 0; sc=G32(t+icon*16); q=G32(t+icon*16+8); if(!sc||!q||!(r=G32(sc+0x110)))return 0;
  m=G32(G32(r+0x50)+G32(G32(G32(q+0xB0)+4))*4); if(!m||(id=*(int*)(m+0xB8))<=0)return 0; return ((uint32_t(__cdecl*)(int))0x5E5310)(id); }
void ring_begin(void){ uint32_t o=ring_tex(0xA7),b=ring_tex(0xA6); IDirect3DDevice9*d=*(IDirect3DDevice9**)0x29765CC; static int bad; if(!o||!b||!d||bad||g_ro)return;
  if(!g_red){ IDirect3DTexture9*s=*(IDirect3DTexture9**)(b+0x24),*n=NULL; IDirect3DSurface9*a=NULL,*c=NULL; D3DSURFACE_DESC sd; D3DLOCKED_RECT l; UINT x,y; HRESULT h; HMODULE m=GetModuleHandleW(L"d3dx9_35.dll"); LSFS f=m?(LSFS)GetProcAddress(m,"D3DXLoadSurfaceFromSurface"):NULL; bad=1; if(!s||!f)return;
    s->lpVtbl->GetLevelDesc(s,0,&sd); h=d->lpVtbl->CreateTexture(d,sd.Width,sd.Height,1,0,D3DFMT_A8R8G8B8,D3DPOOL_MANAGED,&n,NULL); if(FAILED(h))return;
    s->lpVtbl->GetSurfaceLevel(s,0,&a); n->lpVtbl->GetSurfaceLevel(n,0,&c); h=(a&&c)?f(c,NULL,NULL,a,NULL,NULL,1,0):E_FAIL; if(a)a->lpVtbl->Release(a); if(c)c->lpVtbl->Release(c);
    if(SUCCEEDED(h)&&SUCCEEDED(n->lpVtbl->LockRect(n,0,&l,NULL,0))){ for(y=0;y<sd.Height;y++){ DWORD*p=(DWORD*)((BYTE*)l.pBits+y*l.Pitch); for(x=0;x<sd.Width;x++){ DWORD R=p[x]&0xFF,G=(p[x]>>8)&0xFF,B=(p[x]>>16)&0xFF; if(R>B)G=B+(G>B?(G-B)/4:0); p[x]=(p[x]&0xFF000000)|(R<<16)|(G<<8)|B; } } n->lpVtbl->UnlockRect(n,0); g_red=n; bad=0; } else n->lpVtbl->Release(n);
    LOG("red ring %ux%u fmt %d: %08lx",sd.Width,sd.Height,sd.Format,h); if(!g_red)return; }
  g_ro=o+0x24; g_rold=G32(g_ro); G32(g_ro)=(uint32_t)g_red; }
void ring_end(void){ if(g_ro){ if(G32(g_ro)==(uint32_t)g_red)G32(g_ro)=g_rold; g_ro=0; } }
