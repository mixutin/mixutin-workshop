# Devil May Cry HD Collection - Baby Mode (Steam version)

One button, full combos. Press, mash or hold the melee attack button and the character does the combo, on any difficulty. Works in Devil May Cry 1, 2 and 3.

**Play:** start the game from Steam as usual. "BABY MODE ON" shows when it's on. Attack with Y / Triangle, or whatever button or key you use for melee.

- **On and off:** F8 on a keyboard, or press both sticks in (L3 + R3) on a controller. Off means the normal game.
- **Your buttons still work:** move, jump, lock on, shoot and use styles yourself whenever you like.
- **Difficulty:** stays what you picked. Enemies and damage are not changed.

## What it does in each game

- **Devil May Cry 1:** turns on the game's own Easy Automatic combos on every difficulty, and mixes in gunfire and jump attacks when an enemy is targeted.
- **Devil May Cry 2:** this one has no automatic mode, so the mod plays the combos itself: mixed sword strings, launchers, air attacks, lunges and gunfire.
- **Devil May Cry 3:** turns on the game's own Automatic combos on every difficulty.

Moves come from the weapon you have equipped.

## Settings

`babymode.ini` in the game folder. Changes are used the next time the game starts.

| Setting | Does |
|---|---|
| `enabled` | 1 = on when the game starts |
| `key` | on/off key: F1 to F24, a letter, a number, or a name like Insert or Home |
| `pad_toggle` | 1 = L3 + R3 switches it on and off |
| `hold` | 1 = holding attack keeps the combo going |
| `sound` | 1 = short sound when switching |
| `dmc1`, `dmc2`, `dmc3` | 0 = start that game with baby mode off |

**Install:** copy `build\dinput8.dll` and `babymode.ini` next to `dmc1.exe`, `dmc2.exe` and `dmc3.exe`.

**Uninstall:** delete `dinput8.dll`, `babymode.ini` and `babymode.log` from the game folder. No game file or save is changed.

**Known limits**
- Works with the September 2026 update and the original 2018 version on Steam. On any other version it does nothing.
- Can't be used with another mod that brings its own `dinput8.dll`.
- With the DMC3 co-op mod: player 1 can hold or mash. Player 2 has to mash; holding gives one attack. Only player 1 can switch it with L3 + R3, and the co-op health bar covers part of the message.

## Tested so far

In real fights, with a simulated controller, not a real one:

- **DMC1:** nonstop combos on Normal and Dante Must Die, including the boss Nero Angelo, with sword strings, gunfire and jump attacks. Not tested: gunfire and jump attacks on Dante Must Die, most weapons, most bosses.
- **DMC2:** varied nonstop combos with Dante on Normal and Lucia on a harder setting, against the wolf boss in mission 5. Not tested: ordinary enemies, most bosses, other weapons, every difficulty one by one.
- **DMC3:** combos on Easy, Normal and Dante Must Die with Rebellion; Cerberus and Agni & Rudra also work. Not tested: Nevan, Beowulf, Vergil.
- **2018 version:** nonstop combos in all three games on Normal, and on a harder setting (Dante Must Die in DMC1 and DMC3; a harder setting with Lucia in DMC2). In DMC1 on Dante Must Die the boss was out of reach, so the combos ran but no hits were seen. DMC3 was tested with Rebellion only.
- **With the DMC3 co-op mod (2018 version):** two players in the first fight on Normal. Longer play, bosses and more players not tested.
- **All three, both versions:** L3 + R3 switches it on and off, and the message shows. Off gives the normal attacks.
- **Not tested in any game:** a real controller or keyboard, F8 while playing, the sound, starting from the Steam launcher.

Baby mode doesn't dodge or block. Bosses can still knock you down.

## Build it

Needs Visual Studio 2022 with the C++ tools. Run `build.cmd`; it makes `build\dinput8.dll`.

MIT license. The public ddmk and Crimson projects were read to understand the games. No code from them is used.
