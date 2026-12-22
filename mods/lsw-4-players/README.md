# LEGO Star Wars: The Complete Saga - 4 players on one screen (Steam version)

**Play:** start the game from Steam as usual. Any mix of controllers and keyboards works, up to four players. Everyone shares one camera.

- **How many players:** LB / RB on the title screen or in the pause menu (Q / E or F7 on a keyboard). The choice is remembered.
- **Join:** press START on a controller / Enter on a keyboard. Leave with Pause > Drop Out.
- **Names over heads:** change `p1=` to `p4=` in `lsw4p.ini` in the game folder.
- **Left behind:** anyone off screen for a few seconds is moved back to the group.
- **Studs:** every player has their own count next to their portrait, and loses their own studs when they die. Everything is still added to the shared total at the end of a level.
- **Story companions:** when a level hides a companion until later (Jar Jar in level 2), players 3 and 4 get a copy of the two heroes instead. The companion turns up as usual, played by the computer.

## Keyboards

Each keyboard plugged into the PC is its own player. This replaces the game's built-in keyboard controls.

| Key | Does | Controller button in the game's hints |
|---|---|---|
| W A S D or arrows | move | stick |
| Space | jump | A |
| J | attack / shoot | X |
| K | Force / build / special | B |
| L | swap character | Y |
| Q / E | previous / next | LB / RB |
| Enter | join, pause, choose in menus | START / A |
| Esc | pause | START |
| Backspace | back in menus | B |

Change them under `[keys]` in `lsw4p.ini` in the game folder. `enabled=0` under `[keyboards]` brings back the built-in controls.

## Friends online (Steam Remote Play Together)

- Only the host needs the game and this mod.
- The host starts the game and invites friends from the Steam overlay.
- For a friend without a controller, the host must allow that friend's keyboard in the Remote Play panel.
- The host can use a controller or their own keyboard at the same time.
- Only one online friend can be on a keyboard. Two would control the same character.

**Lost controller:** the game pauses. Reconnect it, or press START / Enter on a free controller or keyboard to take over. If the player has left, anyone still playing can press START to carry on without them.

**Uninstall:** delete `dinput8.dll`, `lsw4p.ini` and `lsw4p.log` from the game folder. No game file is changed.

**Known limits**
- Doors, buttons and story triggers mostly look at players 1 and 2.
- Raising the player count in the middle of an area adds the new characters in the next area.
- If a level has too few characters, players 3 and 4 get copies.
- Shops, character select and arcade mode are still for two players.
- `split=1` in `lsw4p.ini` turns on an experimental split screen for 3-4 players. It is not finished.

## Build it

Needs Visual Studio 2022 with the C++ tools. Run `build.cmd`; it makes `build\dinput8.dll`. Copy that and `lsw4p.ini` next to `LEGOStarWarsSaga.exe`.

The windowed test mode follows the approach of LEGO Star Wars Online (MIT).
