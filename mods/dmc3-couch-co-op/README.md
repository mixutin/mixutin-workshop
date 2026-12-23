# Couch Co-op for Devil May Cry 3 (HD Collection, Steam)

Two to four players in the normal missions, on one shared camera or in split screen. Built on [DMC3 Crimson](https://github.com/berthrage/DMC3-Crimson) V0.5a.

**Needs an older version of the game.** Crimson was made for the 2018 version, and the September 2026 update moved the game's code around. The steps below put the older version in its own folder, so your normal game stays as it is.

## Set it up

**With the app:** the [Multiverse Studio app](https://0x11a.org/app), version 1.1.0 or newer, takes you through all of this: it helps you get the older version, gets Crimson's files, copies your saves, installs the mod and asks how you want to play.

**By hand:**

1. Get the older version through your own Steam account. Press Win+R, enter `steam://open/console`, and in the console that opens in Steam enter `download_depot 631510 631511 7469687047717691926`. It's about 12 GB, and Steam says where it put it when it's done (`steamapps\content\app_631510\depot_631511`).
2. Download `Crimson-0.5a-pack.rar` from [Crimson's own release page](https://github.com/berthrage/DMC3-Crimson/releases/tag/V0.5a). From it, copy these into the older game's folder: the `Crimson` folder, `SDL2.dll`, `SDL2_mixer.dll`, `libmpg123-0.dll`, and the `.pac` files in `data\dmc3\GData.afs` whose names start with `new` or `demo_`. Leave the rest, including its patcher.
3. Copy this mod's `xinput9_1_0.dll`, `Crimson.dll`, `dmc3coop.ini` and `play.cmd` into the same folder. They're in the `files` folder of the zip.
4. Back up your saves, have Steam running, and start the game with `play.cmd`. Pick Devil May Cry 3.

## Play

- **Everyone gets a controller.** Player 1 is the first one Windows sees. If one drops out, a message says whose it is, and it works again as soon as it's back. Only player 1 can pause.
- **The menu:** hold BACK (View, or the create button on a PS5 controller). Everyone has their own, and several can be open at once. Move with the d-pad or left stick, A (cross) to use, B (circle) to close.
  - **You:** Dante or Vergil, a look for that character, your colour, the button names you see, and "Go to a friend". A new character or look shows up from the next room.
  - **Everyone** (player 1 only): how many play, and shared camera or split screen.
- **Split screen:** player 1 switches it on or off in the menu, and it changes right away. Two players get half the screen each, three or four get a quarter each. Your right stick turns your own camera, and pressing it in puts the camera behind you.
- **Someone's down:** stand next to them and hold B (circle) until the ring is full. The mission only ends when everyone is down.
- **Off screen for a few seconds:** with the shared camera, you're brought back to the others. In split screen you can go your own way, and you're only brought back if you fall out of the level.
- **Lost each other in split screen?** Pick "Go to a friend" in the menu.
- **Names, colours, camera, reviving and health:** `dmc3coop.ini` in the game folder.

Items, orbs, moves, guns, new weapons and Devil Trigger are for the whole team: what one player buys, finds or uses counts for everyone who is standing. Only player 1's style points are saved.

With more players, enemies and bosses get more health. Normal difficulty:

| Players | Enemies | Bosses |
|---|---|---|
| 2 | 1.5x | 1.6x |
| 3 | 2x | 2.2x |
| 4 | 2.5x | 2.8x |

Easy is lower and the harder modes are higher. All of it can be changed in the ini.

Split screen turns itself off for cutscenes, menus, mission 18 and the credits, and comes back afterwards. It draws the game once per player, so it needs a faster PC than the shared camera does.

The mod doesn't go online. Crimson's own check for updates is turned off, because this is a changed version of it.

## Community looks

Make a folder in `skins` next to `dmc3.exe` for each one and put its `pl0xx.pac` in it, for example `skins\Raiden\pl000.pac`. It then shows up in Dante's looks. Vergil only has the game's own three. The game's own files aren't changed.

These are downloaded from Nexus Mods with your own account. Their authors don't allow re-uploading, so they aren't included here. **None of them has been tested with this mod yet.**

- [Dante from DMC2, "3 Face"](https://www.nexusmods.com/devilmaycryhdcollection/mods/180) by vainiuss1, based on a mod by Che (`pl018`)
- [Dante's DMC4 outfit, without the Devil Bringer](https://www.nexusmods.com/devilmaycryhdcollection/mods/236) by spiderlink12 (`pl015`)
- [Raiden from MGS4](https://www.nexusmods.com/devilmaycryhdcollection/mods/66) by rhen7 (`pl000`)
- [Shirted Dante](https://www.nexusmods.com/devilmaycryhdcollection/mods/9) by ThinRedPaste, uploaded by Garlow (`pl000`, `pl011`, `pl013`)

## Tested so far

With simulated controllers in the real game: 2, 3 and 4 players, room changes, reviving, everyone down, a mission's end and the next one's start, and the fights with Cerberus, Agni & Rudra, Vergil (mission 7), Beowulf and Lady. In split screen: 2, 3 and 4 players, switching it on and off, reviving, falling out of the level, players far apart, cutscenes, the pause menu, rooms in missions 1 to 19, and parts of the fights with Cerberus and Arkham. Doppelganger's fight starts properly, but hits on him weren't tested.

Versions 1.1.0 and 1.1.1 were also played briefly with two real PS5 controllers through DS4Windows, which is where the problems fixed in 1.1.1 and 1.2.0 turned up. What's new in 1.2.0 has only been tested with simulated controllers: the menu with 2 and 4 players, both cameras, switching between Dante and Vergil, the ghost image in 11 rooms of 6 missions, and items and upgrades with 2 and 4 players, over room changes, mission changes and loading a save.

Not tested yet: a longer game with real controllers, the community looks above, the other bosses, walking through every kind of door, and playing the whole game from start to finish.

What changed in each version is in [the changelog](https://github.com/mixutin/mixutin-workshop/blob/main/mods/dmc3-couch-co-op/CHANGELOG.md).

## Uninstall

Press Remove in the app. A copy of your settings, your progress and any files you added stays in the app's folder. If you did it by hand, delete the files you copied in steps 2 and 3. You can also delete the older game's whole folder. No original game file is changed. Saves are kept by Steam and shared with your normal game.

## Credits

This is a changed version of DMC3 Crimson, not the original. Please don't report its problems to Crimson's authors.

- **DMC3 Crimson:** Berthrage, Siyan, deepdarkkapustka, Darkness, Charlie, The Hitchhiker, RaccMoon and Lenam (C-Team), with Dany Sterkhov, Che, Cynuma, Omar Nabelse, Vainiuss1, Adil, Airdragon, Tihan and Garuda
- **DDMK**, which Crimson builds on: serpentiem
- **DMCHDFix**, also part of Crimson: Lyall

Extra players, their controls and the shared camera are Crimson's work. This mod adds split screen, the tags and bars, reviving, bringing players back, shared items, the menu, the `skins` folder, and the enemy and boss health.

## Build

`build.cmd` makes the loader (Visual Studio 2022). For `Crimson.dll`, get Crimson's source at tag V0.5a, apply `crimson-changes/changes.patch` with `git apply --ignore-whitespace`, put `Coop.cpp`, `Coop.hpp`, `Split.cpp` and `Split.hpp` in its `src` folder, and build it the way its readme says.
