#pragma once
#define COBJMACROS
#include <windows.h>
#include <stdint.h>
#define LOG(...) logf_(__VA_ARGS__)
/* PS2 style buttons: every game converts controller and keyboard to these before using them. */
enum { SELECT=0x100,L3=0x200,R3=0x400,START=0x800,UP=0x1000,RIGHT=0x2000,DOWN=0x4000,LEFT=0x8000,
       L2=1,R2=2,L1=4,R1=8,TRI=0x10,CIR=0x20,CRO=0x40,SQU=0x80 };
typedef struct { uint32_t btn; uint8_t lx,ly,rx,ry; } Pad;      /* sticks: 0..255, 0x7f/0x80 centre, up is 0 */
typedef struct {
  const char *exe; uint32_t stamp[2]; int id;    /* build times of the two supported versions: 2026, 2018 */
  int (*init)(void);            /* installs hooks, 0 = this build isn't supported */
  void (*set)(int on);          /* baby mode switched */
  void (*frame)(Pad *p,int on); /* once per game frame, may change the pad */
} Game;
extern uint8_t *g_base; extern wchar_t g_dir[MAX_PATH],g_ini[MAX_PATH]; extern int g_on,g_test,g_game,g_old; extern HWND g_wnd;
extern int g_hold; extern uint8_t *g_player;
void hold_repeat(Pad*p,uint32_t attack);
void logf_(const char*,...);
int write_code(uint32_t rva,const void*expect,const void*data,size_t n);
int hook_rel32(uint32_t site,uint32_t target,void*fn,void**orig);  /* call/jmp rel32 at site */
void *near_alloc(size_t n);
int redirect_rip(uint32_t rva,int dispoff,int len,uint32_t olddata,void*newdata);
int hook_iat(const char*fn,void*repl,void**orig);
void pad_frame(Pad*p); void mod_init(void); void toggle(int on);
void toast(const char*s); void toast_init(void); void toast_draw(void*swapchain);
void test_init(void); void test_pad(Pad*p); void test_present(void*swapchain); void test_early(void);
extern const Game dmc1,dmc2,dmc3;
