---
title: Why split screen made everyone shake
date: 2026-12-23
author: michael
summary: The first try with real controllers turned up four bugs in my Devil May Cry 3 mod. All four are fixed in 1.1.1.
image: /shots/dmc3-split-two.webp
alt: Split screen with two players fighting Cerberus, each half following its own player.
---
[Couch Co-op](/mods/dmc3-couch-co-op) puts two to four people in Devil May Cry 3, a game made for one. Version 1.1.0 added split screen, and it had passed its tests with simulated controllers. Then two of us sat down with real ones, and the characters bounced up and down.

## Pushed out of the floor twice

The game draws one picture per frame. For split screen, the mod runs the drawing part of the frame once more for every extra player.

That part does more than draw. It also checks who hit what, and pushes characters out of walls and floors. With two views everyone got pushed twice per frame, a little too far each time, so they shook on every single frame. With the shared camera it never happened.

Now the extra views only draw. The pushing happens once per frame, as the game intended.

## The health bar that jumped

Every player has a name and a health bar over their head. When two bars overlapped, the mod moved one out of the way by a whole bar's height at once, and back again a moment later. In a fight that meant jumps of 50 to 120 pixels.

Now the bars slide apart as players get closer, and whoever is on top stays there until you've clearly swapped places.

Jumping had its own problem. When a character jumps, the game moves their position by about half their height in one frame, while the body you see moves smoothly. The bar followed the position. Now it follows the body.

## A pause that looked like a new room

Some rooms start on a ledge, and the other players could fall off it. So for the first two and a half seconds in a room, the mod brings anyone far below player 1 back up.

To the mod, coming back from a pause looked just like entering a room. If player 1 jumped right after a pause, everyone else was suddenly "far below" and got pulled into the air. The mod now checks whether player 1 is still in the same spot, and only helps while they're standing on the ground.

## An error on the way out

The game also ended with an error every time you closed it. Two things were cleaned up in the wrong order, after the parts they needed were already gone.

## And one that wasn't a bug

One of us suddenly couldn't move after a pause. The controller had lost its connection, and nothing on screen said so. The mod can't fix a loose cable, but it now shows whose controller is gone, and lets go of any buttons it was holding.

## Still to do

The fixes were measured in the real game, but with simulated controllers again. When two players cross, their bars can still overlap for about 0.3 seconds. If you find something else, [open an issue](https://github.com/mixutin/mixutin-workshop/issues).

[Version 1.1.1](/mods/dmc3-couch-co-op) is out now, and [the changelog](https://github.com/mixutin/mixutin-workshop/blob/main/mods/dmc3-couch-co-op/CHANGELOG.md) has the short version.
