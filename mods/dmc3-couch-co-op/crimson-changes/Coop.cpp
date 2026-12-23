// Added by dmc3coop (Mixutin). Not part of the original DMC3 Crimson.
// Couch co-op on top of Crimson's multiplayer: name tags, bring-back, going down and reviving, health scaling, skins.
#include <chrono>
#include <string>
#include <vector>
#include <filesystem>
#include <algorithm>
#include "../ThirdParty/glm/glm.hpp"
#include "../ThirdParty/ImGui/imgui.h"
#include "Coop.hpp"
#include "Split.hpp"
#include <detours.h>
#include "Config.hpp"
#include "CrimsonConfig.hpp"
#include "Global.hpp"
#include "Actor.hpp"
#include "File.hpp"
#include "Memory.hpp"
#include "DebugDrawDX11.hpp"
#include "ImGuiExtra.hpp"
#include "CrimsonGameModes.hpp"
#include "CrimsonGameplay.hpp"
#include "Core/Macros.h"
#undef min
#undef max

void AdjustPointers(byte8* archive);
bool IsArchive(byte8* addr);
void CheckDanteUnlockedWeapons(CharacterData& queued, CharacterData& active, uint8 playerIndex, uint8 characterIndex);
void Actor_UpdateIndices();

namespace Coop {
using Clock = std::chrono::steady_clock;
static const char* INI = ".\\dmc3coop.ini";
struct Skin { std::string id, name, path; uint8 who = CHARACTER::DANTE, costume = 0; byte8* data = 0; uint32 size = 0; bool ready = false; };
struct Player { bool down = false, wake = false; float off = 0, revive = 0, hold = 0, y = 0; int look[2] = {}, worn = -1; bool menu = false; int row = 0, pick = 0, buttons = 0; float hp = 0, hpMax = 0, mp = 0, mpMax = 0, giveHp = 0, giveMp = 0; float again = 0; WORD raw = 0, nav = 0, last = 0, mute = 0; std::string status; int target = -1; bool pad = false, seen = false; std::chrono::steady_clock::time_point gone; };
static Player g_p[PLAYER_COUNT];
static std::vector<Skin> g_skins;
static bool g_enabled = false, g_dev = false;
static float g_bringBack = 4, g_reviveTime = 3, g_reviveHealth = 0.4f, g_enemyEach = 0.5f, g_bossEach = 0.6f, g_enemyDiff[5], g_bossDiff[5];

static std::string Ini(const char* s, const char* k, const char* d) { char b[256]; GetPrivateProfileStringA(s, k, d, b, sizeof b, INI); return b; }
// Text is drawn as UTF-8. An ini or a folder name comes in the Windows code page, unless someone saved the ini as UTF-8.
static std::string Utf8(const std::string& s) {
    if (s.empty() || MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, s.c_str(), -1, 0, 0)) return s;
    wchar_t w[256]; char b[1024]; return MultiByteToWideChar(CP_ACP, 0, s.c_str(), -1, w, 256) && WideCharToMultiByte(CP_UTF8, 0, w, -1, b, sizeof b, 0, 0) ? b : s;
}
static float IniF(const char* s, const char* k, float d) { auto v = Ini(s, k, ""); return v.empty() ? d : (float)atof(v.c_str()); }
static int Count() { return activeConfig.Actor.playerCount; }

static PlayerActorData* Get(int i) {
    if (i < 0 || i >= Count()) return 0;
    auto& n = GetNewActorData((uint8)i, GetPlayerData((uint8)i).activeCharacterIndex, ENTITY::MAIN);
    return reinterpret_cast<PlayerActorData*>(n.baseAddr);
}
static bool Standing(int i) { auto a = Get(i); return a && !g_p[i].down && !a->dead && a->hitPoints > 0; }
bool Enabled() { return g_enabled; }
std::string Letters() { std::string s; if (g_enabled) { for (auto& n : activeCrimsonConfig.PlayerProperties.playerName) s += n; for (auto& k : g_skins) s += k.name; } return s; }
bool IsDown(uint8 i) { return g_enabled && i < PLAYER_COUNT && g_p[i].down; }
static glm::vec3 Pos(PlayerActorData* a) { return { a->position.x, a->position.y, a->position.z }; }

static EventData* Events() { if (!InGame()) return 0; auto p = *reinterpret_cast<byte8***>(appBaseAddr + 0xC90E10); return p && p[8] ? reinterpret_cast<EventData*>(p[8]) : 0; }
bool Playing() { auto e = Events(); return g_enabled && Count() > 1 && InGame() && g_scene == SCENE::GAME && !InCutscene() && !g_inGameCutscene && e && e->event == EVENT::MAIN; }

bool Where(int i, Body& b) {
    auto a = Get(i); if (!a) return false; b.x = a->position.x; b.y = a->position.y; b.z = a->position.z; b.yaw = a->rotation / 65536.f * 6.2831853f;
    auto& t = a->lockOnData; b.lock = a->lockOn && t.targetBaseAddr60; b.tx = t.targetPosition.x; b.ty = t.targetPosition.y; b.tz = t.targetPosition.z; return true;
}
int Who(byte8* actor) { for (int i = 0; i < Count(); i++) { auto a = Get(i); if (a && (a->baseAddr == actor || reinterpret_cast<byte8*>(a) == actor || a->cloneActorBaseAddr == actor)) return i; } return -1; }

// ---- skins -----------------------------------------------------------------------------------------------------
static void FindSkins() {
    static const struct { const char *id, *name; uint8 slot; uint8 who = CHARACTER::DANTE; } own[] = {
        {"game:dmc3", "Dante", COSTUME::DANTE_DEFAULT}, {"game:dmc1", "DMC1 Dante", COSTUME::DANTE_DMC1}, {"game:coatless", "Coatless", COSTUME::DANTE_DEFAULT_NO_COAT},
        {"game:sparda", "Sparda", COSTUME::DANTE_SPARDA}, {"game:torn", "Torn coat", COSTUME::DANTE_DEFAULT_TORN}, {"game:dmc1coatless", "DMC1 coatless", COSTUME::DANTE_DMC1_NO_COAT},
        {"game:vergil", "Vergil", COSTUME::VERGIL_DEFAULT, CHARACTER::VERGIL}, {"game:vergilcoatless", "Coatless", COSTUME::VERGIL_DEFAULT_NO_COAT, CHARACTER::VERGIL}, {"game:corrupted", "Corrupted Vergil", COSTUME::VERGIL_NERO_ANGELO, CHARACTER::VERGIL} };
    // The name of the file says which of the game's costumes a skin was made from.
    static const struct { const char* file; uint8 slot; } slots[] = {
        {"pl000.pac", COSTUME::DANTE_DEFAULT}, {"pl011.pac", COSTUME::DANTE_DEFAULT_NO_COAT}, {"pl013.pac", COSTUME::DANTE_DEFAULT_TORN},
        {"pl015.pac", COSTUME::DANTE_DMC1}, {"pl016.pac", COSTUME::DANTE_DMC1_NO_COAT}, {"pl018.pac", COSTUME::DANTE_SPARDA} };
    for (auto& o : own) { Skin s; s.id = o.id; s.name = o.name; s.who = o.who; s.costume = o.slot; g_skins.push_back(s); }
    std::error_code ec;
    for (auto& d : std::filesystem::directory_iterator("skins", ec)) {
        if (!d.is_directory(ec)) continue;
        for (auto& f : slots) {
            auto p = d.path() / f.file;
            if (!std::filesystem::is_regular_file(p, ec)) continue;
            Skin s; s.id = d.path().filename().string() + "/" + f.file; s.name = Utf8(d.path().filename().string()); s.path = p.string(); s.costume = f.slot;
            for (auto& x : g_skins) if (x.name == s.name) { s.name += std::string(" (") + f.file + ")"; break; }
            g_skins.push_back(s);
        }
    }
}
// Every offset in the archive must stay inside the file, so a broken download can't crash the game later.
static bool LoadSkin(Skin& s) {
    if (s.path.empty() || s.data) return true;
    HANDLE h = CreateFileA(s.path.c_str(), GENERIC_READ, FILE_SHARE_READ, 0, OPEN_EXISTING, 0, 0); LARGE_INTEGER n = {}; DWORD got = 0; bool ok = false;
    if (h == INVALID_HANDLE_VALUE) return false;
    if (GetFileSizeEx(h, &n) && n.QuadPart > 0x100 && n.QuadPart < 64 * 1024 * 1024) {
        auto b = (byte8*)VirtualAlloc(0, (size_t)n.QuadPart, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
        if (b && ReadFile(h, b, (DWORD)n.QuadPart, &got, 0) && got == n.QuadPart && IsArchive(b)) {
            auto c = *(uint32*)(b + 4); ok = c >= 15 && c < 256;
            for (uint32 i = 0; ok && i < c; i++) if (((uint32*)(b + 8))[i] >= got) ok = false;
        }
        if (ok) { s.data = b; s.size = got; } else if (b) VirtualFree(b, 0, MEM_RELEASE);
    }
    CloseHandle(h); Log("skin %s %s", s.id.c_str(), ok ? "loaded" : "could not be used"); return ok;
}
static int FindSkin(const std::string& id) { for (int i = 0; i < (int)g_skins.size(); i++) if (g_skins[i].id == id) return i; return -1; }
// Dante's and Vergil's looks are remembered apart, so switching back and forth keeps both.
static const char* Section(uint8 who) { return who == CHARACTER::VERGIL ? "vergil_skins" : "skins"; }
static bool UseSkin(int player, int skin) {
    if (skin < 0 || skin >= (int)g_skins.size() || !LoadSkin(g_skins[skin])) return false; auto& s = g_skins[skin];
    g_p[player].look[s.who == CHARACTER::VERGIL] = skin; WritePrivateProfileStringA(Section(s.who), ("p" + std::to_string(player + 1)).c_str(), s.id.c_str(), INI); return true;
}
uint8 Costume(uint8 i, uint8 who, uint8 fallback) { if (!g_enabled || i >= PLAYER_COUNT || g_skins.empty()) return fallback; int n = g_p[i].look[who == CHARACTER::VERGIL]; g_p[i].worn = n; return g_skins[n].costume; }
byte8* SkinFile(uint8 i, uint32 index) {
    if (!g_enabled || i >= PLAYER_COUNT || g_skins.empty()) return 0;
    auto& s = g_skins[g_p[i].look[0]]; if (!s.data || index >= *(uint32*)(s.data + 4)) return 0;
    if (!s.ready) { // needs the running game, so not while loading
        // The game keeps a texture as its distance from the start of its own memory block, in 32 bits: a skin has to sit after that block.
        s.ready = true; auto m = AllocEx(s.size, reinterpret_cast<offset_t>(Memory_main + MEMORY_SIZE_ALL), 0xFFFF0000);
        if (m) memcpy(m, s.data, s.size); else Log("no room for skin %s", s.id.c_str());
        VirtualFree(s.data, 0, MEM_RELEASE); s.data = m; if (!m) return 0; AdjustPointers(m);
    }
    auto off = ((uint32*)(s.data + 8))[index]; return off ? s.data + off : 0;
}

// ---- settings --------------------------------------------------------------------------------------------------
static void SetCount(int n) { n = std::clamp(n, 1, (int)PLAYER_COUNT); activeConfig.Actor.playerCount = queuedConfig.Actor.playerCount = (uint8)n; }
static void HookItems();
void Init() {
    static const char *color[] = { "#4C8DFF", "#3CC65A", "#FF5A45", "#FFCF3A" }, *skin[] = { "game:dmc3", "game:dmc1", "game:coatless", "game:sparda" }, *diff[] = { "easy", "normal", "hard", "very_hard", "dante_must_die" };
    static const float def[] = { 80, 100, 115, 130, 150 };
    g_enabled = GetPrivateProfileIntA("coop", "enabled", 1, INI) != 0; if (!g_enabled) return;
    if (activeCrimsonConfig.Onboarding.welcomeStage < 4) { // first start: the game's own rules, no setup screens
        CrimsonGameModes::SetGameModePreset(GAMEMODEPRESETS::VANILLA, false); // only pick it: Crimson's startup switches things on, in the right order
        activeCrimsonConfig.Onboarding.welcomeStage = queuedCrimsonConfig.Onboarding.welcomeStage = 4;
        activeConfig.welcome = queuedConfig.welcome = false;
        SaveConfig(); SaveConfigGameplay();
    }
    FindSkins();
    activeConfig.Actor.enable = queuedConfig.Actor.enable = true;
    SetCount(GetPrivateProfileIntA("coop", "players", 2, INI));
    for (int i = 0; i < PLAYER_COUNT; i++) {
        auto k = "p" + std::to_string(i + 1); unsigned c = 0xffffff; auto name = Utf8(Ini("names", k.c_str(), ("P" + std::to_string(i + 1)).c_str()));
        sscanf_s(Ini("colors", k.c_str(), color[i]).c_str(), "#%x", &c);
        for (auto cfg : { &activeCrimsonConfig, &queuedCrimsonConfig }) {
            cfg->PlayerProperties.playerName[i] = name; auto q = cfg->PlayerProperties.playerColor[i];
            q[0] = c >> 16 & 255; q[1] = c >> 8 & 255; q[2] = c & 255; q[3] = 255;
        }
        for (uint8 who : { CHARACTER::DANTE, CHARACTER::VERGIL }) {
            auto def = who == CHARACTER::VERGIL ? "game:vergil" : skin[i]; int s = FindSkin(Ini(Section(who), k.c_str(), def)); if (s < 0 || g_skins[s].who != who || !LoadSkin(g_skins[s])) s = FindSkin(def);
            g_p[i].look[who == CHARACTER::VERGIL] = std::max(0, s);
        }
        auto b = Ini("buttons", k.c_str(), "both"); g_p[i].buttons = b == "xbox" ? 1 : b == "playstation" ? 2 : 0;
    }
    for (auto cfg : { &activeCrimsonConfig, &queuedCrimsonConfig }) { cfg->MultiplayerBarsWorldSpace.show = false; cfg->Camera.multiplayerCamera = true; cfg->Camera.distance = 2; }
    activeCrimsonGameplay.Gameplay.General.multiplayerDamageScaling = queuedCrimsonGameplay.Gameplay.General.multiplayerDamageScaling = false;
    g_bringBack = IniF("camera", "bring_back", 4); g_reviveTime = std::max(0.5f, IniF("revive", "seconds", 3)); g_reviveHealth = std::clamp(IniF("revive", "health", 40), 5.f, 100.f) / 100;
    g_enemyEach = std::max(0.f, IniF("health", "enemy_per_player", 50)) / 100; g_bossEach = std::max(0.f, IniF("health", "boss_per_player", 60)) / 100;
    for (int i = 0; i < 5; i++) { g_enemyDiff[i] = std::max(10.f, IniF("enemy_health", diff[i], def[i])) / 100; g_bossDiff[i] = std::max(10.f, IniF("boss_health", diff[i], def[i])) / 100; }
    g_dev = GetPrivateProfileIntA("test", "background", 0, INI) != 0; if (g_dev) activeConfig.forceWindowFocus = queuedConfig.forceWindowFocus = true;
    Split::Init(GetPrivateProfileIntA("camera", "split_screen", 0, INI) != 0, GetPrivateProfileIntA("test", "background", 0, INI) != 0);
    HookItems();
    Log("co-op ready, %d players, %d skins", Count(), (int)g_skins.size());
}

// ---- health ----------------------------------------------------------------------------------------------------
float PlayerDamage(PlayerActorData& a, int i, float damage) {
    if (!g_enabled || Count() < 2 || i < 0 || i >= Count()) return damage;
    if (g_p[i].down) return 0;
    if (damage < a.hitPoints) return damage;
    for (int k = 0; k < Count(); k++) if (k != i && Standing(k)) { g_p[i].down = true; g_p[i].revive = 0; Log("player %d is down", i + 1); return std::max(0.f, a.hitPoints - 1); }
    return damage; // nobody left: the game's own game over
}
static bool Boss(uint32 e) { return e == ENEMY::GIGAPEDE || (e >= ENEMY::CERBERUS && e <= ENEMY::ARKHAM_LEECHES) || e == ENEMY::LADY || e == ENEMY::VERGIL || e == ENEMY::LEVIATHAN_HEART || e == ENEMY::JESTER; }
static float g_strong = 1; // test mode only: hit harder, to reach a fight's end
static bool g_plain = false; // test mode only: scaling off, to compare
static float Tough(bool boss) { // how many times their normal health enemies have right now
    if (!g_enabled || Count() < 2 || g_plain) return 1;
    auto d = std::min<uint32>(reinterpret_cast<SessionData*>(appBaseAddr + 0xC8F250)->difficultyMode, 4);
    return (boss ? g_bossDiff : g_enemyDiff)[d] * (1 + (boss ? g_bossEach : g_enemyEach) * (Count() - 1));
}
float EnemyDamage(byte8* addr, float damage) {
    if (!g_enabled || Count() < 2) return damage;
    auto pool = *reinterpret_cast<byte8***>(appBaseAddr + 0xC90E28); bool boss = false;
    if (pool && pool[8]) for (auto& m : reinterpret_cast<EnemyVectorData*>(pool[8])->metadata) if (m.baseAddr && addr >= m.baseAddr && addr < m.baseAddr + sizeof(EnemyActorData)) { boss = Boss(reinterpret_cast<EnemyActorData*>(m.baseAddr)->enemy); break; }
    auto scaled = damage / Tough(boss) * g_strong;
    if (g_dev && damage > 0) Log("hit on %s %.1f -> %.1f", boss ? "boss" : "enemy", damage, scaled);
    return scaled;
}

// ---- every frame -----------------------------------------------------------------------------------------------
static bool ToScreen(glm::vec3 p, ImVec2& out) { // with the matrix this frame was drawn with; Crimson's own version is a frame behind and has another zoom
    auto v = *reinterpret_cast<float**>(appBaseAddr + 0xCF2330); auto z = ImGui::GetIO().DisplaySize; out = { -1, -1 }; if (!v) return false; auto m = v + 0x40; float e[3];
    for (int i = 0; i < 3; i++) e[i] = p.x * m[i] + p.y * m[4 + i] + p.z * m[8 + i] + m[12 + i];
    float w = std::max(1.f, fabsf(e[2])); out = { z.x / 2 + z.y / 2 * v[5] * e[0] / w, z.y / 2 + z.y / 2 * v[5] * e[1] / w }; return e[2] > 0;
}
// Over the head of the body that is drawn: the player's own position leaps by half their height in one frame when they jump.
// The height is smoothed over about 40 ms, because poses can change just as suddenly on landing.
static glm::vec3 Head(int i) {
    static float high[PLAYER_COUNT] = {}; static int seen[PLAYER_COUNT] = {}; auto a = Get(i); auto p = Pos(a) + glm::vec3(0, 215, 0); auto n = a->activeModelIndexMirror;
    if (auto b = n < 6 ? reinterpret_cast<float*>(a->newModelData[n].bonesMatrixesPtr) : 0) { glm::vec3 hip(b[44], b[45], b[46]); if (glm::distance(hip, Pos(a)) < 400) p = hip + glm::vec3(0, 105, 0); }
    int now = ImGui::GetFrameCount(); if (seen[i] != now) { high[i] = now - seen[i] > 5 || fabsf(p.y - high[i]) > 300 ? p.y : high[i] + (p.y - high[i]) * (1 - expf(-25 * std::min(ImGui::GetIO().DeltaTime, 0.1f))); seen[i] = now; }
    p.y = high[i]; return p;
}
static bool Visible(int i) { if (Split::Active()) return true;  ImVec2 s; auto a = Get(i); auto z = ImGui::GetIO().DisplaySize; return a && ToScreen(Pos(a) + glm::vec3(0, 90, 0), s) && s.x > 0 && s.y > 0 && s.x < z.x && s.y < z.y; }
static void MoveTo(int i, int to, float gap = 60) {
    auto a = Get(i), b = Get(to); if (!a || !b) return; float side = (i - to) * gap;
    a->position.x = b->position.x + side; a->position.y = b->position.y + 20; a->position.z = b->position.z + side;
}
void FilterPad(DWORD i, XINPUT_STATE* s) {
    if (!g_enabled || i >= PLAYER_COUNT || !s) return; auto& p = g_p[i]; if (!p.pad) { if (p.seen) Log("player %d's controller is back", (int)i + 1); p.pad = p.seen = true; } p.raw = s->Gamepad.wButtons; { auto& g = s->Gamepad; const int far_ = 18000; p.nav = p.raw | (g.sThumbLY > far_ ? XINPUT_GAMEPAD_DPAD_UP : g.sThumbLY < -far_ ? XINPUT_GAMEPAD_DPAD_DOWN : g.sThumbLX > far_ ? XINPUT_GAMEPAD_DPAD_RIGHT : g.sThumbLX < -far_ ? XINPUT_GAMEPAD_DPAD_LEFT : 0); }
    p.mute &= p.raw; Split::Stick(i, s->Gamepad.sThumbRX, s->Gamepad.sThumbRY, (p.raw & XINPUT_GAMEPAD_RIGHT_THUMB) != 0);
    s->Gamepad.wButtons &= ~p.mute; // the button that closed the menu does nothing in the game until it has been let go
    if (p.menu || p.down) { auto start = p.menu ? 0 : s->Gamepad.wButtons & XINPUT_GAMEPAD_START; memset(&s->Gamepad, 0, sizeof s->Gamepad); s->Gamepad.wButtons = (WORD)start; }
    else if (p.target >= 0) s->Gamepad.wButtons &= ~XINPUT_GAMEPAD_B; // B is reviving right now, not the style move
}
void LostPad(DWORD i) {
    if (!g_enabled || i >= PLAYER_COUNT) return; auto& p = g_p[i]; if (!p.pad && p.gone != Clock::time_point()) return;
    if (p.pad) Log("player %d's controller is gone", (int)i + 1);
    p.pad = p.menu = false; p.status.clear(); p.gone = Clock::now(); p.raw = p.nav = p.last = p.mute = 0; p.hold = 0; Split::Stick(i, 0, 0, false);
}
// Missions 18 and 19 and the credits move the camera in their own way: one picture for everyone there.
static bool SplitHere() {
    auto a = Get(0); auto pool = *reinterpret_cast<byte8***>(appBaseAddr + 0xC90E10); if (!a || !pool || !pool[12]) return false;
    return a->mode != ACTOR_MODE::MISSION_18 && a->mode != ACTOR_MODE::MISSION_19 && !(reinterpret_cast<SessionData*>(appBaseAddr + 0xC8F250)->mission == 20 && reinterpret_cast<NextEventData*>(pool[12])->room == 12);
}
// ---- the menu ----------------------------------------------------------------------------------------------------
enum { WHO, LOOK, COLOUR, BUTTONS, FRIEND, PLAYERS, CAMERA };
struct Option { std::string name; int value; bool now; ImU32 color = 0; };
static const struct { const char* name; uint32 rgb; } g_colors[] = { {"Blue", 0x4C8DFF}, {"Green", 0x3CC65A}, {"Red", 0xFF5A45}, {"Yellow", 0xFFCF3A}, {"Orange", 0xFF9130}, {"Purple", 0xA06BFF},
    {"Pink", 0xFF7AC8}, {"Cyan", 0x35D6E6}, {"Lime", 0xB4E63C}, {"White", 0xF2F2F2}, {"Grey", 0x9AA4B2}, {"Brown", 0xC08A5A} };
static uint32 Rgb(int i) { auto c = activeCrimsonConfig.PlayerProperties.playerColor[i]; return c[0] << 16 | c[1] << 8 | c[2]; }
static void SetColor(int i, uint32 c) { for (auto cfg : { &activeCrimsonConfig, &queuedCrimsonConfig }) { auto q = cfg->PlayerProperties.playerColor[i]; q[0] = c >> 16 & 255; q[1] = c >> 8 & 255; q[2] = c & 255; q[3] = 255; } }
// The character lives in Crimson's own settings, the same place its overlay changes. It copies them in at every new room.
static uint8 Chosen(int i) { return GetQueuedCharacterData((uint8)i, GetPlayerData((uint8)i).characterIndex, ENTITY::MAIN).character; }
static void SetCharacter(int i, uint8 who) {
    uint8 c = GetPlayerData((uint8)i).characterIndex;
    for (uint8 e : { ENTITY::MAIN, ENTITY::CLONE }) { auto& q = GetQueuedCharacterData((uint8)i, c, e); ApplyDefaultCharacterData(q, who, (uint8)i, c); auto spare = q; CheckDanteUnlockedWeapons(q, spare, (uint8)i, c); }
    Actor_UpdateIndices(); SaveConfig(); Log("player %d will be %s", i + 1, who == CHARACTER::VERGIL ? "Vergil" : "Dante");
}
static std::vector<Option> Options(int i, int row) {
    std::vector<Option> o; auto& p = g_p[i]; int who = Chosen(i);
    if (row == WHO) { o.push_back({ "Dante", CHARACTER::DANTE, who == CHARACTER::DANTE }); o.push_back({ "Vergil", CHARACTER::VERGIL, who == CHARACTER::VERGIL }); }
    if (row == LOOK) for (int n = 0; n < (int)g_skins.size(); n++) if (g_skins[n].who == who) o.push_back({ g_skins[n].name, n, p.look[who == CHARACTER::VERGIL] == n });
    if (row == COLOUR) { uint32 now = Rgb(i); bool own = true; for (auto& c : g_colors) { own &= c.rgb != now; o.push_back({ c.name, (int)c.rgb, c.rgb == now, IM_COL32(c.rgb >> 16, c.rgb >> 8 & 255, c.rgb & 255, 255) }); } if (own) o.insert(o.begin(), { "Your own", (int)now, true, IM_COL32(now >> 16, now >> 8 & 255, now & 255, 255) }); }
    if (row == BUTTONS) for (int n = 0; n < 3; n++) o.push_back({ n == 0 ? "Both" : n == 1 ? "Xbox" : "PlayStation", n, p.buttons == n });
    if (row == PLAYERS) for (int n = 2; n <= (int)PLAYER_COUNT; n++) o.push_back({ std::to_string(n) + " players", n, Count() == n });
    if (row == CAMERA) { o.push_back({ "Shared camera", 0, !Split::Wanted() }); o.push_back({ "Split screen", 1, Split::Wanted() }); }
    return o;
}
static int Current(const std::vector<Option>& o) { for (int n = 0; n < (int)o.size(); n++) if (o[n].now) return n; return 0; }
static void Use(int i, int row, const Option& o) {
    auto& p = g_p[i]; auto key = "p" + std::to_string(i + 1); auto a = Get(i);
    if (row == WHO && !o.now) SetCharacter(i, (uint8)o.value);
    if (row == LOOK) p.status = !UseSkin(i, o.value) ? "That look's file can't be used" : "";
    if (row == COLOUR) { char h[16]; sprintf_s(h, "#%06X", o.value); SetColor(i, o.value); WritePrivateProfileStringA("colors", key.c_str(), h, INI); }
    if (row == BUTTONS) { p.buttons = o.value; WritePrivateProfileStringA("buttons", key.c_str(), o.value == 1 ? "xbox" : o.value == 2 ? "playstation" : "both", INI); }
    if (row == PLAYERS && !o.now) { int before = Count(); SetCount(o.value); WritePrivateProfileStringA("coop", "players", std::to_string(Count()).c_str(), INI); p.status = o.value > before ? "New players join in the next room" : ""; }
    if (row == CAMERA) { Split::Want(o.value != 0); WritePrivateProfileStringA("camera", "split_screen", o.value ? "1" : "0", INI); p.status = o.value && !SplitHere() ? "Split screen starts after this part" : ""; }
}
// What this player still waits for, or nothing.
static std::string Coming(int i) {
    auto& p = g_p[i]; auto a = Get(i); int who = Chosen(i), look = p.look[who == CHARACTER::VERGIL]; if (!a || (who != CHARACTER::DANTE && who != CHARACTER::VERGIL)) return "";
    if (a->character != who) return std::string("You're ") + (who == CHARACTER::VERGIL ? "Vergil" : "Dante") + " from the next room"; return p.worn >= 0 && p.worn != look ? "New look from the next room" : "";
}
static void Close(int i) { auto& p = g_p[i]; p.menu = false; p.mute = p.raw; p.status.clear(); }
static void Menu(int i, float dt) {
    auto& p = g_p[i]; const WORD arrows = XINPUT_GAMEPAD_DPAD_UP | XINPUT_GAMEPAD_DPAD_DOWN | XINPUT_GAMEPAD_DPAD_LEFT | XINPUT_GAMEPAD_DPAD_RIGHT; WORD now = p.nav, hit = now & ~p.last; p.last = now;
    if (!p.menu) { p.hold = p.raw == XINPUT_GAMEPAD_BACK && !p.mute && !p.down ? p.hold + dt : 0; if (p.hold > 0.6f) { p.menu = true; p.hold = p.again = 0; p.row = WHO; p.status.clear(); p.pick = Current(Options(i, p.row)); } return; }
    if (now & arrows) { if ((p.again += dt) > 0.45f) { p.again -= 0.12f; hit |= now & arrows; } } else p.again = 0;
    int rows = i == 0 ? CAMERA + 1 : FRIEND + 1, step = (hit & XINPUT_GAMEPAD_DPAD_DOWN ? 1 : 0) - (hit & XINPUT_GAMEPAD_DPAD_UP ? 1 : 0), dir = (hit & XINPUT_GAMEPAD_DPAD_RIGHT ? 1 : 0) - (hit & XINPUT_GAMEPAD_DPAD_LEFT ? 1 : 0);
    if (step) { p.row = (p.row + step + rows) % rows; p.pick = Current(Options(i, p.row)); p.status.clear(); return; }
    auto o = Options(i, p.row); int n = (int)o.size(); if (dir && n) p.pick = (p.pick + dir + n) % n;
    if (hit & XINPUT_GAMEPAD_A) {
        if (p.row == FRIEND) { int to = -1; for (int k = 0; k < Count() && to < 0; k++) if (k != i && Standing(k)) to = k; if (to < 0) p.status = "Nobody is standing right now"; else { MoveTo(i, to); Close(i); return; } }
        else if (p.pick < n) Use(i, p.row, o[p.pick]);
    }
    if (hit & (XINPUT_GAMEPAD_B | XINPUT_GAMEPAD_BACK)) Close(i);
}
// ---- items and upgrades ----------------------------------------------------------------------------------------
// The game gives these to player 1 only. Here everyone who is standing gets the same.
static bool (__fastcall* o_pick)(byte8* orb, uint32 mode); static int (__fastcall* o_ask)(byte8* menu); static void (__fastcall* o_use)(byte8* menu);
static bool Sharing() { return g_enabled && Count() > 1; }
static bool Hurt(int i) { auto a = Get(i); return a && Standing(i) && a->hitPoints < a->maxHitPoints; }
static bool __fastcall Pick(byte8* orb, uint32 mode) { // green orbs are 10 to 12, white ones 13 to 15
    uint8 item = reinterpret_cast<uint8*>(orb)[0x60]; auto one = Get(0); if (!Sharing() || (uint8)mode || !one || item < 10 || item > 15) return o_pick(orb, mode);
    if (item > 12) { bool ok = o_pick(orb, mode); static const float magic[] = { 1000, 3000, 5000 }; if (ok) for (int i = 1; i < Count(); i++) if (auto a = Get(i); a && Standing(i)) a->magicPoints = std::min(a->maxMagicPoints, a->magicPoints + magic[item - 13]); return ok; }
    float had = one->hitPoints; bool others = false; for (int i = 1; i < Count(); i++) others |= Hurt(i);
    bool full = others && had >= one->maxHitPoints; if (full) one->hitPoints = had - 1; // player 1 is full: the orb would only turn into red orbs
    bool ok = o_pick(orb, mode); if ((full && !ok) || one->dead) one->hitPoints = had;
    for (int i = 0; i < Count(); i++) if (auto a = Get(i)) a->hitPoints = std::min(a->hitPoints, a->maxHitPoints); // Crimson heals the others past their maximum
    return ok;
}
// In the item screen: 0 small Vital Star, 1 large one, 2 Devil Star. The players are not in the level meanwhile, so it reaches them right after.
static uint32 Star(byte8* menu) { auto n = *reinterpret_cast<int*>(menu + 0x4148) + *reinterpret_cast<int*>(menu + 0x411C); return *reinterpret_cast<uint32*>(menu + 0x4124 + n * 4); }
static int __fastcall Ask(byte8* menu) { // "you don't need this" only when nobody does
    uint32 star = Star(menu); if (!Sharing() || star > 2) return o_ask(menu);
    auto now = reinterpret_cast<float*>(*reinterpret_cast<byte8**>(menu + 0x4110) + (star == 2 ? 0xC0 : 0xB8)); bool others = false;
    for (int i = 1; i < Count(); i++) { auto& p = g_p[i]; others |= !p.down && p.hp > 0 && (star == 2 ? p.mp + p.giveMp < p.mpMax : p.hp + p.giveHp < p.hpMax); }
    float had = now[0]; bool full = others && had == now[1] && had > 0; if (full) now[0] = had - 1; int r = o_ask(menu); if (full) now[0] = had; return r;
}
static void __fastcall UseItem(byte8* menu) {
    uint32 star = Star(menu); static const uint8 item[] = { ITEM::VITAL_STAR_SMALL, ITEM::VITAL_STAR_LARGE, ITEM::DEVIL_STAR }; auto count = *reinterpret_cast<uint8**>(menu + 0x4110) + 0xC;
    uint8 had = star < 3 ? count[item[star]] : 0; o_use(menu); if (!Sharing() || star > 2 || count[item[star]] >= had) return;
    for (int i = 1; i < Count(); i++) { auto& p = g_p[i]; if (p.down || p.hp <= 0) continue; if (star == 2) p.giveMp = p.mpMax; else p.giveHp = star ? p.hpMax : std::min(p.hpMax, p.giveHp + 3000); }
}
static void Share() {
    if (!Sharing()) return; float hp = 0, mp = 0;
    auto each = [](auto f) { for (uint8 i = 0; i < Count(); i++) for (uint8 c = 0; c < CHARACTER_COUNT; c++) for (uint8 e = 0; e < ENTITY_COUNT; e++) if (auto b = GetNewActorData(i, c, e).baseAddr) f(*reinterpret_cast<PlayerActorData*>(b)); };
    each([&](PlayerActorData& a) { hp = std::max(hp, a.maxHitPoints); mp = std::max(mp, a.maxMagicPoints); });
    each([&](PlayerActorData& a) { // four Blue Orb Fragments, or a new Devil Trigger: the same maximum for everyone
        if (a.maxHitPoints < hp) { Log("player %d now has %.0f health", a.newPlayerIndex + 1, hp); a.maxHitPoints = hp; if (!a.dead && a.hitPoints > 0) a.hitPoints = hp; }
        if (a.maxMagicPoints < mp) { a.maxMagicPoints = mp; if (!a.dead) a.magicPoints = mp; }
    });
    for (int i = 0; i < Count(); i++) {
        auto a = Get(i); auto& p = g_p[i]; if (!a) continue;
        if (Standing(i)) { a->hitPoints = std::min(a->maxHitPoints, a->hitPoints + p.giveHp); a->magicPoints = std::min(a->maxMagicPoints, a->magicPoints + p.giveMp); }
        p.giveHp = p.giveMp = 0; p.hp = a->hitPoints; p.hpMax = a->maxHitPoints; p.mp = a->magicPoints; p.mpMax = a->maxMagicPoints;
    }
}
static void HookItems() {
    o_pick = reinterpret_cast<decltype(o_pick)>(appBaseAddr + 0x1B6910); o_ask = reinterpret_cast<decltype(o_ask)>(appBaseAddr + 0x2AF550); o_use = reinterpret_cast<decltype(o_use)>(appBaseAddr + 0x2AFFC0);
    DetourTransactionBegin(); DetourUpdateThread(GetCurrentThread()); DetourAttach((void**)&o_pick, Pick); DetourAttach((void**)&o_ask, Ask); DetourAttach((void**)&o_use, UseItem); if (auto r = DetourTransactionCommit()) Log("sharing items could not start (%ld)", r);
}

// Only with [test] background=1: commands in dmc3coop.dev, and a status line every two seconds.
static void CerberusHits() {
    static float last = 0; auto pool = *reinterpret_cast<byte8***>(appBaseAddr + 0xC90E28); if (!InGame() || !pool || !pool[8]) return;
    for (auto& m : reinterpret_cast<EnemyVectorData*>(pool[8])->metadata) if (m.baseAddr) { auto& n = *reinterpret_cast<EnemyActorData*>(m.baseAddr); if (n.baseAddr && n.enemy == ENEMY::CERBERUS) { float h = n.hitPointsCerberusTotal; if (h < last) Log("cerberus took %.1f, has %.0f (damage x%.3f)", last - h, h, g_cerbDamageValue); last = h; } }
}
static void Dev(float dt) {
    static float t = 0; if (!g_dev) return;
    if (FILE* f = 0; !fopen_s(&f, "dmc3coop.dev", "r") && f) {
        char l[128]; int p; float x, y;
        while (fgets(l, sizeof l, f)) {
            if (sscanf_s(l, "hp %d %f", &p, &x) == 2) { if (auto a = Get(p)) a->hitPoints = x; }
            else if (sscanf_s(l, "hit %d %f", &p, &x) == 2) { if (auto a = Get(p)) a->hitPoints -= PlayerDamage(*a, p, x); }
            else if (sscanf_s(l, "move %d %f %f", &p, &x, &y) == 3) { if (auto a = Get(p)) { a->position.x += x; a->position.z += y; } }
            else if (sscanf_s(l, "to %d %f", &p, &x) == 2) MoveTo(p, (int)x);
            else if (sscanf_s(l, "diff %d", &p) == 1) reinterpret_cast<SessionData*>(appBaseAddr + 0xC8F250)->difficultyMode = p;
            else if (sscanf_s(l, "views %d", &p) == 1) Split::Force(p);
            else if (sscanf_s(l, "fx %d", &p) == 1) Split::Fx(p);
            else if (sscanf_s(l, "split %d", &p) == 1) Split::Want(p != 0);
            else if (sscanf_s(l, "strong %d", &p) == 1) g_strong = (float)p;
            else if (sscanf_s(l, "plain %d", &p) == 1) g_plain = p != 0;
            else if (sscanf_s(l, "lift %d %f", &p, &x) == 2) { if (auto a = Get(p)) a->position.y += x; }
            else if (sscanf_s(l, "room %d", &p) == 1) { int at = 0, flag = 0; sscanf_s(l, "room %d %d %d", &p, &at, &flag); if (flag) if (auto f = *reinterpret_cast<byte8***>(appBaseAddr + 0xC90E30); f && f[1]) reinterpret_cast<byte32*>(f[1])[20] = flag; if (auto e = Events()) { if (auto pool = *reinterpret_cast<byte8***>(appBaseAddr + 0xC90E10); pool[12]) { auto& n = *reinterpret_cast<NextEventData*>(pool[12]); n.room = (uint16)p; n.position = (uint16)at; e->event = EVENT::TELEPORT; } } }
            else if (sscanf_s(l, "mission %d", &p) == 1) reinterpret_cast<SessionData*>(appBaseAddr + 0xC8F250)->mission = p;
            Log("dev %s", l);
        }
        fclose(f); remove("dmc3coop.dev");
    }
    if ((t += dt) < 0.5f) return; t = 0; auto e = Events(); auto& s = *reinterpret_cast<SessionData*>(appBaseAddr + 0xC8F250);
    Log("state scene %u event %d room %d mission %u diff %u playing %d players %d mpcam %d cut %d ghosts %d", (uint32)g_scene, e ? (int)e->event : -1, e ? (int)e->room : -1, (uint32)s.mission, (uint32)s.difficultyMode, Playing(), Count(), g_isMPCamActive, InGame() && InCutscene(), Split::Ghosts());
    for (int i = 0; i < Count(); i++) if (auto a = InGame() ? Get(i) : 0) Log(" p%d hp %.0f/%.0f mp %.0f pos %.0f %.0f %.0f down %d dead %d vis %d off %.1f costume %u act %u yaw %.0f split %d who %u menu %d buttons %04x", i + 1, a->hitPoints, a->maxHitPoints, a->magicPoints, a->position.x, a->position.y, a->position.z, g_p[i].down, (int)a->dead, Visible(i), g_p[i].off, (uint32)a->costume, (uint32)a->eventData[0].event, Split::Yaw(i), Split::Active(), (uint32)a->character, g_p[i].menu, (uint32)g_p[i].raw);
    if (auto pool = *reinterpret_cast<byte8***>(appBaseAddr + 0xC90E28); InGame() && pool && pool[8]) for (auto& m : reinterpret_cast<EnemyVectorData*>(pool[8])->metadata) if (m.baseAddr) { auto& n = *reinterpret_cast<EnemyActorData*>(m.baseAddr); if (n.baseAddr) Log("  enemy %u at %.0f %.0f %.0f", (uint32)n.enemy, n.position.x, n.position.y, n.position.z); }
}
float EnemyHealth() { return Tough(false); }
float BossHealth() { return Tough(true); }
static int g_room = -1;
void Tick() {
    static auto last = Clock::now(); auto t = Clock::now(); float dt = std::min(0.1f, std::chrono::duration<float>(t - last).count()); last = t;
    if (!g_enabled) return;
    g_cerbDamageValue = activeCrimsonGameplay.Cheats.Damage.enemyReceivedDmgMult / Tough(true) * g_strong; // Cerberus takes damage its own way
    if (g_dev) CerberusHits();
    Dev(dt); queuedConfig.Actor.enable = true; // the original-rules preset turns the extra players off
    if (!Events()) g_room = -1;
    if (!InGame() || g_scene != SCENE::GAME) { for (auto& p : g_p) { p.wake |= p.down; p.down = p.menu = false; p.off = p.revive = 0; p.target = -1; } return; }
    Split::Tick(Count(), dt, Playing() && SplitHere());
    if (!Playing()) { for (auto& p : g_p) { p.off = 0; p.target = -1; p.menu = false; } return; }
    Share();
    static float fresh = 0; static int g_was = -1; static glm::vec3 g_spot(0); // some rooms start on a ledge: the others are placed beside player 1 and can fall off
    if (auto e = Events(); e->room != g_room) { // a pause looks like leaving the room, but then player 1 is still in the same spot
        auto one = Get(0); if (e->room != g_was || !one || glm::distance(Pos(one), g_spot) > 50) fresh = 2.5f; g_room = g_was = e->room;
    }
    if (auto one = Get(0)) g_spot = Pos(one);
    if ((fresh -= dt) > 0) if (auto one = Get(0); one && one->state & STATE::ON_FLOOR) for (int i = 1; i < Count(); i++) if (auto a = Get(i); a && a->position.y < one->position.y - 120) { MoveTo(i, 0, 12); }
    for (int i = 0; i < Count(); i++) if (auto a = Get(i); a && g_p[i].wake) { g_p[i].wake = false; if (!a->dead) a->hitPoints = std::max(a->hitPoints, a->maxHitPoints * g_reviveHealth); } // down when a scene or new room began: up again after it
    int anchor = -1; for (int i = 0; i < Count() && anchor < 0; i++) if (Standing(i) && Visible(i)) anchor = i;
    for (int i = 0; i < Count(); i++) if (anchor < 0 && Standing(i)) anchor = i;
    for (int i = 0; i < Count(); i++) {
        auto& p = g_p[i]; auto a = Get(i); Menu(i, dt); if (!a) continue;
        bool gone = !Visible(i); // in split screen being far apart is fine: only fetch someone who keeps falling or left the level
        if (Split::Active() && anchor >= 0) { auto b = Get(anchor); float up = a->position.y - b->position.y; gone = (p.y - a->position.y > 100 * dt && up < -700) || !(fabsf(up) < 8000) || !(glm::distance(Pos(a), Pos(b)) < 30000); if (gone) p.off += dt; }
        p.y = a->position.y;
        if (g_bringBack > 0 && anchor >= 0 && anchor != i && gone) { if ((p.off += dt) >= g_bringBack) { MoveTo(i, anchor); p.off = 0; } } else p.off = 0;
        p.target = -1;
    }
    // Everyone down: the game only ends a mission when player 1 dies, so tell it to.
    static float wiped = 0; bool anyone = false, known = false;
    for (int i = 0; i < Count(); i++) { known |= Get(i) != 0; anyone |= Standing(i); }
    if (known && !anyone) { if ((wiped += dt) > 2.0f) { wiped = 0; for (auto& p : g_p) { p.down = false; p.revive = 0; } if (auto e = Events()) e->event = EVENT::DEATH; Log("everyone is down"); } return; }
    wiped = 0;
    for (int i = 0; i < Count(); i++) if (auto a = Get(i)) if (a->dead && anyone) g_p[i].down = true; // still lying there after a continue
    for (int d = 0; d < Count(); d++) {
        auto& p = g_p[d]; auto a = Get(d); if (!p.down || !a) continue; bool helped = false;
        for (int i = 0; i < Count(); i++) { auto b = Get(i); if (i == d || !Standing(i) || g_p[i].menu || !b || glm::distance(Pos(a), Pos(b)) > 260) continue; g_p[i].target = d; if (g_p[i].raw & XINPUT_GAMEPAD_B) helped = true; }
        p.revive = helped ? p.revive + dt : std::max(0.f, p.revive - dt);
        if (p.revive >= g_reviveTime) { p.down = false; p.revive = 0; if (a->dead) CrimsonGameplay::RevivePlayer((uint8)d, true); a->hitPoints = a->maxHitPoints * g_reviveHealth; Log("player %d is back up", d + 1); }
    }
}

// ---- drawing ---------------------------------------------------------------------------------------------------
static void Text(ImDrawList* l, ImVec2 c, float size, ImU32 col, const char* s) {
    auto f = UI::g_ImGuiFont_RussoOne256; auto w = f->CalcTextSizeA(size, FLT_MAX, 0, s).x; ImVec2 p(c.x - w / 2, c.y);
    for (int x = -1; x < 2; x++) for (int y = -1; y < 2; y++) if (x || y) l->AddText(f, size, { p.x + x * size / 14, p.y + y * size / 14 }, IM_COL32(0, 0, 0, 200), s);
    l->AddText(f, size, p, col, s);
}
static void Bar(ImDrawList* l, ImVec2 p, ImVec2 z, float v, ImU32 col) { l->AddRectFilled({ p.x - 2, p.y - 2 }, { p.x + z.x + 2, p.y + z.y + 2 }, IM_COL32(0, 0, 0, 190), 3); l->AddRectFilled(p, { p.x + z.x * std::clamp(v, 0.f, 1.f), p.y + z.y }, col, 2); }
static void Ring(ImDrawList* l, ImVec2 c, float k, float v, ImU32 col) {
    l->PathArcTo(c, 24 * k, 0, 6.2832f, 40); l->PathStroke(IM_COL32(0, 0, 0, 190), 0, 9 * k);
    if (v > 0) { l->PathArcTo(c, 24 * k, -1.5708f, -1.5708f + 6.2832f * v, 40); l->PathStroke(col, 0, 7 * k); }
}
static ImU32 Color(int i) { auto c = activeCrimsonConfig.PlayerProperties.playerColor[i]; return IM_COL32(c[0], c[1], c[2], 255); }
static const char* Name(int i) { return activeCrimsonConfig.PlayerProperties.playerName[i].c_str(); }
static float Wide(float size, const char* s) { return UI::g_ImGuiFont_RussoOne256->CalcTextSizeA(size, FLT_MAX, 0, s).x; }
static void Left(ImDrawList* l, float x, float y, float size, ImU32 c, const char* s) { Text(l, { x + Wide(size, s) / 2, y }, size, c, s); }
// Pads through DS4Windows look like Xbox pads to the game, so each player says which names they want to see: 0 both, 1 Xbox, 2 PlayStation.
static float Button(ImDrawList* l, float x, float y, float size, bool a, int style) { // the A/Cross or B/Circle button, returns its width
    float r = size * .56f, at = x, cy = y + size * .52f; auto dot = [&](ImU32 c) { l->AddCircleFilled({ at + r, cy }, r + size * .06f, IM_COL32(0, 0, 0, 200), 24); l->AddCircleFilled({ at + r, cy }, r, c, 24); };
    if (style != 2) { dot(a ? IM_COL32(70, 160, 60, 255) : IM_COL32(200, 55, 45, 255)); auto s = a ? "A" : "B"; float z = size * .84f; l->AddText(UI::g_ImGuiFont_RussoOne256, z, { at + r - Wide(z, s) / 2, cy - z * .5f }, IM_COL32(255, 255, 255, 255), s); at += 2 * r + size * .14f; }
    if (style != 1) {
        dot(IM_COL32(46, 50, 62, 255)); float q = r * .46f, w = size * .11f;
        if (a) { auto c = IM_COL32(140, 175, 255, 255); l->AddLine({ at + r - q, cy - q }, { at + r + q, cy + q }, c, w); l->AddLine({ at + r + q, cy - q }, { at + r - q, cy + q }, c, w); } else l->AddCircle({ at + r, cy }, r * .52f, IM_COL32(255, 125, 120, 255), 24, w);
        at += 2 * r + size * .14f;
    }
    return at - x;
}
static void ReviveHint(ImDrawList* l, ImVec2 c, float size, int style) {
    float r = size * (style ? 1.26f : 2.52f), w = Wide(size, "Hold ") + r + Wide(size, " to revive"), x = c.x - w / 2; auto white = IM_COL32(255, 255, 255, 255);
    Left(l, x, c.y, size, white, "Hold "); x += Wide(size, "Hold "); x += Button(l, x, c.y, size, false, style); Left(l, x, c.y, size, white, " to revive");
}
static std::string Fit(std::string s, float size, float room) { if (Wide(size, s.c_str()) <= room) return s; while (s.size() > 1 && Wide(size, (s + "...").c_str()) > room) { while (s.size() > 1 && (s.back() & 0xC0) == 0x80) s.pop_back(); s.pop_back(); } return s + "..."; }
// Rows on top, the choices of the highlighted row below them. Drawn in the middle of a, b: a view, or a column with the shared camera.
static void DrawMenu(ImDrawList* l, int i, ImVec2 a, ImVec2 b, float k) {
    static const char* title[] = { "Character", "Look", "Colour", "Button names", "Go to a friend", "Players", "Camera" };
    auto& p = g_p[i]; auto col = Color(i); bool one = i == 0; int rows = one ? CAMERA + 1 : FRIEND + 1; const float W = 460; float H = 66 + rows * 37 + (one ? 62 : 28) + 128 + 34 + 46;
    const bool low = H * k > b.y - a.y && one, wide = b.x - a.x > (b.y - a.y) * 1.3f; const float room = low ? 92.f : 120.f; if (low) H -= 27 + 28; // player 1 has the most rows: a low view leaves some air out so the text stays big
    k = std::min({ k, (b.x - a.x - 16) / W, (b.y - a.y - 20) / H }); ImVec2 o(floorf(wide ? b.x - (W + 12) * k : (a.x + b.x - W * k) / 2), floorf((a.y + b.y - H * k) / 2)); float x = o.x + 24 * k, right = o.x + (W - 24) * k, y = o.y + 14 * k;
    auto dim = IM_COL32(172, 176, 188, 255), white = IM_COL32(255, 255, 255, 255), soft = (col & 0x00FFFFFF) | 0x50000000;
    l->AddRectFilled(o, { o.x + W * k, o.y + H * k }, IM_COL32(12, 12, 16, 238), 10 * k); l->AddRect(o, { o.x + W * k, o.y + H * k }, col, 10 * k, 0, 3 * k);
    Left(l, x, y, 30 * k, col, Fit(Name(i), 30 * k, right - x).c_str()); y += 46 * k;
    auto section = [&](const char* s) { Left(l, x, y, 16 * k, dim, s); float s0 = x + Wide(16 * k, s) + 10 * k; l->AddLine({ s0, y + 10 * k }, { right, y + 10 * k }, IM_COL32(255, 255, 255, 45), 1.5f * k); y += 27 * k; };
    if (!low) section("YOU");
    for (int r = 0; r < rows; r++) {
        if (r == PLAYERS) { y += 7 * k; section("EVERYONE"); }
        bool on = p.row == r; if (on) { l->AddRectFilled({ x - 10 * k, y - 1 * k }, { right + 10 * k, y + 33 * k }, soft, 6 * k); l->AddRectFilled({ x - 10 * k, y - 1 * k }, { x - 5 * k, y + 33 * k }, col, 2 * k); }
        Left(l, x + 4 * k, y + 3 * k, 24 * k, on ? white : dim, title[r]); auto v = Options(i, r); if (!v.empty()) {
            bool known = false; for (auto& q : v) known |= q.now; auto& q = v[Current(v)]; auto s = Fit(known ? q.name : "Other", 24 * k, 210 * k); float w = Wide(24 * k, s.c_str());
            Left(l, right - w, y + 3 * k, 24 * k, on ? white : dim, s.c_str()); if (q.color) l->AddRectFilled({ right - w - 34 * k, y + 6 * k }, { right - w - 10 * k, y + 26 * k }, q.color, 4 * k);
        }
        y += 37 * k;
    }
    y += 8 * k; auto v = Options(i, p.row); int n = (int)v.size(); auto box = y; l->AddRectFilled({ x - 10 * k, y }, { right + 10 * k, y + room * k }, IM_COL32(255, 255, 255, 16), 6 * k); y += 8 * k;
    if (!n) { Left(l, x, y + 8 * k, 20 * k, white, "Puts you next to a friend"); Left(l, x, y + 36 * k, 20 * k, white, "who is still standing."); }
    bool swatch = p.row == COLOUR; const int cols = swatch ? 7 : 2, lines = swatch || low ? 2 : 3; float cw = (right - x) / cols, ch = (swatch ? low ? 31 : 40 : 35) * k; int top = std::max(0, std::min(p.pick / cols - 1, (n + cols - 1) / cols - lines));
    for (int c = top * cols; c < n && c < (top + lines) * cols; c++) {
        float cx = x + (c % cols) * cw, cy = y + (c / cols - top) * ch; bool on = c == p.pick; auto& q = v[c];
        if (swatch) { l->AddRectFilled({ cx + 6 * k, cy + 4 * k }, { cx + cw - 6 * k, cy + ch - 6 * k }, q.color, 5 * k); if (on) l->AddRect({ cx + 1 * k, cy - 1 * k }, { cx + cw - 1 * k, cy + ch - 1 * k }, white, 7 * k, 0, 3 * k); }
        else { if (on) l->AddRect({ cx, cy }, { cx + cw - 4 * k, cy + ch - 3 * k }, white, 6 * k, 0, 2.5f * k); Left(l, cx + 32 * k, cy + 5 * k, 20 * k, on || q.now ? white : dim, Fit(q.name, 20 * k, cw - 42 * k).c_str()); }
        if (q.now) { ImVec2 t = swatch ? ImVec2(cx + cw / 2 - 9 * k, cy + ch / 2 - 11 * k) : ImVec2(cx + 9 * k, cy + 7 * k); ImVec2 e[] = { { t.x, t.y + 9 * k }, { t.x + 6 * k, t.y + 15 * k }, { t.x + 17 * k, t.y + 2 * k } }; l->AddPolyline(e, 3, IM_COL32(0, 0, 0, 255), 0, 7 * k); l->AddPolyline(e, 3, swatch ? white : col, 0, 3.5f * k); }
    }
    if (swatch && p.pick < n) Left(l, x + 6 * k, y + (low ? 62 : 84) * k, 18 * k, white, v[p.pick].name.c_str());
    if (n > lines * cols) { float h = (room - 16) * k, all = (float)((n + cols - 1) / cols), s = y + h * top / all; l->AddRectFilled({ right + 3 * k, s }, { right + 7 * k, s + h * lines / all }, col, 2 * k); }
    y = box + (room + 6) * k; auto say = p.status.empty() ? Coming(i) : p.status; if (!say.empty()) Text(l, { (x + right) / 2, y }, 20 * k, IM_COL32(255, 210, 90, 255), say.c_str());
    y += 34 * k; float f = 20 * k; { float cx = x + 9 * k, cy = y + 11 * k, q = 9 * k, w = 3.2f * k; l->AddRectFilled({ cx - q, cy - w }, { cx + q, cy + w }, white, 1.5f * k); l->AddRectFilled({ cx - w, cy - q }, { cx + w, cy + q }, white, 1.5f * k); }
    Left(l, x + 26 * k, y, f, white, "Choose"); float bx = x + 142 * k; bx += Button(l, bx, y, f, true, p.buttons) + 4 * k; Left(l, bx, y, f, white, "Use"); bx = right - Wide(f, "Close") - (p.buttons ? 29 : 55) * k; bx += Button(l, bx, y, f, false, p.buttons) + 4 * k; Left(l, bx, y, f, white, "Close");
}
static const char* Weapon(uint8 w) {
    static const char* n[] = { "Rebellion", "Cerberus", "Agni & Rudra", "Nevan", "Beowulf", "Ebony & Ivory", "Shotgun", "Artemis", "Spiral", "Kalina Ann", "", "Yamato", "Beowulf", "Force Edge" };
    return w < 14 ? n[w] : "";
}
// Tags of players close together go above each other. Who is on top stays that way until they are clearly the other way round, and
// the distance grows and shrinks with how near they are, so nothing jumps while two players fight side by side.

struct Tags { int order[PLAYER_COUNT]; float off[PLAYER_COUNT]; bool live[PLAYER_COUNT]; Tags() { for (int i = 0; i < (int)PLAYER_COUNT; i++) { order[i] = i; off[i] = 0; live[i] = false; } } };
static Tags g_tags[1 + PLAYER_COUNT]; // shared camera, then one per view
static void Arrange(Tags& g, ImVec2* s, const bool* show, const bool* down, float k, float top) {
    auto close = [&](int a, int b) { float x = fabsf(s[a].x - s[b].x) / k, in = down[a] || down[b] ? 150.f : 115.f, v = std::clamp((in + 60 - x) / 60, 0.f, 1.f); return v * v * (3 - 2 * v); };
    const int N = PLAYER_COUNT; float y[PLAYER_COUNT] = {}, lack = 0; int first = -1; // order[0] is the lowest tag
    for (int t = 0; t < N; t++) for (int n = 0; n + 1 < N; n++) { int a = g.order[n], b = g.order[n + 1]; if (!show[a] || !show[b] ? !show[a] && show[b] : s[b].y > s[a].y + 40 * k * close(a, b)) std::swap(g.order[n], g.order[n + 1]); }
    for (int n = 0; n < N; n++) { int i = g.order[n]; if (!show[i]) continue; float up = 0; for (int m = 0; m < n; m++) { int j = g.order[m]; if (show[j]) up = std::max(up, close(i, j) * (s[i].y - (y[j] - (down[i] ? 124 : 62) * k))); } y[i] = s[i].y - up; if (top - y[i] > lack) { lack = top - y[i]; first = i; } }
    if (first >= 0) for (int i = 0; i < N; i++) if (show[i]) y[i] += lack * (i == first ? 1 : close(i, first)); // no room above: the whole pile moves down
    float e = 1 - expf(-20 * std::min(ImGui::GetIO().DeltaTime, 0.1f)); // only the distance to the player is eased, so a tag never trails behind them
    for (int i = 0; i < N; i++) { if (show[i]) { float to = y[i] - s[i].y; g.off[i] = g.live[i] ? g.off[i] + (to - g.off[i]) * e : to; s[i].y += g.off[i]; } g.live[i] = show[i]; }
}
// Split screen: each view shows its own player's health in the corner and tags over the others.
static void DrawView(ImDrawList* l, int i, ImVec2 z) {
    auto r = Split::View(i, Split::Count()); ImVec2 a(r.x * z.x, r.y * z.y), b(a.x + r.w * z.x, a.y + r.h * z.y); float k = z.y / 1080 * (Split::Count() > 2 ? 0.8f : 1); int me = i % Count(); auto own = Get(me); if (!own) return;
    l->PushClipRect(a, b); auto spot = [&](glm::vec3 p, ImVec2& s) { float x, y; bool in = Split::Project(i, p.x, p.y, p.z, x, y); s = { a.x + x * (b.x - a.x), a.y + y * (b.y - a.y) }; return in; }; ImVec2 s;
    ImVec2 tag[PLAYER_COUNT]; bool show[PLAYER_COUNT] = {}, down[PLAYER_COUNT] = {}; for (int j = 0; j < Count(); j++) if (j != me) if (auto o = Get(j)) { show[j] = spot(Head(j), tag[j]); down[j] = g_p[j].down; }
    Arrange(g_tags[1 + i], tag, show, down, 0.8f * k, a.y - 1000 * k);
    for (int j = 0; j < Count(); j++) if (show[j]) if (auto o = Get(j)) {
        s = tag[j]; auto& p = g_p[j]; float t = 0.8f * k; Text(l, { s.x, s.y - 34 * t }, 30 * t, Color(j), Name(j));
        if (p.down) { Ring(l, { s.x, s.y + 34 * t }, t, p.revive / g_reviveTime, Color(j)); ReviveHint(l, { s.x, s.y + 64 * t }, 22 * t, g_p[me].buttons); }
        else Bar(l, { s.x - 55 * t, s.y + 4 * t }, { 110 * t, 9 * t }, o->hitPoints / std::max(1.f, o->maxHitPoints), Color(j));
    }
    if (own->lockOn && own->lockOnData.targetBaseAddr60) { auto& t = own->lockOnData.targetPosition; if (spot({ t.x, t.y, t.z }, s)) { l->AddCircle(s, 15 * k, IM_COL32(0, 0, 0, 170), 24, 6 * k); l->AddCircle(s, 15 * k, Color(me), 24, 3 * k); } }
    auto f = UI::g_ImGuiFont_RussoOne256; auto left = [&](float x, float y, float size, ImU32 c, const char* t) { Text(l, { x + f->CalcTextSizeA(size, FLT_MAX, 0, t).x / 2, y }, size, c, t); }; float x = a.x + 28 * k, y = a.y + 22 * k;
    left(x, y, 30 * k, Color(me), Name(me)); Bar(l, { x, y + 40 * k }, { 280 * k, 15 * k }, own->hitPoints / std::max(1.f, own->maxHitPoints), Color(me));
    if (own->maxMagicPoints > 0) Bar(l, { x, y + 62 * k }, { 280 * k, 8 * k }, own->magicPoints / own->maxMagicPoints, IM_COL32(190, 90, 255, 255));
    static const char* style[] = { "Swordmaster", "Gunslinger", "Trickster", "Royalguard", "Quicksilver", "Doppelganger" }; auto& c = GetCharacterData((uint8)me, GetPlayerData((uint8)me).activeCharacterIndex, ENTITY::MAIN);
    std::string line = own->character == CHARACTER::VERGIL && own->style == 2 ? "Dark Slayer" : own->style < 6 ? style[own->style] : "";
    if (c.meleeWeaponIndex < MELEE_WEAPON_COUNT) if (auto w = Weapon(c.meleeWeapons[c.meleeWeaponIndex]); *w) line += std::string(" / ") + w;
    if (own->character != CHARACTER::VERGIL && c.rangedWeaponIndex < RANGED_WEAPON_COUNT) if (auto w = Weapon(c.rangedWeapons[c.rangedWeaponIndex]); *w) line += std::string(" / ") + w;
    left(x, y + 78 * k, 19 * k, IM_COL32(230, 230, 230, 255), line.c_str());
    static const char* rank[] = { "", "Dope!", "Crazy!", "Blast!", "Alright!", "Sweet!!", "SShowtime!!", "SSStylish!!!" };
    if (own->styleData.rank > 0 && own->styleData.rank < 8) Text(l, { b.x - 130 * k, a.y + (b.y - a.y) * 0.3f }, 34 * k, Color(me), rank[own->styleData.rank]);
    if (g_p[me].down) { ImVec2 m((a.x + b.x) / 2, a.y + (b.y - a.y) * 0.3f); Ring(l, m, 1.4f * k, g_p[me].revive / g_reviveTime, Color(me)); Text(l, { m.x, m.y + 44 * k }, 26 * k, IM_COL32(255, 255, 255, 255), "You are down"); }
    if (g_p[me].menu) DrawMenu(l, me, a, b, z.y / 1080 * 1.25f);
    l->PopClipRect();
}
// Also while paused. Player 1 may be on the keyboard, so they only get this after using a controller.
static void DrawLost(ImDrawList* l, ImVec2 z, float k) {
    if (!g_enabled || Count() < 2 || g_scene != SCENE::GAME) return; bool split = Split::Active(); int row = 0;
    for (int i = 0; i < Count(); i++) {
        auto& p = g_p[i]; if (p.pad || (i == 0 && !p.seen) || p.gone == Clock::time_point() || Clock::now() - p.gone < std::chrono::milliseconds(300)) continue;
        Split::Rect r = split ? Split::View(i, Split::Count()) : Split::Rect{ 0, 0, 1, 1 }; float x = (r.x + r.w / 2) * z.x, y = split ? (r.y + r.h * .3f) * z.y : z.y * .14f + row++ * 44 * k; char s[64]; sprintf_s(s, "Player %d's controller is disconnected", i + 1);
        l->AddRectFilled({ x - 270 * k, y - 20 * k }, { x + 270 * k, y + 20 * k }, IM_COL32(0, 0, 0, 200), 4 * k); Text(l, { x, y - 15 * k }, 26 * k, IM_COL32(255, 210, 90, 255), s);
    }
}
void Draw() {
    { auto z = ImGui::GetIO().DisplaySize; DrawLost(ImGui::GetForegroundDrawList(), z, z.y / 1080); }
    if (!Playing()) return; auto l = ImGui::GetForegroundDrawList(); auto z = ImGui::GetIO().DisplaySize; float k = z.y / 1080; bool split = Split::Active();
    if (split) {
        for (int i = 0; i < Split::Count(); i++) DrawView(l, i, z);
        l->AddRectFilled({ z.x / 2 - 2 * k, 0 }, { z.x / 2 + 2 * k, z.y }, IM_COL32(0, 0, 0, 255)); if (Split::Count() > 2) l->AddRectFilled({ 0, z.y / 2 - 2 * k }, { z.x, z.y / 2 + 2 * k }, IM_COL32(0, 0, 0, 255));
    }
    else {
    ImVec2 tag[PLAYER_COUNT]; bool show[PLAYER_COUNT] = {}, down[PLAYER_COUNT] = {};
    for (int i = 0; i < Count(); i++) if (auto a = Get(i)) {
        auto& t = tag[i]; if (!ToScreen(Head(i), t)) t = { z.x - t.x, z.y };
        t.x = std::clamp(t.x, 90 * k, z.x - 90 * k); t.y = std::clamp(t.y, 110 * k, z.y - 90 * k); show[i] = true; down[i] = g_p[i].down;
    }
    Arrange(g_tags[0], tag, show, down, k, 50 * k);
    for (int i = 0; i < Count(); i++) {
        auto a = Get(i); if (!a || !show[i]) continue; auto& p = g_p[i]; ImU32 col = Color(i); ImVec2 s = tag[i];
        Text(l, { s.x, s.y - 34 * k }, 30 * k, col, activeCrimsonConfig.PlayerProperties.playerName[i].c_str());
        if (p.down) {
            Ring(l, { s.x, s.y + 34 * k }, k, p.revive / g_reviveTime, col);
            int style = -1; for (int j = 0; j < Count(); j++) if (j != i) style = style < 0 || style == g_p[j].buttons ? g_p[j].buttons : 0;
            ReviveHint(l, { s.x, s.y + 64 * k }, 22 * k, std::max(0, style));
        } else {
            Bar(l, { s.x - 55 * k, s.y + 4 * k }, { 110 * k, 9 * k }, a->hitPoints / std::max(1.f, a->maxHitPoints), col);
            if (a->maxMagicPoints > 0) Bar(l, { s.x - 55 * k, s.y + 18 * k }, { 110 * k, 5 * k }, a->magicPoints / a->maxMagicPoints, IM_COL32(190, 90, 255, 255));
        }
    }
    for (int i = 0; i < Count(); i++) if (g_p[i].menu) DrawMenu(l, i, { i * z.x / Count(), 0 }, { (i + 1) * z.x / Count(), z.y }, k);
    }
}
}
