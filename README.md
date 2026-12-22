# Mixutin Workshop

My game mods, the Windows app that installs them, and the site at [0x11a.org](https://0x11a.org).

![The app's home page with the 4-player mod for LEGO Star Wars](site/public/shots/app.webp)

**Just want the mods?** Get the app from [0x11a.org/app](https://0x11a.org/app).

| Folder | What it is |
|---|---|
| [`mods/`](mods) | The mods. Right now: [4 Players](mods/lsw-4-players) for LEGO Star Wars: The Complete Saga |
| [`app/`](app) | The mod manager. C# and WPF, one exe, nothing else to install on Windows 10 and 11 |
| [`site/`](site) | The website and download server. A Cloudflare Worker with D1 and R2 |
| [`tools/`](tools) | `publish.mjs`, which puts a mod or the app on the site |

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
npm run dev
```

With the site running on port 8787, `npm test` checks it. Set `MIXUTIN_SERVER=http://127.0.0.1:8787` and `MIXUTIN_DATA=<an empty folder>` to run the app against it.

## Add a mod

Make a folder in `mods/` with a `mod.json` (what the app needs), a `page.json` (what the site shows) and the files. The card gets the game's own art from Steam, unless `page.json` names a `cover` in `site/public/shots`. Then run `node tools\publish.mjs <id>`. A published version can't be changed, so raise the version number for every release.

Blog posts are Markdown files in `site/posts`, listed in `site/src/blog.ts`. Projects are in `site/src/projects.ts` and skills in `site/src/skills.ts`. After a change there, run `npx wrangler deploy` in `site`.

## Licence

[MIT](LICENSE) for the code here. The Rubik font is under the [Open Font License](app/ui/fonts/LICENSE.txt).

These are unofficial fan projects, not made or endorsed by the games' owners. No game files are included, and you need your own copy of each game. Game names, logos and what you see in screenshots belong to their owners. The logos in `site/src/icons.ts` come from [Simple Icons](https://simpleicons.org) (CC0) and belong to their owners. The video pictures in `site/public/shots/youtube` belong to the people who made the videos.
