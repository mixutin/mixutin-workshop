/* Small on-screen message. ClearView fills rectangles without touching the game's drawing state. */
#include "mod.h"
#include <d3d11_1.h>
#include <string.h>
static const struct { char c; uint8_t r[5]; } F[]={ {'A',{2,5,7,5,5}},{'B',{6,5,6,5,6}},{'Y',{5,5,2,2,2}},{'M',{5,7,7,5,5}},{'O',{7,5,5,5,7}},{'D',{6,5,5,5,6}},{'E',{7,4,6,4,7}},{'N',{6,5,5,5,5}},{'F',{7,4,6,4,4}} };
static char g_msg[32]; static DWORD g_until; static HRESULT (STDMETHODCALLTYPE*o_present)(IDXGISwapChain*,UINT,UINT);
typedef HRESULT (WINAPI*CREATE)(IDXGIAdapter*,D3D_DRIVER_TYPE,HMODULE,UINT,const D3D_FEATURE_LEVEL*,UINT,UINT,const DXGI_SWAP_CHAIN_DESC*,IDXGISwapChain**,ID3D11Device**,D3D_FEATURE_LEVEL*,ID3D11DeviceContext**);
static CREATE o_create;
void toast(const char*s){ g_until=0; strcpy_s(g_msg,sizeof g_msg,s); g_until=GetTickCount()+2500; }
void toast_draw(void*sc){ IDXGISwapChain*s=sc; ID3D11Device*d=NULL; ID3D11DeviceContext*c=NULL; ID3D11DeviceContext1*c1=NULL; ID3D11Texture2D*t=NULL; ID3D11RenderTargetView*v=NULL; D3D11_TEXTURE2D_DESC td;
  D3D11_RECT r[256]; int n=0,i,x,y,px,k; float dark[4]={0.02f,0.02f,0.03f,1},pink[4]={1,0.45f,0.7f,1}; if((int)(g_until-GetTickCount())<=0)return;
  if(SUCCEEDED(IDXGISwapChain_GetDevice(s,&IID_ID3D11Device,(void**)&d))){ ID3D11Device_GetImmediateContext(d,&c);
    if(SUCCEEDED(ID3D11DeviceContext_QueryInterface(c,&IID_ID3D11DeviceContext1,(void**)&c1))&&SUCCEEDED(IDXGISwapChain_GetBuffer(s,0,&IID_ID3D11Texture2D,(void**)&t))&&SUCCEEDED(ID3D11Device_CreateRenderTargetView(d,(void*)t,NULL,&v))){
      ID3D11Texture2D_GetDesc(t,&td); px=(int)td.Height/180; if(px<2)px=2; x=y=px*6;
      { D3D11_RECT b={x-px*2,y-px*2,x+(int)strlen(g_msg)*4*px+px,y+px*7}; ID3D11DeviceContext1_ClearView(c1,(void*)v,dark,&b,1); }
      for(i=0;g_msg[i];i++,x+=4*px) for(k=0;k<(int)(sizeof F/sizeof*F);k++) if(F[k].c==g_msg[i]){ int a,b; for(a=0;a<5;a++)for(b=0;b<3;b++) if(F[k].r[a]>>(2-b)&1&&n<256){ D3D11_RECT q={x+b*px,y+a*px,x+b*px+px,y+a*px+px}; r[n++]=q; } }
      ID3D11DeviceContext1_ClearView(c1,(void*)v,pink,r,n); } }
  if(v)ID3D11RenderTargetView_Release(v); if(t)ID3D11Texture2D_Release(t); if(c1)ID3D11DeviceContext1_Release(c1); if(c)ID3D11DeviceContext_Release(c); if(d)ID3D11Device_Release(d); }
static HRESULT STDMETHODCALLTYPE h_present(IDXGISwapChain*s,UINT a,UINT b){ if(!(b&DXGI_PRESENT_TEST)){ toast_draw(s); if(g_test)test_present(s); } return o_present(s,a,b); }
static HRESULT WINAPI h_create(IDXGIAdapter*a,D3D_DRIVER_TYPE t,HMODULE m,UINT f,const D3D_FEATURE_LEVEL*l,UINT n,UINT v,const DXGI_SWAP_CHAIN_DESC*sd,IDXGISwapChain**s,ID3D11Device**d,D3D_FEATURE_LEVEL*o,ID3D11DeviceContext**c){ HRESULT r; DXGI_SWAP_CHAIN_DESC x;
  if(sd){ x=*sd; if(g_test)x.Windowed=TRUE; g_wnd=x.OutputWindow; } r=o_create(a,t,m,f,l,n,v,sd?&x:sd,s,d,o,c);
  if(sd)LOG("swap chain %08lx %ux%u windowed %d",r,x.BufferDesc.Width,x.BufferDesc.Height,x.Windowed);
  if(SUCCEEDED(r)&&s&&*s){ void**vt=*(void***)*s; DWORD p; if(vt[8]!=(void*)h_present&&VirtualProtect(vt+8,8,PAGE_READWRITE,&p)){ o_present=vt[8]; vt[8]=h_present; VirtualProtect(vt+8,8,p,&p); } } return r; }
void toast_init(void){ hook_iat("D3D11CreateDeviceAndSwapChain",h_create,(void**)&o_create); }
