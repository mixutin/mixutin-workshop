#include <math.h>
/* Players 3 and 4: party slots 2 and 3 become human through the game's own input path, and every human gets a camera.
 * The game allocates 64 control blocks and 8 party slots; only its loops stop at two. */
#include "game.h"
#include <string.h>
#include <stdlib.h>
int g_split_on; extern int g_bg,g_kb_on;
#define g_test_log g_bg
static int hook_code(uint32_t va,const char*old,const char*new_,int n){ return write_code(va,old,new_,n); }
#define CTRL(i)   (0x9253B0u+(i)*0x60u)
#define DEV(d,o)  G32(0x917000u+(d)*0x84u+(o))
#define CAMSZ 0x230
#define MATSZ 0x78
int g_count=4; static const wchar_t*g_ini; int g_players=0,g_min_split=3; int g_nview; float g_mat[4][30];
static uint32_t g_pads[4][64]; static int g_dev[4]={-1,-1,-1,-1}, g_join[4];
static uint8_t g_cam[4][CAMSZ]; static uint32_t g_aux[4]; static int g_cam_ok[4], g_vslot[4], g_split;
static uint32_t obj(int k){ return k<(int)G32(A_NSLOT)?SLOTS[k]:0; }
static int human(int k){ uint32_t o=obj(k); return o&&(G32(o+0x1FC)&0x80); }
static int port_dev(int p){ return G32(0x297E048+p*12)?(int)G32(0x297E044+p*12):-1; }
int split_now(void){ int k,n=0; for(k=0;k<4;k++)if(human(k))g_vslot[n++]=k; g_nview=n; g_split=g_split_on&&n>=g_min_split&&n>1&&g_views>1&&!G32(A_CUT); return g_split; }

/* ---- party ---- */
int devices(void){ uint32_t b=G32(0x2975144); int i,n=0; if(!b)return 1; for(i=0;i<10;i++){ uint32_t t=G32(b+0x4e34+i*0x17c); if((t==6&&*(uint8_t*)(b+0x4e34+i*0x17c+0x2d))||t==5)n++; } return n<2?2:n; }
static void fill(int16_t*l,int want){ int n=0,m; while(n<8&&l[n]>=0)n++; m=n; if(!m)return; while(n<want&&n<7){ l[n]=l[n%m]; n++; } if(n<8)l[n]=-1; }
/* Story levels can list companions after the two heroes (Jar Jar in level 2). The game keeps such a companion switched off
 * until the story reveals them, so they cannot be anybody's character: extra players get a copy of the heroes in slots 2
 * and 3, and the companions keep their order behind them. */
static void story_fill(int16_t*l,int want){ int16_t t[8]; int n=0,m=0,i,x=want-2; while(n<8&&l[n]>=0)n++; if(n<=2||n+x>8){ fill(l,want); return; }
  t[m++]=l[0]; t[m++]=l[1]; for(i=0;i<x;i++)t[m++]=l[i]; for(i=2;i<n;i++)t[m++]=l[i]; memcpy(l,t,m*2); if(m<10)l[m]=-1; LOG("story party of %d: %d extra",n,x); }
static uint8_t g_coin[2][0x10],g_tgt[2][0x630];
static void __cdecl h_party(void){ int16_t *a=(int16_t*)0x93D590,*b=(int16_t*)0x95107C,sa[8],sb[10]; int want=g_count,i; if(want>4)want=4;
  memcpy(sa,a,16); memcpy(sb,b,20); if(want>2){ fill(a,want); story_fill(b,want); }
  ((void(__cdecl*)(void))0x41F940)();
  for(i=2;i<4;i++)if(obj(i)){ uint32_t o=obj(i); memset(g_tgt[i-2],0,0x630); *(uint32_t*)(g_coin[i-2]+4)=0x3F800000; g_coin[i-2][10]=1; *(uint32_t*)(g_coin[i-2]+12)=0; *(uint16_t*)(g_coin[i-2]+8)=*(uint16_t*)0x803BAC; G32(o+0x7FC)=(uint32_t)g_coin[i-2]; G32(o+0x800)=(uint32_t)g_tgt[i-2]; }
  memcpy(a,sa,16); memcpy(b,sb,20);
  memset(g_cam_ok,0,sizeof g_cam_ok);
  LOG("party: want %d, slots %u, ids %d %d %d %d",want,G32(A_NSLOT),sb[0],sb[1],sa[0],sa[1]);
  for(i=0;i<8;i++)if(obj(i))LOG("  slot %d obj %08x char %d ctrl block %d human %d",i,obj(i),*(int16_t*)(obj(i)+0x1064),(int)(G32(obj(i)+0xCA4)-CTRL(0))/0x60,human(i)); }

/* ---- input ---- */
static void make_human(int k){ uint32_t o=obj(k); G32(o+0x1FC)|=0x80; GF(o+0xD60)=GF(0x7517B8); G32(o+0xDA4)=G32(0x802BE8);
  if(*(int8_t*)(o+0x107F)<=0)*(int8_t*)(o+0x107F)=*(int8_t*)(o+0x107E);
  ((void(__cdecl*)(uint32_t))0x466820)(o); G32(o+0xEF0)=(G32(o+0xEF0)&0xFFC7FFFF)|0x80; G32(o+0xEE4)=0; G32(o+0xEE8)=0;
  ((void(__cdecl*)(int,uint32_t,int,int))0x547930)(0x1F,o+0x80,0,0); LOG("player %d in, device %d",k+1,g_dev[k]); }
static int taken(int d){ int i; if(d==port_dev(0)||(d==port_dev(1)&&(human(1)||!obj(1))))return 1; for(i=2;i<4;i++)if(g_dev[i]==d)return 1; return 0; }
/* Puts player k next to a player who is in view: the game's own catch-up move (0x4278C0), without its "only the AI" rule. */
static int can_warp(uint32_t o){ return !*(uint8_t*)(o+0x28B)&&!G32(o+0xCD0)&&*(uint8_t*)(o+0x7B5)!='+'&&!(*(uint8_t*)(o+0x7C5)&2)&&!(G32(G32(0x7FB0E4)+*(int8_t*)(o+0x7B5)*0x10+8)&0x8000); }
static int warp(int k){ uint32_t o=obj(k),l=0; float p[3]; int i; if(!o||!can_warp(o))return 0;
  for(i=0;i<4&&!l;i++)if(i!=k&&human(i)&&*(uint8_t*)(obj(i)+0x288)&&!*(uint8_t*)(obj(i)+0x28B)&&!G32(obj(i)+0xCD0))l=obj(i);
  if(!l){ for(i=0;i<4&&!l;i++)if(human(i)&&!*(uint8_t*)(obj(i)+0x28B)&&!G32(obj(i)+0xCD0))l=obj(i); /* nobody in view: gather at the first player */
    if(!l||l==o||(fabsf(GF(l+0x5C)-GF(o+0x5C))<2.5f&&fabsf(GF(l+0x64)-GF(o+0x64))<2.5f))return 0; }
  memcpy(p,(void*)(l+0x1B4),12); if(!memcmp(p,(void*)(l+0x5C),12))p[2]+=0.1f;
  ((void(__cdecl*)(uint32_t))0x41AF70)(o); ((void(__cdecl*)(uint32_t,int))0x55E4A0)(o,1); ((void(__cdecl*)(uint32_t))0x55E4E0)(o+0x6C4);
  memcpy((void*)(o+0x8C),p,12); memcpy((void*)(o+0x5C),p,12); memcpy((void*)(o+0x68),(void*)0x93B0CC,12); *(uint16_t*)(o+0x27A)=*(uint16_t*)(l+0x27A);
  ((void(__cdecl*)(uint32_t))0x41AF70)(o); G32(o+0x1D8)=0; ((void(__cdecl*)(uint32_t))0x5728A0)(o); ((void(__cdecl*)(uint32_t,int))0x572660)(o,1); ((void(__cdecl*)(uint32_t))0x55D2B0)(o);
  LOG("player %d brought to the others",k+1); return 1; }
static void stragglers(void){ static DWORD off[4]; DWORD now=GetTickCount(); int k,seen=0; for(k=0;k<4;k++)if(human(k)&&*(uint8_t*)(obj(k)+0x288))seen=1;
  for(k=0;k<4;k++){ if(!human(k)||*(uint8_t*)(obj(k)+0x288)||*(uint8_t*)(obj(k)+0x28B)||G32(A_CUT)||G32(0x93B328)||g_split||!(human(2)||human(3))){ off[k]=0; continue; }
  if(!off[k])off[k]=now; if(now-off[k]>(seen?2500u:1000u)&&warp(k))off[k]=0; } }
int dev_taken(int d){ return taken(d); }
int in_menu(void){ return !obj(0)?2:G32(0x93B328)?1:0; } /* 2 title screen, 1 paused */
/* When a controller goes away the game pauses and moves its player to the built-in keyboard, which is off here. Give the
 * player their controller back as soon as it returns, or else the next free one that presses START or A. If a player is
 * gone for good, anyone still playing can press START: the pause ends and the missing player leaves. */
int pad_live(int d);
static int orphan(int k){ int p; if(!g_kb_on)return 0; if(k>1)return human(k)&&g_dev[k]>=0&&g_dev[k]<4&&!pad_live(g_dev[k]); p=port_dev(k); return obj(k)?human(k)&&(p<0||p>9):k==0&&p>9; }
static void rescue(void){ static int last[2]={-1,-1}; int d,k; uint32_t st=G32(0x802274); if(!g_kb_on)return;
  for(k=0;k<4;k++){ if(k<2&&!orphan(k)){ last[k]=port_dev(k); continue; } if(!orphan(k))continue;
    d=k<2?last[k]:-1; if(d<0||taken(d)||!pad_live(d))for(d=0;d<10;d++)if(!taken(d)&&(DEV(d,0x14)&(st|0x40)))break;
    if(d<10){ if(k<2){ if(port_dev(1-k)==d)((void(__cdecl*)(int,int))0x4F47F0)(1-k,-1); ((void(__cdecl*)(int,int))0x4F47F0)(k,d); ((void(__cdecl*)(int,int))0x4F4340)(d,1); } else g_dev[k]=d; DEV(d,0x14)=0; LOG("player %d continues on device %d",k+1,d); continue; }
    if(k<2&&obj(k)&&G32(0x93B328)&&(int)G32(0x802AF8)==k)for(d=0;d<10;d++)if(taken(d)&&(DEV(d,0x14)&st)){ LOG("player %d is gone, leaving",k+1); DEV(d,0x14)=0; ((void(__cdecl*)(int,int,int))0x427CD0)(k,1,0); break; } } }
static void try_join(void){ int d,k; if(!human(0)||!human(1)||G32(0x93B328)||G32(A_CUT))return;
  for(d=0;d<10;d++){ if(taken(d)||!(DEV(d,0x14)&G32(0x802274)))continue;
    for(k=2;k<g_count;k++)if(obj(k)&&!human(k)&&!g_join[k]){ g_dev[k]=d; g_join[k]=1; make_human(k); if(!*(uint8_t*)(obj(k)+0x288))warp(k); DEV(d,0x14)=0; break; } } }
/* ---- studs ----
 * The game banks and saves two totals. Player 3's studs stay part of the first and player 4's of the second, so everything
 * that is counted, saved or spent still works; g_coin holds how much of it is theirs, and the counters show each share. */
#define POOL(i) G32(0x855F38+(i)*0x10)
#define OWN(i) (*(uint32_t*)g_coin[i])
static void arrive(int i,uint32_t fx){ uint32_t before=POOL(i),scale=G32(0x855F3C+i*0x10); ((void(__cdecl*)(uint32_t))0x46AF20)(fx);
  if(!obj(i+2)||POOL(i)<=before)return; OWN(i)+=POOL(i)-before; *(uint32_t*)(g_coin[i]+4)=G32(0x855F3C+i*0x10); G32(0x855F3C+i*0x10)=scale; if(*(int16_t*)(fx+0xE6)!=-1)*(int16_t*)(g_coin[i]+8)=*(int16_t*)(fx+0xE6); }
static void __cdecl arrive3(uint32_t fx){ arrive(0,fx); }
static void __cdecl arrive4(uint32_t fx){ arrive(1,fx); }
/* The stud that flies to the counter: p is on the pickup's stack, 0x54 below the player who took it. */
static void __cdecl h_fly(uint32_t p){ uint32_t o=G32(p+0x54); int s=o?*(int8_t*)(o+0x280):-1; if((s==2||s==3)&&!((int(__cdecl*)(void))0x570BB0)()){ GF(G32(p+8)+4)-=1.0f; G32(p+0x48)=(uint32_t)(s==2?arrive3:arrive4); } ((void(__cdecl*)(uint32_t))0x560B60)(p); }
static uint32_t __cdecl h_loss(uint32_t o,int kind){ int s=*(int8_t*)(o+0x280); uint32_t r,n; uint32_t(__cdecl*f)(uint32_t,int)=(void*)0x46C6E0;
  if((s==0||s==1)&&obj(s+2)){ n=OWN(s)<POOL(s)?OWN(s):POOL(s); POOL(s)-=n; r=f(o,kind); POOL(s)+=n; return r; }
  if(s==2||s==3){ n=OWN(s-2); r=f(o,kind); n-=OWN(s-2); POOL(s-2)-=n<POOL(s-2)?n:POOL(s-2); return r; } return f(o,kind); }
/* START pressed in a menu can leave a device on player 2's port without player 2 playing; nobody could join then. */
static void free_port(void){ static int n; int d=port_dev(1); if(!human(0)||!obj(1)||human(1)||d<0||d>9||G32(0x93B328)||G32(A_CUT)||G32(0x855DE0)||*(int8_t*)0x7F396C!=-1||*(int8_t*)0x7F396D!=-1){ n=0; return; }
  if(++n<30)return; n=0; LOG("player 2's seat is free again (device %d)",d); ((void(__cdecl*)(int,int))0x4F47F0)(1,-1); }
static void __cdecl h_input(uint32_t w){ int k; uint32_t mode,was=G32(0x93B328); ((void(__cdecl*)(uint32_t))0x54B0B0)(w); rescue(); free_port(); try_join(); stragglers(); for(k=0;k<2;k++)if(OWN(k)>POOL(k))OWN(k)=POOL(k);
  for(k=2;k<4;k++){ uint32_t o=obj(k); int r; if(!g_join[k]||!o)continue; if(g_dev[k]>=0&&(g_dev[k]==port_dev(0)||g_dev[k]==port_dev(1))){ LOG("player %d: device %d belongs to another player",k+1,g_dev[k]); g_join[k]=0; g_dev[k]=-1; if(human(k))((void(__cdecl*)(int,int,int))0x427CD0)(k,0,1); continue; }
    if(!human(k))make_human(k);
    G32(CTRL(k))=(uint32_t)g_pads[k]; g_pads[k][0]=g_dev[k]; *(uint8_t*)((uint32_t)g_pads[k]+0x88)=0x2a; *(uint8_t*)((uint32_t)g_pads[k]+0x89)=0x60; *(uint8_t*)((uint32_t)g_pads[k]+0x8a)=0x38;
    ((void(__cdecl*)(int,int))0x4F4340)(g_dev[k],1); mode=G32(0x91EF2C); G32(0x91EF2C)=1; r=((int(__cdecl*)(int))0x54AE40)(k); G32(0x91EF2C)=mode; g_pads[k][0]=k;
    if(r==2&&!G32(0x93B328)&&!G32(A_CUT)&&(g_pads[k][0x1e]&G32(0x802274))&&!G32(0x87658C)&&!G32(0x951B80)&&GF(0x950780)==0.0f&&!G32(0x855DE0)&&!G32(0x951C58)&&G32(0x925068)) ((void(__cdecl*)(int))0x55C120)(k);
    else if(r==2&&was&&G32(0x93B328)&&(g_pads[k][0x1e]&G32(0x802274))&&!G32(0x87658C)&&!G32(0x951B80)&&GF(0x950780)==0.0f&&((int)G32(0x802AF8)==-1||(int)G32(0x802AF8)==k)){ ((void(__cdecl*)(int))0x55C560)(1); ((void(__cdecl*)(void))0x55C600)(); } } }
static int __cdecl h_find(uint32_t mask,int kind,int*a,int*b,int e){ int k; for(k=2;k<4;k++)if(g_dev[k]>=0)mask|=1u<<g_dev[k]; if(g_kb_on){ mask|=0x3C00; if(G32(0x93B328)||orphan(0)||orphan(1))mask=0xFFFFFFFF; } if(g_count==1&&human(0))mask=0xFFFFFFFF; return ((int(__cdecl*)(uint32_t,int,int*,int*,int))0x6D9120)(mask,kind,a,b,e); }
static int __cdecl h_find_any(uint32_t mask,int kind,int*a,int*b,int e){ return ((int(__cdecl*)(uint32_t,int,int*,int*,int))0x6D9120)(mask|0x3C00,kind,a,b,e); }
static void __cdecl h_leave(int k,int b,int c){ if(k>=2&&k<4){ g_join[k]=0; g_dev[k]=-1; LOG("player %d out",k+1); } ((void(__cdecl*)(int,int,int))0x427CD0)(k,b,c); }
static void __cdecl h_autodrop(int k,int b,int c){ if(!g_split&&!human(2)&&!human(3))((void(__cdecl*)(int,int,int))0x427CD0)(k,b,c); }

void set_count(int n){ int k; wchar_t b[4]=L"4"; if(n<1)n=1; if(n>4)n=4; if(n==g_count)return; g_count=n; b[0]=(wchar_t)(L'0'+n); WritePrivateProfileStringW(L"players",L"count",b,g_ini); LOG("players: %d",n);
  for(k=n;k<4;k++)if(human(k)){ if(k>=2){ g_join[k]=0; g_dev[k]=-1; } ((void(__cdecl*)(int,int,int))0x427CD0)(k,G32(0x93B328)&&(int)G32(0x802AF8)==k,0); } }
/* ---- cameras ---- */
static const struct { uint32_t a,n; } KEEP[]={{0x921298,0xD0},{0x950760,4},{0x951390,0x98},{0x9514D8,0x18},{0x951910,0x10},{0x87B738,8},{0x855DA0,0x44},{0x801E38,4},{0x80B9C8,4}};
static uint8_t g_keep[0x300];
static void keep(int restore){ int i; uint8_t*p=g_keep; for(i=0;i<sizeof KEEP/sizeof*KEEP;i++){ if(restore)memcpy((void*)KEEP[i].a,p,KEEP[i].n); else memcpy(p,(void*)KEEP[i].a,KEEP[i].n); p+=KEEP[i].n; } }
static void run_cam(uint32_t cam,int slot){ uint32_t f=G32(0x7F3B14); G32(0x7F3B14)=slot; ((void(__cdecl*)(uint32_t))0x40ADE0)(cam); G32(0x7F3B14)=f; }
/* One camera for everybody. The game's camera frames slots 0 and 1 (its tables hold two), so lend it the two players
 * who are furthest apart: whoever stands between them is in view too. The pair only changes on a clear lead. */
static void shared_camera(uint32_t cam){ static int pa,pb; int i,j,n=0,h[4],bi=-1,bj=-1; float best=-1,cur=-1; uint32_t s0=SLOTS[0],s1=SLOTS[1],p0=G32(0x93D810),p1=G32(0x93D814);
  for(i=0;i<4;i++)if(human(i)&&!*(uint8_t*)(obj(i)+0x28B))h[n++]=i;
  if(n<2||!(human(2)||human(3))||G32(A_CUT)){ ((void(__cdecl*)(uint32_t))0x40ADE0)(cam); return; }
  for(i=0;i<n;i++)for(j=i+1;j<n;j++){ uint32_t a=obj(h[i]),b=obj(h[j]); float x=GF(a+0x5C)-GF(b+0x5C),y=GF(a+0x60)-GF(b+0x60),z=GF(a+0x64)-GF(b+0x64),d=x*x+y*y+z*z; if(d>best){ best=d; bi=h[i]; bj=h[j]; } if(h[i]==pa&&h[j]==pb)cur=d; }
  if(cur<0||best>cur*1.2f+0.05f){ pa=bi; pb=bj; }
  SLOTS[0]=obj(pa); SLOTS[1]=obj(pb); G32(0x93D810)=SLOTS[0]; G32(0x93D814)=SLOTS[1];
  ((void(__cdecl*)(uint32_t))0x40ADE0)(cam);
  SLOTS[0]=s0; SLOTS[1]=s1; G32(0x93D810)=p0; G32(0x93D814)=p1; }
static void __cdecl h_camera(uint32_t cam){ static uint8_t main_[CAMSZ]; uint32_t vm=G32(A_VIEWM); float m0[30]; uint32_t aux; int v;
  if(!split_now()||!vm){ memset(g_cam_ok,0,sizeof g_cam_ok); shared_camera(cam); return; }
  memcpy(main_,(void*)cam,CAMSZ); memcpy(m0,(void*)vm,MATSZ); aux=G32(0x881CC0);
  for(v=1;v<g_nview;v++){ int s=g_vslot[v]; if(!g_cam_ok[s]){ memcpy(g_cam[s],main_,CAMSZ); g_aux[s]=aux; memcpy(g_mat[s],m0,MATSZ); g_cam_ok[s]=1; }
    keep(0); memcpy((void*)cam,g_cam[s],CAMSZ); memcpy((void*)vm,g_mat[s],MATSZ); G32(0x881CC0)=g_aux[s];
    run_cam(cam,s); memcpy(g_cam[s],(void*)cam,CAMSZ); memcpy(g_mat[s],(void*)vm,MATSZ); g_aux[s]=G32(0x881CC0); keep(1); }
  memcpy((void*)cam,main_,CAMSZ); memcpy((void*)vm,m0,MATSZ); G32(0x881CC0)=aux; run_cam(cam,g_vslot[0]);
  memcpy(g_cam[g_vslot[0]],(void*)cam,CAMSZ); memcpy(g_mat[g_vslot[0]],(void*)vm,MATSZ); g_cam_ok[g_vslot[0]]=1; }
const float*view_matrix(int v){ return g_mat[g_vslot[v]]; }
static void __cdecl h_move(uint32_t o){ uint32_t y=G32(A_CAMPTR)+0x1FC,old=G32(y); int s=*(int8_t*)(o+0x280);
  if(g_split&&s>=0&&s<4&&g_cam_ok[s]&&human(s)){ G32(y)=*(uint32_t*)(g_cam[s]+0x1FC); ((void(__cdecl*)(uint32_t))0x416190)(o); G32(y)=old; } else ((void(__cdecl*)(uint32_t))0x416190)(o); }
static void __cdecl h_edge(uint32_t o){ if(!g_split)((void(__cdecl*)(uint32_t))0x415770)(o); }

static int g_inhud,g_last[4]={-1,-1,-1,-1}; float g_eye[7]; static float g_tag_h=0.27f;
/* ---- HUD: second pass for slots 2 and 3, one half-screen lower ---- */
static int g_hud2; int g_icons=-1,g_paused; static int g_ring[4]={0xA6,0xA5,0xA7,0xA8},g_p3ring,g_a7;
typedef void(__cdecl*ICON)(int,float,float,float,float,int,float,float,int,uint32_t);
/* Every portrait the game draws goes through here: players 3 and 4 get their own ring, and screens that show only
 * the two stock portraits (level start, map, shop) get two more, half a screen lower. */
static void __cdecl h_icon(int ch,float x,float y,float z,float sc,int ring,float a,float b,int face,uint32_t tex){ ICON f=(ICON)0x55B830; int k;
  if(g_hud2&&(ring==0xA5||ring==0xA6)){ f(ch,x,y,z,sc,g_ring[ring==0xA6?2:3],a,b,face,tex); if(ring==0xA6)g_p3ring=1; return; }
  if(ring==0xA7)g_a7=1; f(ch,x,y,z,sc,ring,a,b,face,tex); if(g_inhud||ring!=0xA5||y!=GF(0x7FC310)||x!=GF(0x7FC31C))return;
  for(k=2;k<g_count;k++){ int c=obj(k)?*(int16_t*)(obj(k)+0x1064):g_last[k]>=0?g_last[k]:*(int16_t*)(k==2?0x87B6C4:0x87B6C6); if(k==2)g_p3ring=1; if(c>=0)f(c,k==2?-x:x,y-1.0f,z,sc,g_ring[k],a,b,face,0); } } static char g_name[4][24];
static int __cdecl h_hudtail(void){ return g_hud2?1:((int(__cdecl*)(void))0x50B310)(); }
/* Name tags, drawn with the game's own font over each player's head. */
static void tags(int paused){ static const uint8_t C[4][3]={{90,170,255},{90,230,90},{255,90,80},{255,215,60}}; int v,k; if(paused||g_split||G32(A_CUT))return;
  for(k=0;k<4;k++){ uint32_t o=obj(k),m=G32(A_VIEWM); float x,y,dx,dy,dz,d,s; if(!human(k)||!g_name[k][0]||*(uint8_t*)(o+0x28B)||!*(uint8_t*)(o+0x288)||!m)continue;
    dx=GF(o+0x80)-g_eye[0]; dy=GF(o+0x84)-g_eye[1]; dz=GF(o+0x88)-g_eye[2]; d=dx*g_eye[3]+dy*g_eye[4]+dz*g_eye[5]; if(d<0.1f)continue;
    x=GF(o+0xC5C); y=GF(o+0xC60)+g_tag_h*g_eye[6]/d; s=0.55f; v=128; if(x<-0.97f||x>0.97f||y>0.95f||y<-0.97f)continue;
    ((void(__cdecl*)(const char*,float,float,float,float,float,float,int,int,int,int,int))0x50C780)(g_name[k],x,y,1.0f,s,s,s,0,C[k][0],C[k][1],C[k][2],v); } }
static void __cdecl h_hud(int paused){ uint32_t a=SLOTS[0],b=SLOTS[1],c=SLOTS[2],e=SLOTS[3],who=G32(0x802AF8); float y0=GF(0x7FC310),y1=GF(0x7FC314); void(__cdecl*hud)(int)=(void*)0x4B9110;
  uint32_t t1=G32(0x951154),t2=G32(0x951364); int k; if(g_kb_on)G32(0x800A6C)=G32(0x800A70)=(uint32_t)"Press START or Enter to join"; g_paused=paused; for(k=0;k<4;k++)if(obj(k))g_last[k]=*(int16_t*)(obj(k)+0x1064); { uint32_t q[2]; for(k=0;k<2;k++){ q[k]=obj(k+2)?OWN(k):0; if(q[k]>POOL(k))q[k]=POOL(k); POOL(k)-=q[k]; } { uint32_t z[4]; int h; for(k=0;k<4;k++){ uint32_t*c4=k<2?(uint32_t*)(0x855F3C+k*0x10):(uint32_t*)(g_coin[k-2]+4); z[k]=*c4; h=human(k); if(!h)*c4=0; } /* no count behind "Press START" */
    g_inhud=1; hud(paused); g_inhud=0; for(k=0;k<2;k++){ G32(0x855F3C+k*0x10)=z[k]; } } for(k=0;k<2;k++)POOL(k)+=q[k]; } tags(paused); if(g_count<3||!(c||e))return;
  G32(0x951154)=0; G32(0x951364)=0; g_hud2=1;
  SLOTS[0]=c; SLOTS[1]=g_count>3?e:0; GF(0x7FC310)=y0-1.0f; GF(0x7FC314)=y1-1.0f; if((int)who>=0)G32(0x802AF8)=who-2;
  { uint32_t w0=G32(0x800A6C),w1=G32(0x800A70); const char*J=g_kb_on?"Press START or Enter to join":"Press START to join"; G32(0x800A6C)=G32(0x800A70)=(uint32_t)J; hud(paused); for(k=0;k<2;k++)if(!human(k))*(uint32_t*)(g_coin[k]+4)=0x3F800000; G32(0x800A6C)=w0; G32(0x800A70)=w1; } g_hud2=0; G32(0x951154)=t1; G32(0x951364)=t2; SLOTS[0]=a; SLOTS[1]=b; GF(0x7FC310)=y0; GF(0x7FC314)=y1; G32(0x802AF8)=who; }

#define TXT(s,x,y,sz,al,r,g,b) ((void(__cdecl*)(const char*,float,float,float,float,float,float,int,int,int,int,int))0x50C780)(s,x,y,1.0f,sz,sz,sz,al,r,g,b,128)
/* Player count picker: title screen and pause menu, LB/RB (or F7). */
static void picker(void){ static const uint8_t C[4][3]={{90,170,255},{90,230,90},{255,90,80},{255,215,60}}; int d,k,dir=0,show=!obj(0)||(g_paused&&G32(0x93B328)); static int f7; char t[8]; uint32_t bits=0; float y=-0.93f;
  if(!show||G32(A_CUT))return; for(d=0;d<10;d++)bits|=DEV(d,0x14); if(bits&&g_icons>=-1){ static uint32_t lb; if(bits!=lb){ lb=bits; if(g_test_log)LOG("pressed %x",bits); } }
  if(bits&0x4)dir=-1; if(bits&0x8)dir=1; k=(GetAsyncKeyState(VK_F7)&0x8000)&&G32(0x2975C24); if(k&&!f7)dir=g_count==4?-3:1; f7=k; if(dir)set_count(g_count+dir);
  TXT("Players",-0.52f,y,0.5f,0,255,255,255); for(k=1;k<=4;k++){ int on=k==g_count; wsprintfA(t,"%d",k); TXT(t,-0.29f+0.10f*k,y,on?0.8f:0.45f,0,on?C[k-1][0]:120,on?C[k-1][1]:120,on?C[k-1][2]:120); }
  if(obj(0)&&g_count>2&&(int)G32(A_NSLOT)<g_count)TXT("New players appear in the next area",0.0f,y+0.12f,0.35f,0,255,215,60);
  TXT(g_kb_on?"LB / RB  or  Q / E":"LB / RB",0.38f,y,0.35f,0,170,170,170); }
void ring_begin(void);
static void __cdecl h_overlay(void){ int i; ((void(__cdecl*)(void))0x4BAE40)(); if(!obj(0)){ if(port_dev(0)<0)for(i=2;i<4;i++){ g_join[i]=0; g_dev[i]=-1; } /* back at the title: everyone joins again */ rescue(); } picker(); g_paused=0; if(g_p3ring&&!g_a7)ring_begin(); g_p3ring=g_a7=0;
  if(g_icons>=0&&G32(0x802C54))for(i=0;i<40;i++){ char t[8]; float x=-0.875f+0.25f*(i%8),y=0.75f-0.38f*(i/8); wsprintfA(t,"%x",g_icons+i);
    ((int(__cdecl*)(float,float,float,float,float,float,int,int,int,uint32_t,int,float))0x552C10)(x,y,1.0f,0.13f,0.13f,0.13f,0,0,0,G32(G32(0x802C54)+0x2AC0)+(g_icons+i)*16,0,1.0f); TXT(t,x,y-0.2f,0.35f,0,255,255,255); } }
int view_slot(int v){ return g_vslot[v]; }
void players_state(void){ int k; for(k=0;k<8;k++){ uint32_t o=obj(k); if(o)LOG("P%d live %d human %d dev %d char %d pos %.2f %.2f %.2f hearts %d dead %d onscreen %d cam %.2f %.2f %.2f yaw %u",k+1,(G32(o+0x1FC)&0x1001)==0x1001,human(k),k<2?port_dev(k):k<4?g_dev[k]:-1,*(int16_t*)(o+0x1064),GF(o+0x5C),GF(o+0x60),GF(o+0x64),*(int8_t*)(o+0x107F),*(uint8_t*)(o+0x28B),*(uint8_t*)(o+0x288),g_mat[k&3][12],g_mat[k&3][13],g_mat[k&3][14],*(uint16_t*)(g_cam[k&3]+0x1FC)); } LOG("count %d studs %u %u of which p3 %u p4 %u total %u pause %u",g_count,G32(0x855F38),G32(0x855F48),OWN(0),OWN(1),G32(0x86E4DC),G32(0x93B328)); }
/* Loops over the human players that end after slot 1: {address of the end-of-loop constant}. */
static const uint32_t LOOPS[]={0x42B8EC,0x467620,0x4A8A7C,0x4B2FDE,0x4C8F93,0x55E395,0x596831,0x5A3420};
void players_init(const wchar_t*ini){ static const uint32_t e2=0x93D7F8,e4=0x93D800; int nl=0,j; char ia[MAX_PATH],key[4]="p1"; static const uint8_t two=2,four=4; int r[13],i=0;
  g_split_on=GetPrivateProfileIntW(L"split",L"split",0,ini); WideCharToMultiByte(CP_ACP,0,ini,-1,ia,MAX_PATH,NULL,NULL);
  for(j=0;j<4;j++){ char d[4]="P1"; d[1]=key[1]=(char)('1'+j); GetPrivateProfileStringA("names",key,d,g_name[j],sizeof g_name[j],ia); }
  g_ini=ini; g_count=GetPrivateProfileIntW(L"players",L"count",4,ini); if(g_count<1||g_count>4)g_count=4;
  g_players=GetPrivateProfileIntW(L"split",L"players",0,ini); g_min_split=GetPrivateProfileIntW(L"split",L"split_from",3,ini);
  r[i++]=hook_call(0x5603FE,0x41F940,h_party); r[i++]=hook_call(0x491DB5,0x54B0B0,h_input); r[i++]=hook_call(0x428057,0x6D9120,h_find); r[i++]=hook_call(0x4280D3,0x6D9120,h_find);
  r[i++]=hook_call(0x495B19,0x427CD0,h_leave); r[i++]=hook_call(0x42890C,0x427CD0,h_autodrop); r[i++]=hook_call(0x492575,0x40ADE0,h_camera);
  r[i++]=hook_call(0x434F50,0x416190,h_move); r[i++]=hook_call(0x4352F9,0x416190,h_move); r[i++]=hook_call(0x43590A,0x415770,h_edge); r[i++]=hook_call(0x4B6F1A,0x415770,h_edge);
  r[12]=hook_call(0x4BB17B,0x4B9110,h_hud); r[i++]=g_split_on?write_code(0x40BA26,&two,&four,1):1;
  for(j=0;j<sizeof LOOPS/sizeof*LOOPS;j++)nl+=write_code(LOOPS[j],&e2,&e4,4);
  LOG("studs: %d %d, hud tail %d",hook_code(0x46B210,"\x89\x5C\x24\x10\x85\xDB\x74\x09\x83\xFB\x01\x0F\x85\x7C\x03\x00\x00","\x83\xFB\x03\x0F\x87\x84\x03\x00\x00\x83\xE3\x01\x89\x5C\x24\x10\x90",17),hook_code(0x46B2CE,"\xE9\x41\xFF\xFF\xFF","\xE9\x3D\xFF\xFF\xFF",5),hook_call(0x4B9C6B,0x50B310,h_hudtail));
  { static const uint32_t IC[]={0x42663E,0x4266A6,0x45A794,0x45CC80,0x45CD76,0x45CE3A,0x45CFFB,0x45D21D,0x45D2E7,0x45FDCB,0x4619C3,0x477843,0x47789E,0x47B2DD,0x47B34D,0x47B5BB,0x47B62B,0x47BE0D,0x47BEF9,0x47C144,0x47CA0E,0x4850BE,0x48BED6,0x4966C7,0x496729,0x49681C,0x496880,0x497374,0x4973F4,0x49745F,0x4B9479,0x4BA26C,0x4BA48A,0x4BA4A9,0x4BA644,0x4BAA9F,0x4BAC16,0x4BB8F7,0x595072};
    int ni=0; for(j=0;j<39;j++)ni+=hook_call(IC[j],0x55B830,h_icon); LOG("portraits: %d of 39, overlay %d",ni,hook_call(0x4bbc22,0x4BAE40,h_overlay)); }
  { static const uint32_t F[]={0x4203EB,0x421A49,0x421B3C,0x4957CD,0x54B497}; int nf=0; if(GetPrivateProfileIntW(L"keyboards",L"enabled",1,ini))for(j=0;j<5;j++)nf+=hook_call(F[j],0x6D9120,h_find_any); LOG("press-any-button searches: %d of 5",nf); }
  { static const uint32_t L[]={0x416D02,0x4184A4,0x41878D,0x4189F6,0x438DF7,0x438ECC,0x4392A2,0x4DA1EF,0x4DA212,0x4DCE4F,0x4DCE6B,0x4E2A0C,0x4E2A29,0x4E40F0,0x4E410D}; int n=0; for(j=0;j<15;j++)n+=hook_call(L[j],0x46C6E0,h_loss); LOG("own studs: %d, losses %d of 15",hook_call(0x46B52E,0x560B60,h_fly),n); }
  LOG("loops widened: %d of %d",nl,(int)(sizeof LOOPS/sizeof*LOOPS));
  LOG("player hooks: %d%d%d%d %d%d%d %d%d%d%d %d hud %d",r[0],r[1],r[2],r[3],r[4],r[5],r[6],r[7],r[8],r[9],r[10],r[11],r[12]); }
