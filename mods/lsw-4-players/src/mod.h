#pragma once
#define WIN32_LEAN_AND_MEAN
#define COBJMACROS
#include <windows.h>
#include <unknwn.h>
#include <stdio.h>
#include <stdint.h>
void logf_(const char *fmt, ...);
#define LOG(...) logf_(__VA_ARGS__)
extern wchar_t g_dir[MAX_PATH];
void mod_init(void);              /* runs once, after Steam has decrypted .text */
int  write_code(uint32_t va, const void *expect, const void *data, size_t n);
int  hook_call(uint32_t site, uint32_t expect_target, void *fn);  /* redirect an E8 call */

