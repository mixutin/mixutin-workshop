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

namespace Coop {
using Clock = std::chrono::steady_clock;
static const char* INI = ".\\dmc3coop.ini";
struct Skin { std::string id, name, path; uint8 costume = 0; byte8* data = 0; uint32 size = 0; bool ready = false; };
struct Player { bool down = false, wake = false; float off = 0, revive = 0, hold = 0, y = 0; int skin = 0; bool menu = false; int row = 0, pick = 0; WORD raw = 0, last = 0; int target = -1; };
static Player g_p[PLAYER_COUNT];
static std::vector<Skin> g_skins;
static bool g_enabled = false, g_dev = false;
static float g_bringBack = 4, g_reviveTime = 3, g_reviveHealth = 0.4f, g_enemyEach = 0.5f, g_bossEach = 0.6f, g_enemyDiff[5], g_bossDiff[5];
static std::string g_note; static Clock::time_point g_noteUntil;

static std::string Ini(const char* s, const char* k, const char* d) { char b[256]; GetPrivateProfileStringA(s, k, d, b, sizeof b, INI); return b; }
static float IniF(const char* s, const char* k, float d) { auto v = Ini(s, k, ""); return v.empty() ? d : (float)atof(v.c_str()); }
static int Count() { return activeConfig.Actor.playerCount; }
static void Note(const std::string& s) { g_note = s; g_noteUntil = Clock::now() + std::chrono::milliseconds(2500); }

static PlayerActorData* Get(int i) {
    if (i < 0 || i >= Count()) return 0;
    auto& n = GetNewActorData((uint8)i, GetPlayerData((uint8)i).activeCharacterIndex, ENTITY::MAIN);
    return reinterpret_cast<PlayerActorData*>(n.baseAddr);
}
static bool Standing(int i) { auto a = Get(i); return a && !g_p[i].down && !a->dead && a->hitPoints > 0; }
bool Enabled() { return g_enabled; }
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
    static const struct { const char *id, *name; uint8 slot; } own[] = {
        {"game:dmc3", "Dante", COSTUME::DANTE_DEFAULT}, {"game:dmc1", "DMC1 Dante", COSTUME::DANTE_DMC1}, {"game:coatless", "Coatless", COSTUME::DANTE_DEFAULT_NO_COAT},
        {"game:sparda", "Sparda", COSTUME::DANTE_SPARDA}, {"game:torn", "Torn coat", COSTUME::DANTE_DEFAULT_TORN}, {"game:dmc1coatless", "DMC1 coatless", COSTUME::DANTE_DMC1_NO_COAT} };
    // The name of the file says which of the game's costumes a skin was made from.
    static const struct { const char* file; uint8 slot; } slots[] = {
        {"pl000.pac", COSTUME::DANTE_DEFAULT}, {"pl011.pac", COSTUME::DANTE_DEFAULT_NO_COAT}, {"pl013.pac", COSTUME::DANTE_DEFAULT_TORN},
        {"pl015.pac", COSTUME::DANTE_DMC1}, {"pl016.pac", COSTUME::DANTE_DMC1_NO_COAT}, {"pl018.pac", COSTUME::DANTE_SPARDA} };
    for (auto& o : own) { Skin s; s.id = o.id; s.name = o.name; s.costume = o.slot; g_skins.push_back(s); }
    std::error_code ec;
    for (auto& d : std::filesystem::directory_iterator("skins", ec)) {
        if (!d.is_directory(ec)) continue;
        for (auto& f : slots) {
            auto p = d.path() / f.file;
            if (!std::filesystem::is_regular_file(p, ec)) continue;
            Skin s; s.id = d.path().filename().string() + "/" + f.file; s.name = d.path().filename().string(); s.path = p.string(); s.costume = f.slot;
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
static bool UseSkin(int player, int skin) {
    if (skin < 0 || skin >= (int)g_skins.size() || !LoadSkin(g_skins[skin])) return false;
    g_p[player].skin = skin; WritePrivateProfileStringA("skins", ("p" + std::to_string(player + 1)).c_str(), g_skins[skin].id.c_str(), INI); return true;
}
uint8 Costume(uint8 i, uint8 fallback) { return g_enabled && i < PLAYER_COUNT && !g_skins.empty() ? g_skins[g_p[i].skin].costume : fallback; }
byte8* SkinFile(uint8 i, uint32 index) {
    if (!g_enabled || i >= PLAYER_COUNT || g_skins.empty()) return 0;
    auto& s = g_skins[g_p[i].skin]; if (!s.data || index >= *(uint32*)(s.data + 4)) return 0;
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
        auto k = "p" + std::to_string(i + 1); unsigned c = 0xffffff; auto name = Ini("names", k.c_str(), ("P" + std::to_string(i + 1)).c_str());
        sscanf_s(Ini("colors", k.c_str(), color[i]).c_str(), "#%x", &c);
        for (auto cfg : { &activeCrimsonConfig, &queuedCrimsonConfig }) {
            cfg->PlayerProperties.playerName[i] = name; auto q = cfg->PlayerProperties.playerColor[i];
            q[0] = c >> 16 & 255; q[1] = c >> 8 & 255; q[2] = c & 255; q[3] = 255;
        }
        int s = FindSkin(Ini("skins", k.c_str(), skin[i])); if (s < 0 || !LoadSkin(g_skins[s])) s = FindSkin(skin[i]);
        g_p[i].skin = s < 0 ? 0 : s;
    }
    for (auto cfg : { &activeCrimsonConfig, &queuedCrimsonConfig }) { cfg->MultiplayerBarsWorldSpace.show = false; cfg->Camera.multiplayerCamera = true; cfg->Camera.distance = 2; }
    activeCrimsonGameplay.Gameplay.General.multiplayerDamageScaling = queuedCrimsonGameplay.Gameplay.General.multiplayerDamageScaling = false;
    g_bringBack = IniF("camera", "bring_back", 4); g_reviveTime = std::max(0.5f, IniF("revive", "seconds", 3)); g_reviveHealth = std::clamp(IniF("revive", "health", 40), 5.f, 100.f) / 100;
    g_enemyEach = std::max(0.f, IniF("health", "enemy_per_player", 50)) / 100; g_bossEach = std::max(0.f, IniF("health", "boss_per_player", 60)) / 100;
    for (int i = 0; i < 5; i++) { g_enemyDiff[i] = std::max(10.f, IniF("enemy_health", diff[i], def[i])) / 100; g_bossDiff[i] = std::max(10.f, IniF("boss_health", diff[i], def[i])) / 100; }
    g_dev = GetPrivateProfileIntA("test", "background", 0, INI) != 0; if (g_dev) activeConfig.forceWindowFocus = queuedConfig.forceWindowFocus = true;
    Split::Init(GetPrivateProfileIntA("camera", "split_screen", 0, INI) != 0, GetPrivateProfileIntA("test", "background", 0, INI) != 0);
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
static bool ToScreen(glm::vec3 p, ImVec2& out) {
    auto pool = *reinterpret_cast<byte8***>(appBaseAddr + 0xC8FBD0); if (!pool || !pool[147]) return false;
    auto& c = *reinterpret_cast<CameraData*>(pool[147]); glm::vec3 eye(c.data[0].x, c.data[0].y, c.data[0].z), at(c.data[1].x, c.data[1].y, c.data[1].z);
    auto s = debug_draw_world_to_screen(&p.x, 1.0f); out = { s.x, s.y };
    return glm::dot(p - eye, at - eye) > 0;
}
static bool Visible(int i) { if (Split::Active()) return true;  ImVec2 s; auto a = Get(i); auto z = ImGui::GetIO().DisplaySize; return a && ToScreen(Pos(a) + glm::vec3(0, 90, 0), s) && s.x > 0 && s.y > 0 && s.x < z.x && s.y < z.y; }
static void MoveTo(int i, int to, float gap = 60) {
    auto a = Get(i), b = Get(to); if (!a || !b) return; float side = (i - to) * gap;
    a->position.x = b->position.x + side; a->position.y = b->position.y + 20; a->position.z = b->position.z + side;
}
void FilterPad(DWORD i, XINPUT_STATE* s) {
    if (!g_enabled || i >= PLAYER_COUNT || !s) return; auto& p = g_p[i]; p.raw = s->Gamepad.wButtons; Split::Stick(i, s->Gamepad.sThumbRX, s->Gamepad.sThumbRY, (p.raw & XINPUT_GAMEPAD_RIGHT_THUMB) != 0);
    if (p.menu || p.down) { auto start = p.menu ? 0 : s->Gamepad.wButtons & XINPUT_GAMEPAD_START; memset(&s->Gamepad, 0, sizeof s->Gamepad); s->Gamepad.wButtons = (WORD)start; }
    else if (p.target >= 0) s->Gamepad.wButtons &= ~XINPUT_GAMEPAD_B; // B is reviving right now, not the style move
}
// Missions 18 and 19 and the credits move the camera in their own way: one picture for everyone there.
static bool SplitHere() {
    auto a = Get(0); auto pool = *reinterpret_cast<byte8***>(appBaseAddr + 0xC90E10); if (!a || !pool || !pool[12]) return false;
    return a->mode != ACTOR_MODE::MISSION_18 && a->mode != ACTOR_MODE::MISSION_19 && !(reinterpret_cast<SessionData*>(appBaseAddr + 0xC8F250)->mission == 20 && reinterpret_cast<NextEventData*>(pool[12])->room == 12);
}
static void Menu(int i, float dt) {
    auto& p = g_p[i]; WORD now = p.raw, hit = now & ~p.last; p.last = now;
    if (!p.menu) { p.hold = now == XINPUT_GAMEPAD_BACK && !p.down ? p.hold + dt : 0; if (p.hold > 0.6f) { p.menu = true; p.hold = 0; p.row = 0; p.pick = p.skin; } return; }
    int n = (int)g_skins.size(), rows = i == 0 ? 4 : 2, dir = hit & XINPUT_GAMEPAD_DPAD_RIGHT ? 1 : hit & XINPUT_GAMEPAD_DPAD_LEFT ? -1 : 0;
    if (hit & XINPUT_GAMEPAD_DPAD_DOWN) p.row = (p.row + 1) % rows;
    if (hit & XINPUT_GAMEPAD_DPAD_UP) p.row = (p.row + rows - 1) % rows;
    if (dir && p.row == 0) p.pick = (p.pick + dir + n) % n;
    if (dir && p.row == 2) { SetCount(std::clamp(Count() + dir, 2, (int)PLAYER_COUNT)); WritePrivateProfileStringA("coop", "players", std::to_string(Count()).c_str(), INI); Note("New players join in the next room"); }
    if ((dir || hit & XINPUT_GAMEPAD_A) && p.row == 3) { Split::Want(!Split::Wanted()); WritePrivateProfileStringA("camera", "split_screen", Split::Wanted() ? "1" : "0", INI); Note(!Split::Wanted() ? "Shared camera" : SplitHere() ? "Split screen" : "Split screen starts after this part"); return; }
    if (hit & XINPUT_GAMEPAD_A && p.row == 1) { for (int k = 0; k < Count(); k++) if (k != i && Standing(k)) { MoveTo(i, k); break; } p.menu = false; }
    if (hit & XINPUT_GAMEPAD_A && p.row == 0) { Note(UseSkin(i, p.pick) ? "New look from the next room" : "That skin's file can't be used"); p.menu = false; }
    if (hit & (XINPUT_GAMEPAD_B | XINPUT_GAMEPAD_BACK)) p.menu = false;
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
    Log("state scene %u event %d room %d mission %u diff %u playing %d players %d mpcam %d cut %d", (uint32)g_scene, e ? (int)e->event : -1, e ? (int)e->room : -1, (uint32)s.mission, (uint32)s.difficultyMode, Playing(), Count(), g_isMPCamActive, InGame() && InCutscene());
    for (int i = 0; i < Count(); i++) if (auto a = InGame() ? Get(i) : 0) Log(" p%d hp %.0f/%.0f mp %.0f pos %.0f %.0f %.0f down %d dead %d vis %d off %.1f costume %u act %u yaw %.0f split %d", i + 1, a->hitPoints, a->maxHitPoints, a->magicPoints, a->position.x, a->position.y, a->position.z, g_p[i].down, (int)a->dead, Visible(i), g_p[i].off, (uint32)a->costume, (uint32)a->eventData[0].event, Split::Yaw(i), Split::Active());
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
    static float fresh = 0; // some rooms start on a ledge: the others are placed beside player 1 and can fall off
    if (auto e = Events(); e->room != g_room) { g_room = e->room; fresh = 2.5f; }
    if ((fresh -= dt) > 0) if (auto one = Get(0)) for (int i = 1; i < Count(); i++) if (auto a = Get(i); a && a->position.y < one->position.y - 120) { MoveTo(i, 0, 12); }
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
static void DrawMenu(ImDrawList* l, int i, ImVec2 m, float k) {
    auto& p = g_p[i]; float w = 190 * k; bool one = i == 0; float h = (one ? 254 : 170) * k; auto col = Color(i); auto shade = [&](int r) { return p.row == r ? IM_COL32(255, 255, 255, 255) : IM_COL32(150, 150, 150, 255); };
    l->AddRectFilled({ m.x - w, m.y - 14 * k }, { m.x + w, m.y + h }, IM_COL32(12, 12, 16, 225), 10 * k); l->AddRect({ m.x - w, m.y - 14 * k }, { m.x + w, m.y + h }, col, 10 * k, 0, 3 * k);
    Text(l, m, 24 * k, col, Name(i));
    Text(l, { m.x, m.y + 36 * k }, 28 * k, shade(0), ("< " + g_skins[p.pick].name + " >").c_str());
    Text(l, { m.x, m.y + 78 * k }, 26 * k, shade(1), "Go to a friend");
    if (one) { Text(l, { m.x, m.y + 120 * k }, 26 * k, shade(2), ("< " + std::to_string(Count()) + " players >").c_str()); Text(l, { m.x, m.y + 162 * k }, 26 * k, shade(3), Split::Wanted() ? "< Split screen >" : "< Shared camera >"); }
    Text(l, { m.x, m.y + (one ? 214 : 130) * k }, 18 * k, IM_COL32(200, 200, 200, 255), "A  use      B  close");
}
static const char* Weapon(uint8 w) {
    static const char* n[] = { "Rebellion", "Cerberus", "Agni & Rudra", "Nevan", "Beowulf", "Ebony & Ivory", "Shotgun", "Artemis", "Spiral", "Kalina Ann", "", "Yamato", "Beowulf", "Force Edge" };
    return w < 14 ? n[w] : "";
}
// Split screen: each view shows its own player's health in the corner and tags over the others.
static void DrawView(ImDrawList* l, int i, ImVec2 z) {
    auto r = Split::View(i, Split::Count()); ImVec2 a(r.x * z.x, r.y * z.y), b(a.x + r.w * z.x, a.y + r.h * z.y); float k = z.y / 1080 * (Split::Count() > 2 ? 0.8f : 1); int me = i % Count(); auto own = Get(me); if (!own) return;
    l->PushClipRect(a, b); auto spot = [&](glm::vec3 p, ImVec2& s) { float x, y; bool in = Split::Project(i, p.x, p.y, p.z, x, y); s = { a.x + x * (b.x - a.x), a.y + y * (b.y - a.y) }; return in; }; ImVec2 s;
    for (int j = 0; j < Count(); j++) if (j != me) if (auto o = Get(j)) {
        if (!spot(Pos(o) + glm::vec3(0, 215, 0), s)) continue; auto& p = g_p[j]; float t = 0.8f * k; Text(l, { s.x, s.y - 34 * t }, 30 * t, Color(j), Name(j));
        if (p.down) { Ring(l, { s.x, s.y + 34 * t }, t, p.revive / g_reviveTime, Color(j)); Text(l, { s.x, s.y + 64 * t }, 22 * t, IM_COL32(255, 255, 255, 255), "Hold B to revive"); }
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
    if (g_p[me].menu) DrawMenu(l, me, { (a.x + b.x) / 2, a.y + (b.y - a.y) * 0.42f }, k);
    l->PopClipRect();
}
void Draw() {
    if (!Playing()) return; auto l = ImGui::GetForegroundDrawList(); auto z = ImGui::GetIO().DisplaySize; float k = z.y / 1080; ImVec2 used[PLAYER_COUNT]; float tall[PLAYER_COUNT]; int n = 0; bool split = Split::Active();
    if (split) {
        for (int i = 0; i < Split::Count(); i++) DrawView(l, i, z);
        l->AddRectFilled({ z.x / 2 - 2 * k, 0 }, { z.x / 2 + 2 * k, z.y }, IM_COL32(0, 0, 0, 255)); if (Split::Count() > 2) l->AddRectFilled({ 0, z.y / 2 - 2 * k }, { z.x, z.y / 2 + 2 * k }, IM_COL32(0, 0, 0, 255));
    }
    else for (int i = 0; i < Count(); i++) {
        auto a = Get(i); if (!a) continue; auto& p = g_p[i]; auto c = activeCrimsonConfig.PlayerProperties.playerColor[i]; ImU32 col = IM_COL32(c[0], c[1], c[2], 255); ImVec2 s;
        bool front = ToScreen(Pos(a) + glm::vec3(0, 215, 0), s); if (!front) s = { z.x - s.x, z.y };
        s.x = std::clamp(s.x, 90 * k, z.x - 90 * k); s.y = std::clamp(s.y, 110 * k, z.y - 90 * k);
        float high = p.down ? 124 * k : 62 * k; // a downed player's tag has the ring and a line of text under it
        for (int t = 0; t < 4; t++) for (int j = 0; j < n; j++) if (fabsf(s.x - used[j].x) < (p.down || tall[j] > 63 * k ? 150 : 115) * k && s.y < used[j].y + tall[j] && s.y + high > used[j].y) s.y = used[j].y > 280 * k ? used[j].y - high : used[j].y + tall[j]; // players close together: stack the tags
        tall[n] = high;
        used[n++] = s;
        Text(l, { s.x, s.y - 34 * k }, 30 * k, col, activeCrimsonConfig.PlayerProperties.playerName[i].c_str());
        if (p.down) {
            Ring(l, { s.x, s.y + 34 * k }, k, p.revive / g_reviveTime, col);
            Text(l, { s.x, s.y + 64 * k }, 22 * k, IM_COL32(255, 255, 255, 255), "Hold B to revive");
        } else {
            Bar(l, { s.x - 55 * k, s.y + 4 * k }, { 110 * k, 9 * k }, a->hitPoints / std::max(1.f, a->maxHitPoints), col);
            if (a->maxMagicPoints > 0) Bar(l, { s.x - 55 * k, s.y + 18 * k }, { 110 * k, 5 * k }, a->magicPoints / a->maxMagicPoints, IM_COL32(190, 90, 255, 255));
        }
        if (p.menu) DrawMenu(l, i, { (i + 0.5f) * z.x / Count(), z.y * 0.55f }, k);
    }
    if (Clock::now() < g_noteUntil) Text(l, { z.x / 2, z.y * 0.2f }, 28 * k, IM_COL32(255, 255, 255, 255), g_note.c_str());
}
}
