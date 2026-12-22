#pragma once
#include "mod.h"
/* Steam build (PE 2009-10-01). Code matches GOG; these globals sit 0x20 lower than GOG. */
#define G32(a)   (*(volatile uint32_t*)(a))
#define GF(a)    (*(volatile float*)(a))
#define SLOTS    ((volatile uint32_t*)0x93D7F0)   /* GameObj*[8] */
#define A_P1     0x93D810
#define A_P2     0x93D814
#define A_NSLOT  0x93D818
#define A_CAMPTR 0x8021B4
#define A_VIEWM  0x925164   /* -> 4x4 camera matrix handed to the renderer */
#define A_DT     0x925018
#define A_CUT    0x951BE0   /* cutscene playing */
#define A_DEVICE 0x29765CC  /* IDirect3DDevice9* */
extern int g_views, g_test;
void render_init(void);
