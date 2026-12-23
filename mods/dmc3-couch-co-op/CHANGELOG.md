# Changelog

## 1.2.0 (23 December 2026)

Fixed:

- Split screen no longer shows a faint ghost of another player's view. It appeared after opening Options from the pause menu, when the game's own ghosting effect mixed the last drawn picture into the next player's view.
- Four Blue Orb Fragments now raise everyone's health. Before, only player 1's went up.
- Vital Stars, Devil Stars, green orbs and white orbs now help everyone who is standing. Stars and white orbs used to reach only player 1, and a green orb did nothing for the others when player 1 was full. They can also be used when only a friend needs them.
- Green orbs no longer push players 2 to 4 past their maximum health.
- Player names and skin folders with letters like å, ä, ö, é or ñ now show correctly. `dmc3coop.ini` can also be saved as UTF-8, and then names in Polish or Cyrillic letters work too.
- Vergil players now get the look they pick. Before, the picker offered them Dante's outfits, and picking one did nothing.

New:

- A new BACK menu: bigger, in sections, with the choice in use marked. It works in split screen and with the shared camera, for several players at the same time.
- Choose Dante or Vergil in the menu. It counts from the next room.
- Three looks for Vergil: his normal one, coatless and Corrupted Vergil.
- Change your own colour in the menu.
- Button names for Xbox, PlayStation or both, in the menu and when reviving. PS5 controllers look like Xbox ones to the game through DS4Windows, so you choose it yourself.
- The menu also works with the left stick, and the button that closes it no longer makes your character act.

Known: only player 1's style points are saved. Crimson does this on purpose. Style levels bought in the shop count for everyone.

To update, replace `Crimson.dll`. Your `dmc3coop.ini` can stay.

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
