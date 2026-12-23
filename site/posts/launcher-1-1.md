---
title: Our launcher has one new rule: don't lose your stuff
date: 2026-12-23
author: michael
summary: The app is now called Multiverse Studio and can walk you through the hard installs. While building it, one of our tests deleted my own co-op setup.
image: /shots/launcher-setup.webp
alt: The Multiverse Studio app asking how much easier Barotrauma should get, with the choices A little, Clearly and Very.
---
[Version 1.1.0 of our app](/app) is out. It has a new name, Multiverse Studio, and it can now set up mods that need more than one click.

## The mod that needed instructions

[Couch Co-op](/mods/dmc3-couch-co-op) for Devil May Cry 3 is a pain to install by hand. It needs the 2018 version of the game, which is a 12 GB download through Steam's console. It needs files from another mod, DMC3 Crimson. Then everything has to end up in the right folder.

Now the app shows you each step. It copies the command for Steam, follows the download, gets Crimson's files from their own GitHub page and checks everything before it installs. You can close it halfway and carry on later. Your normal game isn't touched.

## The test that deleted my game folder

A test for the app was meant to clean up a made-up game folder. It found my real one instead, and removed Couch Co-op and Crimson from it. That was 822 files, from the copy my brother and I play on.

Everything came back except one log file, and our save was fine. The tests that open the real app now refuse to run unless they get a made-up Steam folder. But it made me wonder what the app could do to somebody else's files.

## Trying to lose files on purpose

So we built made-up games and did random things to them: install, change a setting, turn off, update, remove. We stopped the app halfway, like a power cut would, and locked files while it was working. After every step, a program looked for each of the player's files by its contents.

After about 21,000 steps, it had found a few ways to lose something. The worst ones were about skins you had added yourself. If you turned the mod off and then removed it, the app deleted your only copy.

Fixing them one by one didn't feel like enough, so there's one rule now: **Remove never deletes the last copy of anything that didn't come with the mod.** Your settings, progress and skins are copied to a folder first, and the app tells you where. Thousands more random steps haven't lost a file since, and a short version of that test now runs every time we change the app.

## New in the mods

- **[Couch Co-op 1.2.0](/mods/dmc3-couch-co-op):** when we played in split screen, a faint ghost of the other player's view showed up. The game's own ghosting effect was mixing one player's picture into the next one's. That's fixed. Health upgrades now count for everyone, and there's a bigger menu where you can pick Dante or Vergil.
- **[Easier Barotrauma 1.1.0](/mods/barotrauma-easy):** choose how much easier it gets: a little, clearly or very.
- **[Baby Mode 1.0.1](/mods/dmc-baby-mode):** the same mod, now with help setting it up.

## Not tested yet

Nobody has gone through the guided Couch Co-op setup with the full 12 GB download yet. We tested it with small stand-in files. If you try it, [tell us how it went](/forum/new?kind=help&about=dmc3-couch-co-op). You don't need an account.

Already have the app? Open it and press "Update app to 1.1.0". Your mods and settings stay. The changelogs have the details: [the app](https://github.com/mixutin/mixutin-workshop/blob/main/app/CHANGELOG.md), [Couch Co-op](https://github.com/mixutin/mixutin-workshop/blob/main/mods/dmc3-couch-co-op/CHANGELOG.md), [Easier Barotrauma](https://github.com/mixutin/mixutin-workshop/blob/main/mods/barotrauma-easy/CHANGELOG.md) and [Baby Mode](https://github.com/mixutin/mixutin-workshop/blob/main/mods/dmc-baby-mode/CHANGELOG.md).
