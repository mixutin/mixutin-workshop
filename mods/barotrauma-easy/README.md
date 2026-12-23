# Easier Barotrauma

A Barotrauma mod by Mixutin that makes every difficulty easier. Made for game version 1.15.41.0.

## Get it

- **With the app:** open [Easier Barotrauma](https://0x11a.org/mods/barotrauma-easy) and press Install with the app. It asks how much easier you want it.
- **By hand:** download the zip from the same page and copy the `LocalMods` folder inside `files` into the game's folder (in Steam: right-click Barotrauma, Manage, Browse local files). That's the normal strength. The other two are in `variants`, each with its own `LocalMods` folder.

## Turn it on

1. Start Barotrauma and open **Mods** in the main menu.
2. Move **Easier Barotrauma** to the enabled side and press **Apply**.
3. Play. A small green icon should show up for a moment when a round starts.

If you use other mods, keep this one near the top of the list.

## What changes

| | light | **normal** | big |
|---|---|---|---|
| Crew health | +25% | **+50%** | +100% |
| Extra healing of wounds and burns, per second | 0.05 | **0.1** | 0.25 |
| Medicine works better | +25% | **+50%** | +100% |
| Bad effects wear off faster | 15% | **25%** | 40% |
| You can hold your breath longer | +50% | **+100%** | +200% |
| Mission pay | +25% | **+50%** | +100% |
| Selling to shops | +15% | **+30%** | +35% |
| Shop and shipyard prices | -10% | **-20%** | -30% |
| Extra money, once per campaign | 4,000 | **8,000** | 16,000 |
| Starting supplies | x1.5 | **x2** | x3 |
| Bonus loot from creatures and containers, about | +35% | **+60%** | +120% |
| Rare finds in the bonus loot | x1.5 | **x2** | x3 |

- Bonus containers are in wrecks, ruins, beacon stations, abandoned outposts and pirate subs. Normal outposts are left out: things there belong to someone, and bonus items wouldn't count as stolen.
- Oxygen tanks last as long as before. Only holding your breath got easier.
- It should also work in a campaign you already started: the extra money comes the next time you play it, but the starting supplies are only for new campaigns.

## Change how easy it is

**In the app** (1.1.0 or newer): close the game, open Easier Barotrauma under My mods and pick another one. If you put the mod in by hand, press "Add it here" first. The app keeps the strength you have.

**By hand:** download this repository (Code, Download ZIP), close the game and double-click `Change strength.cmd` in `mods/barotrauma-easy`. For your own numbers, edit `strengths.json`, run `python build.py`, then `Change strength.cmd`. The app doesn't know your own numbers: when you add the mod there or change the strength, it puts its own files in.

## With friends

The host needs the mod turned on. Friends don't have to install anything: when they join, the game asks to download it from the host, and they press yes. Everyone in the game gets the same bonuses.

## Turn it off

Disable it in **Mods**. The bonuses go away and the money and items you got stay. To delete it, press Remove in the app, or remove `LocalMods\Easier Barotrauma` from the game's folder.

## How it's made

Plain XML, no Lua or C#. `build.py` reads the installed game (it never changes it) and writes the mod in three strengths to `presets/`. Almost everything is added next to the game's own content. Only the three starting supply lists (easy, normal, hard) are replaced, so another mod that changes those will clash with this one. After a big game update, run `build.py` again. `build.cmd` puts the strengths in place for publishing.

## Tested

On game version 1.15.41.0, in a separate copy of the game without Steam:

- **Loading:** no errors from the mod, in the real game and in the dedicated server.
- **Single-player (normal):** a new Hard campaign got the health, prices, breath, supplies, faster healing and 8,000 extra, and running the money event again gave nothing more.
- **Server, with and without the mod:** health, shop prices, starting supplies, mission pay (3,500 became 5,249), healing speed and loot from 40 each of four creatures. Light and big were checked for health, pay or prices the same way.
- **Friend joining:** a second copy without the mod downloaded it from the server and had 150 health.

Not tested: a long campaign, saving and loading, levelling through several outposts, finishing a mission for real, hosting through Steam, the Mods menu by hand, other mods at the same time, and how the balance feels. Medicine, bad effects and breath were read as numbers in the game, not timed.
