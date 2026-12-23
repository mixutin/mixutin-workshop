# Changelog

## 1.1.1 (23 December 2026)

Fixed:

- Players and enemies no longer shake up and down in split screen.
- The name and health bar over a player's head no longer jumps when players stand close together or jump. With the shared camera it was also drawn a frame late and at the wrong zoom.
- Friends are no longer pulled into the air when player 1 jumps right after a pause or an item screen.
- The game no longer ends with an error when you close it.
- A controller that drops out lets go of its buttons, and works again when it's back.

New:

- A message on screen says whose controller is disconnected.

Known: when two players cross, their bars can overlap for about 0.3 seconds. A controller that comes back in a different order could swap two players.

Corrected: the readme said Crimson asks its website for updates when the game starts. That has been turned off since 1.0.0.

To update, replace `Crimson.dll`. Your `dmc3coop.ini` can stay.

## 1.1.0 (23 December 2026)

New:

- Split screen for two to four players. Player 1 turns it on or off in the BACK menu, or you can set it in `dmc3coop.ini`. The shared camera is still the default.
- "Go to a friend" in the BACK menu, for when you lose each other.

## 1.0.0 (22 December 2026)

First version: two to four players, a shared camera, names and health bars, reviving, a look picker, and enemy and boss health that grows with the group.
