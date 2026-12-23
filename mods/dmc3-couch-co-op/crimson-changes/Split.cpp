// Added by dmc3coop (Mixutin). Not part of the original DMC3 Crimson.
// Split screen: the game's update runs once per frame, its drawing once per view with that view's camera.
#include <d3d11.h>
#include <d3dcompiler.h>
#include <detours.h>
#include <cmath>
#include <algorithm>
#include "../ThirdParty/glm/glm.hpp"
#include "../ThirdParty/ImGui/imgui.h"
#include "Split.hpp"
#include "Coop.hpp"
#include "Global.hpp"
#include "HUD.hpp"
#include "CrimsonConfig.hpp"
#include "CrimsonEfk.hpp"
#include "Memory.hpp"
#undef min
#undef max
namespace D3D11 { extern ID3D11Device* device; extern ID3D11DeviceContext* deviceContext; }
namespace Split {
using glm::vec3;
struct Cam { vec3 at, eye; float yaw = 0, pitch = 0.32f, dist = 0, lift = 0, rx = 0, ry = 0; bool live = false, behind = false; };
static Cam g_cam[4]; static alignas(16) byte8 g_look[4][0x200]; static bool g_wanted = false, g_on = false, g_stats = false; static int g_n = 0, g_players = 1, g_force = 0; static bool g_had[4] = {};
template <class T> static T& At(uintptr_t a) { return *reinterpret_cast<T*>(appBaseAddr + a); }
template <class... A> static uintptr_t Call(uintptr_t a, A... v) { return reinterpret_cast<uintptr_t(__fastcall*)(A...)>(appBaseAddr + a)(v...); }
static byte8* P(uintptr_t a) { return reinterpret_cast<byte8*>(appBaseAddr + a); }
static byte8& Index() { return At<byte8*>(0xD6D300)[0xE]; } // which of the two sets of draw lists is being filled
bool Wanted() { return g_wanted; }
void Want(bool on) { g_wanted = on; }
bool Active() { return g_on && Coop::Playing(); }
int Count() { return g_n; }
Rect View(int i, int n) { if (n < 2) return { 0, 0, 1, 1 }; if (n == 2) return { i * .5f, 0, .5f, 1 }; return { (i & 1) * .5f, (i >> 1) * .5f, .5f, .5f }; }
void Stick(int i, short x, short y, bool behind) { if (i < 0 || i > 3) return; auto f = [](short v) { float a = v / 32767.f, m = fabsf(a); return m < .22f ? 0.f : (a < 0 ? -1 : 1) * (m - .22f) / .78f; }; g_cam[i].rx = f(x); g_cam[i].ry = f(y); g_cam[i].behind |= behind; }

// ---- cameras ---------------------------------------------------------------------------------------------------
static float Aspect() { auto z = ImGui::GetIO().DisplaySize; return z.y > 0 ? z.x / z.y : 1.7778f; }
static float Fov() { return g_n == 2 ? 1.0f : 0.96f; }
static float Wrap(float a) { return remainderf(a, 6.2831853f); }
static vec3 Dir(float yaw, float pitch) { return { sinf(yaw) * cosf(pitch), sinf(pitch), cosf(yaw) * cosf(pitch) }; }
static float Room(vec3 at, vec3 dir, float want) { // how far back the camera can go before a wall, asked the way the game's own camera does
    auto scene = At<byte8**>(0xC90E28); if (!scene || !scene[5]) return want; auto walls = scene[5] + 0x710; vec3 e = at + dir * want;
    alignas(16) float to[8] = { e.x, e.y, e.z, 1, At<float>(0x4C6090) }, from[4] = { at.x, at.y, at.z, 1 };
    Call(0x5EBC0, walls, 1); Call(0x601E0, walls, to, from); Call(0x5EBC0, walls, 0);
    vec3 d = vec3(to[0], to[1], to[2]) - at; float n = glm::dot(d, dir); if (glm::length(d - dir * n) > 150) return want; // outside the level there is nothing to ask
    return std::clamp(n, 60.f, want);
}
void Tick(int players, float dt, bool allowed) {
    bool on = (g_wanted || g_force) && allowed && players > 1; g_n = g_force ? g_force : players; g_players = std::max(1, players);
    if (on != g_on) { g_on = on; for (auto& c : g_cam) c.live = false; for (auto& h : g_had) h = false; ToggleHideMainHUD(on || activeCrimsonConfig.HudOptions.hideMainHUD); Log("split screen %s", on ? "on" : "off"); }
    if (!on) return; float far_ = g_n == 2 ? 560.f : 520.f;
    for (int i = 0; i < players; i++) {
        auto& c = g_cam[i]; Coop::Body b; if (!Coop::Where(i, b)) continue; vec3 at(b.x, b.y + 135, b.z);
        if (!c.live || glm::distance(at, c.at) > 700) { c.at = at; c.yaw = b.yaw + 3.1415927f; c.pitch = 0.32f; c.dist = far_; c.live = true; }
        if (c.behind) { c.yaw = b.yaw + 3.1415927f; c.pitch = 0.32f; c.behind = false; }
        vec3 old = c.at; c.at += (at - c.at) * vec3(1 - expf(-14 * dt), 1 - expf(-9 * dt), 1 - expf(-14 * dt));
        if (c.rx || c.ry) { c.yaw = Wrap(c.yaw - c.rx * 2.8f * dt); c.pitch = std::clamp(c.pitch - c.ry * 1.7f * dt, -0.35f, 1.2f); }
        else if (b.lock) { // keep the player between the camera and the locked enemy
            float dx = b.x - b.tx, dz = b.z - b.tz; if (dx * dx + dz * dz > 80 * 80) c.yaw = Wrap(c.yaw + Wrap(atan2f(dx, dz) - c.yaw) * (1 - expf(-3 * dt)));
        } else { // trail behind a player who walks across the view, like the game's camera
            vec3 e = old + Dir(c.yaw, c.pitch) * far_ - c.at; c.yaw = Wrap(c.yaw + Wrap(atan2f(e.x, e.z) - c.yaw) * .8f);
        }
        // Back against a wall: look over the player from higher up instead of from inside them.
        float lift = 0, room = 0; for (float l = 0; c.pitch + l < 1.3f && room < 260; l += .17f) { float q = Room(c.at, Dir(c.yaw, c.pitch + l), far_); if (q > room + 20) { room = q; lift = l; } }
        c.lift += (lift - c.lift) * (1 - expf((lift > c.lift ? -10 : -3) * dt)); vec3 dir = Dir(c.yaw, c.pitch + c.lift); room = Room(c.at, dir, far_);
        c.dist = room < c.dist ? room : std::min(room, c.dist + 900 * dt); c.eye = c.at + dir * c.dist;
        float e[4] = { c.eye.x, c.eye.y, c.eye.z, 1 }, a[4] = { c.at.x, c.at.y, c.at.z, 1 }; memcpy(g_look[i] + 0x70, e, 16); memcpy(g_look[i] + 0x80, a, 16);
    }
}
bool Project(int i, float x, float y, float z, float& sx, float& sy) { // to a spot in that player's view, 0 to 1
    auto& c = g_cam[i % g_players]; auto r = View(i, g_n); vec3 d = vec3(x, y, z) - c.eye, f = glm::normalize(c.at - c.eye), q = glm::normalize(glm::cross(f, vec3(0, 1, 0))), u = glm::cross(q, f);
    float w = glm::dot(d, f), t = tanf(Fov() / 2), aspect = Aspect() * r.w / r.h; if (w < 1) { sx = sy = -1; return false; }
    sx = .5f + glm::dot(d, q) / (w * t * aspect) / 2; sy = .5f - glm::dot(d, u) / (w * t) / 2; return sx > 0 && sx < 1 && sy > 0 && sy < 1;
}

// ---- drawing ---------------------------------------------------------------------------------------------------
static ID3D11Texture2D *g_copy = 0, *g_all = 0; static ID3D11ShaderResourceView* g_srv = 0; static ID3D11RenderTargetView* g_rtv = 0;
static ID3D11VertexShader* g_vs = 0; static ID3D11PixelShader* g_ps = 0; static ID3D11SamplerState* g_smp = 0; static ID3D11DeviceContext* g_def = 0; static D3D11_TEXTURE2D_DESC g_desc;
// The game copies every finished picture to one "last frame" texture, and its ghosting effect blends that into the next picture. Here the
// last picture is another player's view, so ghosting is left out, or gets each view's own last picture when it's switched on in Crimson.
// Crimson's own switch isn't enough: it only stops new ghosting, and what a room made while loading stays.
static ID3D11Texture2D* g_last[4] = {}; static int g_view = -1, g_fx = 0;
static ID3D11Texture2D* Last() { return At<ID3D11Texture2D*>(0xC0B410 + 0x13A8); }
static bool Ghosting() { return g_fx == 2 || (!g_fx && activeCrimsonConfig.System.BlendingEffects.ghosting); }
static void Before(int i) { if (Ghosting() && g_had[i] && g_last[i] && Last()) ::D3D11::deviceContext->CopyResource(Last(), g_last[i]); }
static void After(int i) {
    if (!Ghosting() || !Last()) { g_had[i] = false; return; }
    D3D11_TEXTURE2D_DESC d, h = {}; Last()->GetDesc(&d); if (g_last[i]) g_last[i]->GetDesc(&h);
    if (d.Width != h.Width || d.Height != h.Height || d.Format != h.Format) { if (g_last[i]) g_last[i]->Release(); g_last[i] = 0; d.Usage = D3D11_USAGE_DEFAULT; d.CPUAccessFlags = d.MiscFlags = 0; if (FAILED(::D3D11::device->CreateTexture2D(&d, 0, &g_last[i]))) { g_last[i] = 0; g_had[i] = false; return; } }
    ::D3D11::deviceContext->CopyResource(g_last[i], Last()); g_had[i] = true;
}
static void(__fastcall* o_ghost)(float, float, float, float, uint32) = 0; static int g_ghosts = 0;
static void __fastcall Ghost(float a, float b, float c, float d, uint32 color) { g_ghosts++; if (g_view < 0 || g_fx == 1 || (Ghosting() && g_had[g_view])) o_ghost(a, b, c, d, color); }
void Fx(int mode) { g_fx = mode; }
int Ghosts() { int n = g_ghosts; g_ghosts = 0; return n; }
static bool Ready(ID3D11Texture2D* src) {
    D3D11_TEXTURE2D_DESC d; src->GetDesc(&d); auto dev = ::D3D11::device;
    if (g_all && d.Width == g_desc.Width && d.Height == g_desc.Height && d.Format == g_desc.Format) return true;
    for (IUnknown** x : { (IUnknown**)&g_copy, (IUnknown**)&g_all, (IUnknown**)&g_srv, (IUnknown**)&g_rtv }) if (*x) { (*x)->Release(); *x = 0; }
    g_desc = d; d.MipLevels = d.ArraySize = 1; d.SampleDesc = { 1, 0 }; d.Usage = D3D11_USAGE_DEFAULT; d.CPUAccessFlags = d.MiscFlags = 0; d.BindFlags = D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET;
    if (FAILED(dev->CreateTexture2D(&d, 0, &g_copy)) || FAILED(dev->CreateTexture2D(&d, 0, &g_all)) || FAILED(dev->CreateShaderResourceView(g_copy, 0, &g_srv)) || FAILED(dev->CreateRenderTargetView(g_all, 0, &g_rtv))) return false;
    if (!g_vs) {
        static const char v[] = "void main(uint i:SV_VertexID,out float4 p:SV_Position,out float2 t:T){t=float2(i&1,i>>1);p=float4(t*float2(2,-2)+float2(-1,1),0,1);}", s[] = "Texture2D x;SamplerState s;float4 main(float4 p:SV_Position,float2 t:T):SV_Target{return float4(x.Sample(s,t).rgb,1);}";
        ID3DBlob *a = 0, *b = 0; D3DCompile(v, sizeof v - 1, 0, 0, 0, "main", "vs_4_0", 0, 0, &a, 0); D3DCompile(s, sizeof s - 1, 0, 0, 0, "main", "ps_4_0", 0, 0, &b, 0); if (!a || !b) return false;
        dev->CreateVertexShader(a->GetBufferPointer(), a->GetBufferSize(), 0, &g_vs); dev->CreatePixelShader(b->GetBufferPointer(), b->GetBufferSize(), 0, &g_ps); a->Release(); b->Release();
        D3D11_SAMPLER_DESC m = {}; m.Filter = D3D11_FILTER_MIN_MAG_MIP_LINEAR; m.AddressU = m.AddressV = m.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP; m.MaxLOD = D3D11_FLOAT32_MAX; dev->CreateSamplerState(&m, &g_smp); dev->CreateDeferredContext(0, &g_def);
    }
    return g_vs && g_ps && g_smp && g_def;
}
static void Blit(ID3D11Texture2D* src, Rect r) {
    auto c = ::D3D11::deviceContext; c->CopyResource(g_copy, src); auto d = g_def; D3D11_VIEWPORT v = { r.x * g_desc.Width, r.y * g_desc.Height, r.w * g_desc.Width, r.h * g_desc.Height, 0, 1 };
    d->OMSetRenderTargets(1, &g_rtv, 0); d->RSSetViewports(1, &v); d->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP); d->VSSetShader(g_vs, 0, 0); d->PSSetShader(g_ps, 0, 0); d->PSSetShaderResources(0, 1, &g_srv); d->PSSetSamplers(0, 1, &g_smp); d->Draw(4, 0);
    ID3D11CommandList* l = 0; if (SUCCEEDED(d->FinishCommandList(FALSE, &l))) { c->ExecuteCommandList(l, TRUE); l->Release(); }
}
static void Rebuild() { // the drawing half of the game's own frame (0x4F260), without its update half
    // Not 0x5B120 (hits and walls) and 0x326380 (pushes actors out of walls and floors): once more per view and everyone is pushed too far and shakes.
    Call(0x3308A0); Call(0x332840); Call(0x3316D0, P(0xD5FB70)); Call(0x333E70); Call(0x32D850, 1);
    auto app = P(0xC8F970); auto view = At<byte8*>(0xCF2330); Call(0x332730, 0);
    Call(0x326C90, P(0xCF2F60)); At<byte8*>(0xCF2330) = view;
    Call(0x316430, P(0xCD9B80)); Call(0x4F960, app); Call(0x329380, P(0x5D1138)); Call(0x2F0440, P(0xCB89A0)); Call(0x2F0440, app + 0xC00);
    Call(0x4FAB0, app); Call(0x337AA0, P(0xD6D3D0)); Call(0x32D450, (int64_t)(signed char)Index() * 0x200 + At<int64_t>(0x5D9D50), 1);
}
static void DrawViews(byte8* cam) {
    auto view = At<byte8*>(0xCF2330); auto ctx = ::D3D11::deviceContext; byte8 keepCam[0x200], keepView[0x260]; memcpy(keepCam, cam, sizeof keepCam); memcpy(keepView, view, sizeof keepView);
    auto& wide = *reinterpret_cast<float*>(At<byte8*>(0xD6D300) + 0x60); float keepWide = wide, up[4] = { 0, 1, 0, 0 }, fov = Fov(); if (g_n == 2) wide *= 2;
    for (int i = 0; i < g_n; i++) {
        g_view = i; Before(i); memcpy(cam + 0x10, up, 16); memcpy(cam + 0x20, &fov, 4); memset(cam + 0x24, 0, 4); memcpy(cam + 0x70, g_look[i % g_players] + 0x70, 32);
        Call(0x2C7460, cam); reinterpret_cast<void(__fastcall*)(byte8*, float)>(appBaseAddr + 0x3250A0)(view, fov); Call(0x3257E0, view, cam); Rebuild();
        Call(0x335C0); if (!i) Call(0x3325C0); Index() ^= 1; Call(0x32D8C0, 1); if (i < g_n - 1) Index() ^= 1;
        Call(0x2CD40); Call(0x40DC0); Call(0x427B0, P(0xC0B410)); After(i); g_view = -1; CrimsonEfk::NextView();
        auto src = *(ID3D11Texture2D**)(At<byte8*>(0xC0B3F0) + 0x28); if (!Ready(src)) continue;
        if (!i) { float black[4] = { 0, 0, 0, 1 }; ctx->ClearRenderTargetView(g_rtv, black); }
        Blit(src, View(i, g_n)); if (i == g_n - 1) ctx->CopyResource(src, g_all);
    }
    wide = keepWide; memcpy(cam, keepCam, sizeof keepCam); memcpy(view, keepView, sizeof keepView); At<byte8*>(0xD6D300)[0x14] = 0;
}
static double Ms() { LARGE_INTEGER a, f; QueryPerformanceCounter(&a); QueryPerformanceFrequency(&f); return a.QuadPart * 1000.0 / f.QuadPart; }
// Test mode only: how long drawing takes on the processor and on the graphics card.
struct Stamp { ID3D11Query *a = 0, *b = 0, *d = 0; bool used = false; }; static Stamp g_stamp[8]; static double g_gpu = 0; static int g_gpuN = 0;
static Stamp* Begin() {
    static int k = 0; auto c = ::D3D11::deviceContext; auto& s = g_stamp[k++ & 7];
    if (!s.a) { D3D11_QUERY_DESC q = { D3D11_QUERY_TIMESTAMP, 0 }, j = { D3D11_QUERY_TIMESTAMP_DISJOINT, 0 }; ::D3D11::device->CreateQuery(&q, &s.a); ::D3D11::device->CreateQuery(&q, &s.b); ::D3D11::device->CreateQuery(&j, &s.d); }
    if (s.used) { UINT64 x = 0, y = 0; D3D11_QUERY_DATA_TIMESTAMP_DISJOINT j = {}; if (c->GetData(s.d, &j, sizeof j, 0) == S_OK && c->GetData(s.a, &x, 8, 0) == S_OK && c->GetData(s.b, &y, 8, 0) == S_OK && !j.Disjoint && y > x) { g_gpu += (y - x) * 1000.0 / j.Frequency; g_gpuN++; } }
    s.used = true; c->Begin(s.d); c->End(s.a); return &s;
}
static void Stats(double work) {
    static double last = 0, sum = 0, w = 0; static int n = 0, views = -1; double t = Ms(); int now = Active() ? g_n : 1; if (views != now) { views = now; n = g_gpuN = 0; sum = w = g_gpu = 0; last = 0; }
    if (last) { sum += t - last; w += work; n++; } last = t; if (n >= 300) { Log("views %d: frame %.2f ms, drawing %.2f ms processor, %.2f ms graphics card", now, sum / n, w / n, g_gpuN ? g_gpu / g_gpuN : 0); n = g_gpuN = 0; sum = w = g_gpu = 0; }
}
static void(__fastcall* o_play)() = 0; static void(__fastcall* o_show)(byte8*) = 0; static void(__fastcall* o_input)(byte8*) = 0; static double g_t0 = 0; static Stamp* g_s = 0;
static void __fastcall Show(byte8* r) { if (g_stats && g_s && ::D3D11::deviceContext) { auto c = ::D3D11::deviceContext; c->End(g_s->b); c->End(g_s->d); g_s = 0; Stats(Ms() - g_t0); } o_show(r); }
static void __fastcall Play() {
    if (g_stats && ::D3D11::deviceContext) { g_t0 = Ms(); g_s = Begin(); }
    auto pool = Active() ? At<byte8**>(0xC8FBD0) : 0; auto scene = At<byte8**>(0xC90E28);
    if (!pool || !pool[147] || !scene || !scene[0] || !At<byte8*>(0xCF2330) || !g_cam[0].live) { o_play(); return; }
    DrawViews(pool[147]); Show(P(0xC0B410));
}
// Reads one player's pad and turns the stick by the camera's direction: give it that player's own camera.
static void __fastcall Input(byte8* actor) {
    auto view = At<byte8*>(0xCF2330); int i = Active() && view ? Coop::Who(actor) : -1; if (i < 0 || i > 3 || !g_cam[i].live) { o_input(actor); return; }
    auto& cam = *reinterpret_cast<byte8**>(view + 0x240); auto keep = cam; cam = g_look[i]; o_input(actor); cam = keep;
}
float Yaw(int i) { return g_cam[i & 3].yaw * 57.29578f; }
void Force(int n) { g_force = n; }
void Init(bool on, bool stats) {
    g_wanted = on; g_stats = stats; o_play = reinterpret_cast<decltype(o_play)>(appBaseAddr + 0x337FA0); o_show = reinterpret_cast<decltype(o_show)>(appBaseAddr + 0x43080); o_input = reinterpret_cast<decltype(o_input)>(appBaseAddr + 0x1EBCF0); o_ghost = reinterpret_cast<decltype(o_ghost)>(appBaseAddr + 0x3D210);
    DetourTransactionBegin(); DetourUpdateThread(GetCurrentThread()); DetourAttach((void**)&o_play, Play); DetourAttach((void**)&o_show, Show); DetourAttach((void**)&o_input, Input); DetourAttach((void**)&o_ghost, Ghost); if (auto r = DetourTransactionCommit()) Log("split screen could not start (%ld)", r);
}
}
