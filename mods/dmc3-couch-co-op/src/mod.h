#pragma once
#include <windows.h>
#include <stdint.h>
#define LOG(...) logf_(__VA_ARGS__)
typedef struct { DWORD packet; WORD buttons; BYTE lt, rt; SHORT lx, ly, rx, ry; } XState;
extern uint8_t *g_base; extern wchar_t g_dir[MAX_PATH], g_ini[MAX_PATH]; extern int g_test;
void logf_(const char *, ...);
int hook_iat(const char *fn, void *repl, void **orig);
void test_init(void);
DWORD test_pad(DWORD player, XState *s);
