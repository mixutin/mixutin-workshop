---
title: Fitting four players into a two-player game
date: 2026-12-22
author: michael
summary: LEGO Star Wars has room for eight characters in a party. Its loops just stop counting at two.
image: /shots/level2.webp
alt: Four players in level 2, each with a name tag, hearts and stud count.
---
LEGO Star Wars: The Complete Saga is a two-player game. Player three can't join, no matter how many controllers you plug in. My [4 Players mod](/mods/lsw-4-players) changes that, and the surprising part is how much of the work the game had already done.

## The room was already there

In memory, the game keeps eight party slots and 64 blocks for reading controls. That's plenty for four people. But everywhere the game goes through its human players, the loop ends after the second one.

So the mod doesn't build a new multiplayer system. It moves the end of those loops, and turns party slots three and four into humans using the same path the first two take.

## One camera for everybody

The game's camera knows how to keep two characters in view. Its tables hold exactly two, so it can't be told about four.

The trick is to lend it the right two. On every frame the mod measures the distance between all the players, picks the two who are furthest apart, and hands those to the camera. Whoever stands between them is in view too.

The first version of that idea has a problem: if two pairs are almost equally far apart, the camera flickers between them. The pair now only changes when another one is clearly further apart.

## Whose studs are these?

The game saves two stud totals, and everything you buy comes out of them. Adding two more would have meant changing the save files.

Instead, player three's studs stay part of the first total and player four's part of the second. The mod remembers how much of each total is theirs and shows everyone their own number. Saving and shopping never notice.

## The invisible Jar Jar

In level 2, player three turned up as an invisible Jar Jar Binks. The level lists him as a companion from the start, but keeps him switched off until the story reveals him. The mod saw a free character and gave him to a player.

Now extra players get a copy of the two heroes, and Jar Jar arrives when he's supposed to.

## Two keyboards, two players

Windows normally treats every keyboard as one big keyboard. The mod reads each one separately and turns it into a pretend controller, so two people with two keyboards are two players.

## What's still missing

Doors, buttons and story moments mostly look at players one and two. Shops and arcade mode are still for two. The testing so far was done with simulated controllers and keyboards, so if yours does something odd, [open an issue](https://github.com/mixutin/mixutin-workshop/issues).

The mod is two files next to the game and changes nothing else on disk. [All of the code is on GitHub](https://github.com/mixutin/mixutin-workshop/tree/main/mods/lsw-4-players).
