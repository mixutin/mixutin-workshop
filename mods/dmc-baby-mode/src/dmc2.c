/* Devil May Cry 2 has no automatic mode, so this plays the combos. The hook sits right after the game has turned the
 * controller or keyboard into the player's own actions, so it follows whatever controls are set and never touches menus.
 * It only presses attack, jump, lock-on, shoot and a direction: the game still decides which moves are allowed. */
#include "mod.h"
#include <math.h>
#include <stdlib.h>
static const struct { uint32_t player,yaw,input_site,input,read_site,read; } V[]={{0x1631a00,0x1632292,0x260e65,0x4c8c,0x31a2,0x38240},{0x158a330,0x158abc2,0x22de9b,0x2afe,0x4133,0x30cd0}};
#define A V[g_old]
#define PL A.player                                  /* the player. Dante, Lucia and the others share this layout */
#define F(t,o) (*(t*)(g_base+PL+(o)))
enum { NEUTRAL,PUSH,LAUNCH,LUNGE,GUN };               /* how to press the next attack: each picks another branch of the combo */
typedef struct { uint16_t held,prev,down,up; uint8_t _[0x20]; int16_t angle; uint16_t mag; } In;
static void (*o_read)(uint8_t*); static void (*o_input)(In*,void*); static Pad g_pad; static uint32_t g_rnd=2463534242u;
static int rnd(int n){ g_rnd^=g_rnd<<13; g_rnd^=g_rnd>>17; g_rnd^=g_rnd<<5; return (int)(g_rnd%(uint32_t)n); }
static void h_read(uint8_t*g){ Pad p; o_read(g); if(*(uint32_t*)(g+0x38))return; p.btn=*(uint16_t*)(g+0xc); p.lx=g[0x14]; p.ly=g[0x15]; p.rx=g[0x16]; p.ry=g[0x17]; pad_frame(&p); g_pad=p; *(uint16_t*)(g+0xc)=(uint16_t)p.btn; g[0x14]=p.lx; g[0x15]=p.ly; }
static void aim(In*in,double a){ in->angle=(int16_t)(int)(a*32768/3.14159265358979-*(int16_t*)(g_base+A.yaw)); in->mag=0x7f; }
static void combo(In*in){
  static int wait,plan,step,jump,t,air0,since; static uint32_t last; uint8_t *e=F(uint8_t*,0x4e8); float *me=&F(float,0x10),*him; double ang=0,dist=1e9,face;
  uint32_t move; int state=F(uint8_t,0x3e3),busy=(F(uint32_t,0x3e4)&0x18)!=0,air=state==2||state==5,user=in->mag>=0x28; uint16_t raw=in->held;
  if(raw&TRI)wait=24; else if(wait)wait--;
  if(!wait||F(uint8_t,0)!=1||(raw&(CRO|CIR|SQU|R1))){ step=jump=0; last=~0u; if((raw&TRI)&&(raw&R1)&&g_hold&&(++t&2))in->held&=~TRI; return; } /* the player is doing something else */
  t++; if(e){ him=(float*)(e+0x40); ang=atan2(him[0]-me[0],him[2]-me[2]); dist=sqrt((him[0]-me[0])*(him[0]-me[0])+(him[2]-me[2])*(him[2]-me[2])); }
  if(dist>4000)e=NULL; face=F(int16_t,0x102)*3.14159265358979/32768; if(!e)ang=face;
  if(!busy&&!air&&step&&last!=~0u){ step=0; last=~0u; }
  move=F(uint32_t,0x550)&0xffffff; if(!busy)move=~0u;
  if(move!=last||air!=air0){                         /* a new move just started: decide what comes after it */
    if(busy){ if(last==~0u||move!=last)step++; if(plan==LAUNCH&&!air)jump=60; }
    last=move; air0=air; { int r=rnd(100);
    if(air)plan=step>1&&r<45?LAUNCH:r<60?NEUTRAL:r<80?GUN:PUSH;
    else if(!busy)plan=e&&dist>550?LUNGE:r<50?NEUTRAL:PUSH;
    else plan=r<34?NEUTRAL:r<62?PUSH:r<78?(e?LAUNCH:PUSH):r<90?(e?LUNGE:NEUTRAL):e?GUN:PUSH; }
    since=0; } else if(++since>28)plan=NEUTRAL;            /* that branch did not come out: use the plain one */
  in->held&=~(TRI|R1|SQU|CRO);
  if(jump){ jump--; if(air)jump=0; else if(!busy){ if(jump>10)jump=10; in->mag=0; if(t&2)in->held|=CRO; return; } } /* follow a launcher into the air */
  switch(plan){
    case NEUTRAL: if(!user||busy)in->mag=0; break;
    case PUSH:    if(!user)aim(in,ang); break;
    case LAUNCH:  in->held|=R1; aim(in,face+3.14159265358979); break;
    case LUNGE:   in->held|=R1; aim(in,face); break;
    case GUN:     in->held|=R1; in->mag=0; break; }
  if(t&2)in->held|=plan==GUN&&(busy||air)?SQU:TRI;
}
static void h_input(In*in,void*raw){ uint16_t prev=in->held; o_input(in,raw);
  if(g_test&&in==(In*)(g_base+PL+0x4b0)&&(abs(g_pad.lx-128)>40||abs(g_pad.ly-128)>40)){ in->angle=(int16_t)(int)(atan2(128-g_pad.lx,128-g_pad.ly)*32768/3.14159265358979); in->mag=0x7f; } /* the test pad has no real stick */
  if(!g_on||in!=(In*)(g_base+PL+0x4b0))return; combo(in); in->prev=prev; in->down=in->held&~prev; in->up=prev&~in->held; }
static int init(void){ g_player=g_base+PL; return hook_rel32(A.input_site,A.input,h_input,(void**)&o_input)&&hook_rel32(A.read_site,A.read,h_read,(void**)&o_read); }
static void frame(Pad*p,int on){ (void)p;(void)on; }
const Game dmc2={"dmc2.exe",{0x6a2bca53,0x5ab4caa7},2,init,NULL,frame};
