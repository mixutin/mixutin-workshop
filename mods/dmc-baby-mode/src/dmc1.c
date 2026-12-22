/* Devil May Cry. Easy Automatic is a set of "difficulty <= 2" checks. The ones in Dante's own attack code are
 * switched to "always"; the ones for enemies, damage and items are left alone, so the difficulty stays as picked. */
#include "mod.h"
#include <string.h>
static const uint32_t AUTO26[]={ 0x3a821d,0x3b5760,0x3b78b5,0x3b9fa3,0x3bced3,0x3bec1c,0x3bf38c,0x3c01a5,0x3c1089,0x3c185c,0x3c1c68,0x3c2806,0x3c48d1,0x3c5426,0x3c666d,0x3c888d,0x3c91b7,0x3c9843,
  0x3d384f,0x3d7725,0x3d95d1,0x3d9637,0x3da0fe,0x3da84f,0x3da87f,0x3daaba,0x3db12a,0x3db15a,0x3db39a,0x3dba0a,0x3dba3a,0x3dbc6b,0x3dc2da,0x3dc30a,0x3dc54a,0x3dcbba,0x3dcbea,0x3dce2a,0x3dd49a,0x3dd4ca,0x3dd528,
  0x3ddc5a,0x3de408,0x3deae5,0x3df288,0x3df99f,0x3e0691,0x3e0e30,0x3e0e60,0x3e109a,0x3e1701,0x3e1731,0x3e196a,0x3e1fd1,0x3e2001,0x3e223a,0x3e28a1,0x3e28d1,0x3e2b0a,0x3e3171,0x3e31a1,0x3e3cb3,0x3e3ce3,0x3e4b0e,0x3e4b3e,0x3e4dda,0x3e52aa,0x3e577a };
/* The 2018 version shares some of these checks between weapons, so the list is shorter. */
static const uint32_t AUTO18[]={ 0x2cb285,0x2d50f2,0x2d6563,0x2d7c8b,0x2d97d4,0x2daac6,0x2db032,0x2dba67,0x2dc438,0x2dc999,0x2dcb77,0x2dd333,0x2de808,0x2def49,0x2dfb4b,0x2e1299,0x2e1961,0x2e1de4,0x2ead8f,0x2eecb7,
  0x2f075d,0x2f07f7,0x2f0afe,0x2f0b43,0x2f140e,0x2f1989,0x2f1b53,0x2f1e49,0x2f201f,0x2f230a,0x2f24d3,0x2f27c9,0x2f2993,0x2f2c89,0x2f2e5f,0x2f3032,0x2f34f7,0x2f3a62,0x2f3ef2,0x2f4447,
  0x2f4907,0x2f52a0,0x2f5889,0x2f5a53,0x2f5d39,0x2f5f03,0x2f61e9,0x2f63b3,0x2f6699,0x2f6863,0x2f7e39,0x2f8003,0x2f81b9,0x2f8383,0x2f8539,0x2f8703 };
#define N26 (sizeof AUTO26/sizeof*AUTO26)
#define N18 (sizeof AUTO18/sizeof*AUTO18)
#define AUTO (g_old?AUTO18:AUTO26)
#define N (g_old?N18:N26)
static const struct { uint32_t session,player,layout,pad,site,read; } V[]={{0x72b9c0,0x72ba30,0x680840,0x4dfcac0,0x30e0cc,0x14550},{0x5eab88,0x60acd0,0x569d20,0x4cb3260,0x260d73,0x15470}};
#define A V[g_old]
static uint8_t g_len[N26]; static uint64_t (*o_read)(void); static int g_ready;
static uint64_t h_read(void){ uint64_t r=o_read(); uint8_t*g=g_base+A.pad; Pad p; p.btn=*(uint32_t*)(g+8); p.lx=(uint8_t)*(uint16_t*)(g+12); p.ly=(uint8_t)*(uint16_t*)(g+14); p.rx=(uint8_t)*(uint16_t*)(g+16); p.ry=(uint8_t)*(uint16_t*)(g+18);
  pad_frame(&p); *(uint32_t*)(g+8)=p.btn; *(uint16_t*)(g+12)=p.lx; *(uint16_t*)(g+14)=p.ly; return r; }
static int init(void){ size_t i; for(i=0;i<N;i++){ uint8_t*p=g_base+AUTO[i]; int k=(p[0]&0xf0)==0x40; int32_t d; memcpy(&d,p+k+2,4);
    if(p[k]!=0x80||(p[k+1]&0xf8)!=0xb8||d!=0x1e66||p[k+6]!=2){ LOG("unexpected code at %x",AUTO[i]); return 0; } g_len[i]=(uint8_t)(k+6); }
  g_ready=1; return hook_rel32(A.site,A.read,h_read,(void**)&o_read); }
static void set(int on){ uint8_t v=on?0xff:2; size_t i; if(g_ready)for(i=0;i<N;i++)write_code(AUTO[i]+g_len[i],NULL,&v,1); }
/* The automatic mode repeats one full combo per weapon. Between combos this mixes in gunfire and jump attacks,
 * but only with an enemy targeted. Which buttons those are depends on the control layout picked in the options. */
static void frame(Pad*p,int on){ static int wait,strings,extra,left,last,act,done,t; uint8_t*s=*(uint8_t**)(g_base+A.session),*pl=*(uint8_t**)(g_base+A.player); uint32_t melee,shoot; int k,step; const uint8_t*lay;
  if(g_test)g_player=pl; if(!on||!s||!pl)return; k=s[0x1d58]; if(k>3)return; lay=g_base+A.layout+64*k; melee=*(uint16_t*)(lay+12); shoot=*(uint16_t*)(lay+20); if(shoot&SQU)shoot=SQU; if(melee&SQU)melee=SQU;
  if(p->btn&melee)wait=24; else if(wait)wait--;
  if(!wait||pl[0]!=1||(p->btn&(CRO|shoot|START))){ extra=last=0; hold_repeat(p,melee); return; }
  /* pl[1] is what the player is doing (0x12 string, 0x2b jump, 0x1e air attack, 0 standing), pl[2] the step of it with a flag in bit 0. */
  t++; step=pl[2]&~1; if(!extra&&(pl[1]==0||pl[1]==0x12)&&pl[1]==act&&step==0&&last>=2&&*(void**)(pl+0x1c18)&&++strings%2==0){ extra=1+strings/2%2; left=90; done=0; if(g_test)LOG("extra %d",extra); }
  act=pl[1]; last=step;
  if(!extra){ hold_repeat(p,melee); return; }
  p->btn&=~(melee|shoot|CRO); left--;
  /* The game ignores a jump or shot in the middle of a swing, so keep tapping until it takes and count from there. Guns need lock-on (first entry). */
  if(extra==1){ p->btn|=*(uint16_t*)lay; if(t&2)p->btn|=shoot; if(act!=0x12&&++done>36)extra=0; }
  else if(act==0x2b){ if(++done>12&&(t&2))p->btn|=melee; }
  else if(done)extra=0; else if(t&2)p->btn|=CRO;
  if(!left)extra=0; }
const Game dmc1={"dmc1.exe",{0x6a72eab6,0x5ab4cad1},1,init,set,frame};
