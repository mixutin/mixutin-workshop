---
title: I'm experimenting with Lore, Epic's version control
date: 2026-12-24
author: michael
summary: It keeps the history of a project like Git does, but it's built for games and their huge files. Here's why I'm trying it.
image: /shots/trying-lore.webp
alt: Two versions of one big file, drawn as rows of blocks. Version 2 has one new block and reuses the rest from version 1.
---
Yesterday I wrote that [I'm learning Unreal Engine](/blog/learning-unreal). Today's experiment is [Lore](https://lore.org/), a version control system from Epic Games, the company behind Unreal.

Version control remembers every version of a project. You can go back when something breaks, and several people can work on the same thing without overwriting each other. Our open source code is in Git, on [GitHub](https://github.com/mixutin/mixutin-workshop).

## Why not just Git?

Git is great for code. A game is also models, textures, sound and maps, and those files are big. Git needs an add-on called LFS to handle them well. Lore is made for projects that mix code with big files.

## What caught my eye

- **Big files are split into chunks.** Change part of a big file, and the chunks that stayed the same can be reused instead of stored again.
- **You download what you need.** You don't have to fetch a whole project before you start.
- **Branches are light.** Trying a wild idea on the side doesn't copy all the files.
- **It can run on your own PC.** For local use you don't need a cloud account.
- **It's open source.** It has the MIT license, the same one we use for our own code.

## The catch

Lore hasn't reached version 1.0, and Epic says that parts of it can still change between releases. File locks, which tell others you're working on a file, only warn people for now and don't stop them.

So this is an experiment, not a move. Our code stays on GitHub.

## What's next

I'm only getting started, so I have no results or speed tests to show. When I know what works and what doesn't, I'll write about it here.

Have you tried Lore? Tell me how it went, [on the forum](/forum/new?kind=talk). You don't need an account.
