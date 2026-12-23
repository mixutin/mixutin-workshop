# Multiverse Studio

Multiverse Studio is an AI accelerated indie studio making games, mods and open source apps. Here are our game mods, the Windows app that installs them, and the site at [0x11a.org](https://0x11a.org). It was called Mixutin Workshop until December 2026, and some file and folder names still say so.

Want to help? [Open an issue](https://github.com/mixutin/mixutin-workshop/issues), send a pull request, or post on [the forum](https://0x11a.org/forum).

![The app's home page with the 4-player mod for LEGO Star Wars](site/public/shots/app.webp)

**Just want the mods?** Get the app from [0x11a.org/app](https://0x11a.org/app).

| Folder | What it is |
|---|---|
| [`mods/`](mods) | The mods: [4 Players](mods/lsw-4-players) for LEGO Star Wars: The Complete Saga, and [Couch Co-op](mods/dmc3-couch-co-op) and [Baby Mode](mods/dmc-baby-mode) for Devil May Cry HD Collection, and [Easier Barotrauma](mods/barotrauma-easy) |
| [`app/`](app) | The mod manager. C# and WPF, one exe, nothing else to install on Windows 10 and 11 |
| [`site/`](site) | The website and download server. A Cloudflare Worker with D1 and R2 |
| [`tools/`](tools) | `publish.mjs`, which puts a mod, the app or [Pulsar](https://github.com/mixutin/pulsar) on the site, and `mirror.mjs`, which copies the programs in `site/src/mirror-files.ts` from their official pages |

## How the app treats your game

- Nothing is touched until the download matches the published SHA-256.
- A file that was there before a mod is kept, and put back when the mod is turned off.
- If something fails halfway, everything goes back to how it was. If the PC loses power, the next start cleans up.
- A file that something else changed later is left alone, and the app says so.
- It never changes a game that is running.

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

## Add a mod

Make a folder in `mods/` with a `mod.json` (what the app needs), a `page.json` (what the site shows) and the files. The card gets the game's own art from Steam, unless `page.json` names a `cover` in `site/public/shots`. Then run `node tools\publish.mjs <id>`. A published version can't be changed, so raise the version number for every release.

Members are in `site/src/members.ts`. Each one gets a portfolio and a blog of their own on the site: their projects, mods and posts show up there by themselves. Blog posts are Markdown files in `site/posts`, listed in `site/src/blog.ts`, with the member who wrote them as `author`. Members without access here can send a post as a pull request. Projects are in `site/src/projects.ts` and skills in `site/src/skills.ts`. After a change there, run `npx wrangler deploy` in `site`.

The [privacy policy](https://0x11a.org/privacy) and [terms](https://0x11a.org/terms) are in `site/legal`. If the site, the app or the bot starts to store something new, change them too, with a new date in `site/src/legal.ts`.

The [AI news](https://0x11a.org/news) makes itself. A scheduled task on Claude follows `tools/news.md` every morning: it reads the news feeds, writes the stories and pushes them to the branch `claude/news`. Its cloud environment must allow the hosts in `SOURCES`, plus `hn.algolia.com` and `0x11a.org`. From 4:15 UTC, `site/src/gather.ts` picks them up on a Cloudflare Cron Trigger and drops every story whose links, names or numbers aren't in the articles. When there is no news from Claude, a model on Workers AI writes it at 5:15 or 6:15, and at 8:15 the site settles for the sources' own headlines. `DAY_LIMIT` keeps that backup at 4,000 of the 10,000 neurons that Workers AI gives for free each day, so it never costs anything by itself. Keep that in mind if other projects on the account use Workers AI too.

The same job sends the news to the Discord servers that use the bot, [Horizon](https://0x11a.org/discord) (`site/src/bot.ts`). It has no program that stays online: Discord sends commands and clicks to the site. To connect your own, make an app on the [Discord developer page](https://discord.com/developers/applications), run `node tools\discord.mjs` and paste its bot token. Run it again after a change to the commands or the picture.

To take a day off the site, run `npx wrangler d1 execute DB --remote --command "UPDATE news SET hidden = 1 WHERE day = '2026-12-22'"` in `site`. To try the job on your own PC, start the site with `npx wrangler dev --test-scheduled` and open `/__scheduled`. That needs `npx wrangler login` and uses the real AI on your account. Your PC counts its own use, apart from the live site, and starts from zero when you delete `.wrangler`, so don't do that more than once a day.

## Licence

[MIT](LICENSE) for the code here. The Rubik font is under the [Open Font License](app/ui/fonts/LICENSE.txt).

These are unofficial fan projects, not made or endorsed by the games' owners. No game files are included, and you need your own copy of each game. Game names, logos and what you see in screenshots belong to their owners. The logos in `site/src/icons.ts` come from [Simple Icons](https://simpleicons.org) (CC0) and belong to their owners. The video pictures in `site/public/shots/youtube` belong to the people who made the videos.
