#include "game.h"
#include <string.h>
void test_init(void); void kb_init(const wchar_t*); void players_init(const wchar_t*);
int g_views=1,g_test=0;
void mod_init(void){ static const uint8_t sig[8]={0xa1,0xf0,0xd7,0x93,0x00,0x33,0xd2,0x3b}; wchar_t ini[MAX_PATH];
  IMAGE_NT_HEADERS32 *nt=(void*)(0x400000+((IMAGE_DOS_HEADER*)0x400000)->e_lfanew);
  int ok=nt->FileHeader.TimeDateStamp==0x4ac4a20bu&&!memcmp((void*)0x55e410,sig,8);
  LOG("exe timestamp %08lx, decrypted code match: %s",nt->FileHeader.TimeDateStamp,ok?"yes":"NO - mod disabled"); if(!ok)return;
  swprintf_s(ini,MAX_PATH,L"%s\\lsw4p.ini",g_dir);
  g_views=GetPrivateProfileIntW(L"split",L"views",1,ini); if(g_views>4)g_views=4; g_test=GetPrivateProfileIntW(L"split",L"test",0,ini);
  LOG("views %d test %d",g_views,g_test); render_init(); players_init(ini); test_init(); kb_init(ini); }
