// Added by dmc3coop (Mixutin). Not part of the original DMC3 Crimson.
#pragma once
#include "Core/Core.hpp"
namespace Split {
struct Rect { float x, y, w, h; };                                      // part of the window, 0 to 1
void Init(bool on, bool stats);
void Want(bool on);                                                     // the setting
bool Wanted();
bool Active();                                                          // really drawing split right now
int Count();                                                            // number of views
Rect View(int i, int n);
void Stick(int player, short x, short y, bool behind);                  // right stick, and a press that puts the camera behind the player
void Tick(int players, float dt, bool allowed);                         // once per game frame: moves the cameras
bool Project(int view, float x, float y, float z, float& sx, float& sy); // world to a spot in a view, false when it isn't in sight
float Yaw(int player);                                                  // test mode: where that camera is, in degrees
void Force(int n);                                                      // test mode: this many views
void Fx(int mode);                                                      // test mode: 1 = ghosting the way 1.1.1 drew it, 2 = per view, 0 = normal
int Ghosts();                                                           // test mode: how often the game asked for ghosting since the last call
}
