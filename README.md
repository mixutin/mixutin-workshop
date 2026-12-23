# Multiverse Studio

Multiverse Studio is an AI accelerated indie studio making games, mods and open source apps. Here are our game mods, the Windows app that installs them, and the site at [0x11a.org](https://0x11a.org). It was called Mixutin Workshop until December 2026, and some file and folder names still say so.

Want to help? [Open an issue](https://github.com/mixutin/mixutin-workshop/issues), send a pull request, or post on [the forum](https://0x11a.org/forum).

![The app's home page with the 4-player mod for LEGO Star Wars](site/public/shots/app.webp)

**Just want the mods?** Get the app from [0x11a.org/app](https://0x11a.org/app).

| Folder | What it is |
|---|---|
| [`mods/`](mods) | The mods: [4 Players](mods/lsw-4-players) for LEGO Star Wars: The Complete Saga, [Couch Co-op](mods/dmc3-couch-co-op) and [Baby Mode](mods/dmc-baby-mode) for Devil May Cry HD Collection, and [Easier Barotrauma](mods/barotrauma-easy) |
| [`app/`](app) | The mod manager. C# and WPF, one exe, nothing else to install on Windows 10 and 11 |
| [`site/`](site) | The website and download server. A Cloudflare Worker with D1 and R2 |
| [`tools/`](tools) | `publish.mjs`, which puts a mod, the app or [Pulsar](https://github.com/mixutin/pulsar) on the site, and `mirror.mjs`, which copies the programs in `site/src/mirror-files.ts` from their official pages |

## How the app treats your game

- Nothing is touched until the download matches the published SHA-256.
- A file that was there before a mod is kept, and put back when the mod is turned off.
- If something fails halfway, everything goes back to how it was. If the PC loses power, the next start cleans up.
- A file that something else changed later is left alone, and the app says so.
- It never changes a game that is running.
- A mod for an older copy of a game goes into that copy, never into your normal game.
- Steam downloads the older copy itself. The app gives you the command to paste and checks the result. It never sees your Steam sign-in and never controls Steam.
- Files from someone else's mod come from its own GitHub page, or from you. The app checks them and only takes out the ones the mod needs.

## Build

The app needs Visual Studio 2022 or its Build Tools:

```powershell
powershell -ExecutionPolicy Bypass -File app\build.ps1 -Test
```

The site needs Node 22 or newer. Build the mod first (`mods\lsw-4-players\build.cmd`), then:

```powershell
cd site
npm ci
npx wrangler d1 migrations apply DB --local
node ..\tools\publish.mjs lsw-4-players --local
node ..\tools\mirror.mjs --local
npm run dev
```

Load the test news with `npx wrangler d1 execute DB --local --file test/news.sql`. With the site running on port 8787, `npm test` checks it. Set `MIXUTIN_SERVER=http://127.0.0.1:8787` and `MIXUTIN_DATA=<an empty folder>` to run the app against it.

To try mods that need steps first without the real game, run `node app\test\stand-in.mjs <an empty folder>`. It makes a small Steam folder with stand-in games, serves the mods in `mods/*/build` on port 8790 and stays on. `app\test\guided.ps1 -Root <that folder> -Server http://127.0.0.1:8790` then goes through Baby Mode, Easier Barotrauma and Couch Co-op in the real window, and `app\test\ui.ps1` does the same for 4 Players. They use Windows' accessibility tools, not your mouse, and never open Steam.

## Add a mod

Make a folder in `mods/` with a `mod.json` (what the app needs), a `page.json` (what the site shows) and the files. The card gets the game's own art from Steam, unless `page.json` names a `cover` in `site/public/shots`. Then run `node tools\publish.mjs <id>`. A published version can't be changed, so raise the version number for every release. It refuses a `.dll` or `.exe` that's empty, far too small or without its `marker`, so a stand-in can't go out by mistake.

In `settings`, a group with `"setup": true` is asked right after installing. The rest is on the mod's page. A field can have `labels` for its `options`, and `need` hides it until another setting is high enough, such as player 4's name.

A mod can come in `variants`, such as [Easier Barotrauma](mods/barotrauma-easy/mod.json) in three strengths. The app asks for one after installing and swaps the files when you pick another. The default one is built to the usual place, the others to `build/variants/<id>/`. A `marker` is text that only that variant's files have, so the app recognises one that's already in the game. `game.madeFor` is the game version the mod was made for, and the app warns when yours is another. App 1.0 ignores both and installs the default, so these mods can stay in format 1.

A mod that needs something first uses `"format": 2` in `mod.json`. App 1.0 doesn't see those mods, 1.1 and newer do. [Couch Co-op](mods/dmc3-couch-co-op/mod.json) uses all of it:

| Field | What the app does |
|---|---|
| `game.copy` | Asks for an older copy of the game through Steam's console: its `depot` and `manifest`, how many `files` and bytes, and the hashes in `check` that prove it's complete and the right one |
| `pack` | Gets an archive from another mod's GitHub release, or takes the one you downloaded. `url`, `size` and `sha256` must match. `take` lists the files to use, and `files`, `room` and `contents` say what comes out |
| `made` | Files the mod writes while you play. They're put aside while it's off. When it's removed, they go to `copies` in the app's folder, with any other file that didn't come with the mod |
| `saves` | Offers to copy the game's saves first |
| `controllers` | Shows the connected controllers in player order, and DS4Windows for PlayStation ones |
| `guide` | Short tips after the setup and on the mod's page. Works in format 1 too |

That's the whole list. A manifest can't contain commands or scripts, and a wrong one is refused by both `publish.mjs` and the app.

Members are in `site/src/members.ts`. Each one gets a portfolio and a blog of their own on the site: their projects, mods and posts show up there by themselves. Blog posts are Markdown files in `site/posts`, listed in `site/src/blog.ts`, with the member who wrote them as `author`. Members without access here can send a post as a pull request. Projects are in `site/src/projects.ts` and skills in `site/src/skills.ts`. After a change there, run `npx wrangler deploy` in `site`.

The [privacy policy](https://0x11a.org/privacy) and [terms](https://0x11a.org/terms) are in `site/legal`. If the site, the app or the bot starts to store something new, change them too, with a new date in `site/src/legal.ts`.

The [AI news](https://0x11a.org/news) makes itself. A scheduled task on Claude follows `tools/news.md` every morning: it reads the news feeds, writes the stories and pushes them to the branch `claude/news`. Its cloud environment must allow the hosts in `SOURCES`, plus `hn.algolia.com` and `0x11a.org`. From 4:15 UTC, `site/src/gather.ts` picks them up on a Cloudflare Cron Trigger and drops every story whose links, names or numbers aren't in the articles. When there is no news from Claude, a model on Workers AI writes it at 5:15 or 6:15, and at 8:15 the site settles for the sources' own headlines. `DAY_LIMIT` keeps that backup at 4,000 of the 10,000 neurons that Workers AI gives for free each day, so it never costs anything by itself. Keep that in mind if other projects on the account use Workers AI too.

The same job sends the news to the Discord servers that use the bot, [Horizon](https://0x11a.org/discord) (`site/src/bot.ts`). It has no program that stays online: Discord sends commands and clicks to the site. To connect your own, make an app on the [Discord developer page](https://discord.com/developers/applications), run `node tools\discord.mjs` and paste its bot token. Run it again after a change to the commands or the picture.

To take a day off the site, run `npx wrangler d1 execute DB --remote --command "UPDATE news SET hidden = 1 WHERE day = '2026-12-22'"` in `site`. To try the job on your own PC, start the site with `npx wrangler dev --test-scheduled` and open `/__scheduled`. That needs `npx wrangler login` and uses the real AI on your account. Your PC counts its own use, apart from the live site, and starts from zero when you delete `.wrangler`, so don't do that more than once a day.

## Licence

[MIT](LICENSE) for the code here. The Rubik font is under the [Open Font License](app/ui/fonts/LICENSE.txt).

These are unofficial fan projects, not made or endorsed by the games' owners. No game files are included, and you need your own copy of each game. Game names, logos and what you see in screenshots belong to their owners. The logos in `site/src/icons.ts` come from [Simple Icons](https://simpleicons.org) (CC0) and belong to their owners. The video pictures in `site/public/shots/youtube` belong to the people who made the videos.
