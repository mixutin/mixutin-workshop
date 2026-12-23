// Added by dmc3coop (Mixutin). Not part of the original DMC3 Crimson.
#pragma once
#include "Core/Core.hpp"
#include "Vars.hpp"
#include "Xinput.h"
namespace Coop {
void Init();                                                  // after Crimson's own config is loaded
void Tick();                                                  // once per game frame
void Draw();                                                  // once per drawn frame
void FilterPad(DWORD player, XINPUT_STATE* state);            // downed players and open menus don't move
void LostPad(DWORD player);                                   // no controller there right now: let go of everything it held
float PlayerDamage(PlayerActorData& actor, int player, float damage);
float EnemyDamage(byte8* hitPointsAddr, float damage);
uint8 Costume(uint8 player, uint8 character, uint8 fallback); // costume slot this player picked for Dante or Vergil, asked when they are created
byte8* SkinFile(uint8 player, uint32 index);                  // part of a community skin, 0 = use the game's own
bool IsDown(uint8 player);
bool Enabled();
std::string Letters();                                        // every letter in the names, so the font can load them
bool Playing();                                               // in a fight or walking around, not in a scene or menu
struct Body { float x, y, z, yaw, tx, ty, tz; bool lock; };
bool Where(int player, Body& b);                              // where a player stands, which way they face and what they are locked on to
int Who(byte8* actor);                                        // which player this is, -1 = none
float EnemyHealth();                                          // how many times normal health, for the results screen
float BossHealth();
}
