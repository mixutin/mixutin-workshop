/* Devil May Cry 3 Special Edition. The game has a full Automatic mode with its own combo tables, on one flag that is
 * separate from the difficulty. The attack code is pointed at our copy of that flag, so the saved setting is never touched. */
#include "mod.h"
static const uint32_t AUTO[2][16]={{0x20062f,0x200d1c,0x202277,0x21d946,0x21da5c,0x2201a1,0x220267,0x22047b,0x2217d1,0x222e64,0x223033,0x22319b,0x223640,0x22ae33,0x238799,0x23c4ce},
  {0x1e24ef,0x1e2b8d,0x1e40be,0x1ff9ed,0x1ffb09,0x20227c,0x20235e,0x202591,0x203984,0x2050b6,0x205287,0x2053f5,0x2058b1,0x20d181,0x21ab61,0x21ebd6}};
static const struct { uint32_t flag,melee,site1,site2,read; } V[]={{0xca4011,0xd81e32,0x5536b,0x6e93d,0x6eac0},{0xc8f261,0xd6ce92,0x2acf5,0x41b7f,0x41bc0}};
#define A V[g_old]
static uint8_t *g_flag; static uint64_t (*o_read)(uint8_t*,uint32_t);
static uint64_t h_read(uint8_t*g,uint32_t i){ uint64_t r=o_read(g,i); Pad p; if(i)return r;
  p.btn=(uint32_t)(uint8_t)~g[0xa]<<8|(uint8_t)~g[0xb]; p.rx=g[0xc]; p.ry=g[0xd]; p.lx=g[0xe]; p.ly=g[0xf]; pad_frame(&p);
  g[0xa]=(uint8_t)~(p.btn>>8); g[0xb]=(uint8_t)~p.btn; g[0xe]=p.lx; g[0xf]=p.ly; return r; }
static uint8_t (*o_weapon)(uint8_t*); static uint8_t h_weapon(uint8_t*pl){ g_player=pl; return o_weapon(pl); }
static int init(void){ int i; if(g_test&&!g_old)hook_rel32(0x1fee1f,0x1ff2b0,h_weapon,(void**)&o_weapon); g_flag=near_alloc(16); if(!g_flag)return 0;
  for(i=0;i<16;i++){ uint8_t*p=g_base+AUTO[g_old][i]; int k=(p[0]&0xf0)==0x40; int len=p[k]==0x80?k+7:k+6; if(!redirect_rip(AUTO[g_old][i],k+2,len,A.flag,g_flag))return 0; }
  return hook_rel32(A.site1,A.read,h_read,(void**)&o_read)&&hook_rel32(A.site2,A.read,h_read,NULL); }
static void frame(Pad*p,int on){ *g_flag=on?1:g_base[A.flag]; if(on)hold_repeat(p,*(uint16_t*)(g_base+A.melee)); /* the button melee is mapped to */ }
const Game dmc3={"dmc3.exe",{0x6a96753a,0x5ab4cbc2},3,init,NULL,frame};
