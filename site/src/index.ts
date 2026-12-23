import { NAME } from "./brand";
import { MEMBERS } from "./members";
import { allMods, countDownload, cover, history, latest, oneMod, release } from "./data";
import { type BotKeys, deliver, interact } from "./bot";
import { forum, tidyForum } from "./forum";
import { makeNews } from "./gather";
import { Html } from "./html";
import { edition, editions, newsFeed } from "./news";
import { POSTS, feed } from "./blog";
import { MIRROR } from "./mirror-files";
import { aboutPage, appPage, memberBlogPage, memberPage, blogPage, dauntlessPage, discordPage, ds4Page, homePage, legalPage, modPage, modsPage, newsDayPage, newsPage, notFoundPage, postPage, projectsPage, pulsarPage, skillsPage } from "./pages";

const HEADERS: Record<string, string> = {
  "content-security-policy": "default-src 'none'; style-src 'self'; img-src 'self'; frame-src https://www.youtube-nocookie.com https://www.tiktok.com; font-src 'self'; script-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'",
  "x-content-type-options": "nosniff",
  "referrer-policy": "strict-origin-when-cross-origin",
  "strict-transport-security": "max-age=31536000",
};
const page = (body: Html, status = 200) =>
  new Response(body.text, { status, headers: { ...HEADERS, "content-type": "text/html; charset=utf-8", "cache-control": status === 200 ? "public, max-age=60" : "no-store" } });
/** Forum pages are never kept, so people see their own post, and they are the only ones with forms. */
const forumPage = (a: Awaited<ReturnType<typeof forum>>) => {
  const r = page(a?.body ?? notFoundPage(), a?.status ?? 404); r.headers.set("cache-control", "no-store");
  r.headers.set("content-security-policy", HEADERS["content-security-policy"].replace("form-action 'none'", "form-action 'self'")); return r;
};
const json = (body: unknown, status = 200) =>
  Response.json(body, { status, headers: { ...HEADERS, "cache-control": status === 200 ? "public, max-age=60" : "no-store" } });

const ID = "[a-z0-9][a-z0-9-]{0,63}", VERSION = "\\d+\\.\\d+\\.\\d+";
const DOWNLOAD = new RegExp(`^/download/(${ID})(?:/(${VERSION}))?$`);
const MOD = new RegExp(`^/mods/(${ID})$`);

/** Sends a published file. Without a version it is the newest one. */
async function download(req: Request, env: Env, ctx: ExecutionContext, id: string, version?: string): Promise<Response> {
  const r = version ? await release(env.DB, id, version) : await latest(env.DB, id);
  const file = r && (await env.FILES.get(r.file));
  if (!r || !file) return page(notFoundPage(), 404);
  if (req.method === "GET") ctx.waitUntil(countDownload(env.DB, id, r.version));
  return new Response(req.method === "HEAD" ? null : file.body, {
    headers: {
      ...HEADERS, "content-type": "application/octet-stream", "content-length": String(file.size), "cache-control": "no-store",
      "content-disposition": `attachment; filename="${id === "app" ? `${NAME.replace(" ", "")}.exe` : id === "pulsar" ? "Pulsar.exe" : `${id}-${r.version}.zip`}"`, "x-sha256": r.sha256,
    },
  });
}

/** Sends a mirrored program, exactly as its makers published it. */
async function mirrored(req: Request, env: Env, name: string): Promise<Response> {
  const f = MIRROR.find((x) => x.name === name), file = f && (await env.FILES.get(`mirror/${f.name}`));
  if (!f || !file) return page(notFoundPage(), 404);
  const text = f.type.startsWith("text/");
  return new Response(req.method === "HEAD" ? null : file.body, { headers: { ...HEADERS, "content-type": f.type, "content-length": String(file.size), "cache-control": "public, max-age=3600", "content-disposition": `${text ? "inline" : "attachment"}; filename="${f.name}"`, "x-sha256": f.sha256 } });
}

const ART = /^\/shots\/steam-(\d{1,8})-(tall|wide|hero)\.jpg$/;
const ART_FILES: Record<string, string> = { tall: "library_600x900_2x.jpg", wide: "capsule_616x353.jpg", hero: "library_hero.jpg" };
/** A game's own art, passed on from Steam, so visitors and the app only talk to this site. Only for games that have a mod here. */
async function art(env: Env, id: string, kind: string): Promise<Response> {
  if (!(await allMods(env.DB)).some((m) => String(m.manifest.game.steamAppId) === id)) return page(notFoundPage(), 404);
  const r = await fetch(`https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/${id}/${ART_FILES[kind]}`, { cf: { cacheEverything: true, cacheTtlByStatus: { "200-299": 604800, "400-599": 60 } } });
  if (!r.ok || r.headers.get("content-type") !== "image/jpeg") { await r.body?.cancel(); return page(notFoundPage(), 404); }
  return new Response(r.body, { headers: { ...HEADERS, "content-type": "image/jpeg", "cache-control": "public, max-age=604800" } });
}

/** Everything the app needs to know: its own newest version and every mod with its settings. */
async function catalog(env: Env): Promise<Response> {
  const [app, mods] = await Promise.all([latest(env.DB, "app"), allMods(env.DB)]);
  const pick = (r: { version: string; sha256: string; size: number; notes: string; released: string }) =>
    ({ version: r.version, sha256: r.sha256, size: r.size, notes: r.notes, released: r.released });
  // App 1.0 can only install format 1 and drops the whole list when it can't read something in "mods". It never looks at "newer".
  const list = (ok: (format: unknown) => boolean) => mods.filter((m) => !m.page.manual && ok(m.manifest.format)).map((m) => ({ ...pick(m.release), downloads: m.downloads, cover: cover(m), manifest: m.manifest }));
  return json({ format: 1, app: app && pick(app), mods: list((f) => f === 1), newer: list((f) => f !== 1) });
}

export default {
  async fetch(req, env, ctx): Promise<Response> {
    if (req.method === "POST" && new URL(req.url).pathname === "/discord") return interact(req, env, async () => (await editions(env.DB, 1))[0]);
    const url = new URL(req.url), { pathname } = url, onForum = /^\/forum(\/|$)/.test(pathname);
    if (req.method !== "GET" && req.method !== "HEAD" && !(onForum && req.method === "POST")) return new Response("Method not allowed", { status: 405, headers: { ...HEADERS, allow: "GET, HEAD" } });
    if (req.headers.get("cf-visitor")?.includes('"http"')) // set by Cloudflare, so not when running locally
      { url.protocol = "https:"; return Response.redirect(url.href, 301); }
    try {
      if (pathname === "/") {
        const [mods, news] = await Promise.all([allMods(env.DB), editions(env.DB, 1)]); return page(homePage(mods, news[0]));
      }
      if (onForum && !(pathname.endsWith("/") && req.method !== "POST")) return forumPage(await forum(req, env, url));
      if (pathname === "/mods") return page(modsPage(await allMods(env.DB)));
      if (pathname === "/projects") return page(projectsPage());
      if (pathname === "/about") return page(aboutPage());
      if (pathname === "/members") return Response.redirect(`${url.origin}/about#members`, 302);
      const who = /^\/members\/([a-z0-9-]+)(\/blog|\/feed\.xml)?$/.exec(pathname);
      if (who) {
        const m = MEMBERS.find((x) => x.id === who[1]); if (!m) return page(notFoundPage(), 404);
        return who[2] === "/feed.xml" ? new Response(feed(m), { headers: { ...HEADERS, "content-type": "application/rss+xml; charset=utf-8", "cache-control": "public, max-age=600" } }) : page(who[2] ? memberBlogPage(m) : memberPage(m, await allMods(env.DB)));
      }
      if (pathname === "/skills") return page(skillsPage());
      if (pathname === "/blog") return page(blogPage());
      if (pathname === "/blog/feed.xml") return new Response(feed(), { headers: { ...HEADERS, "content-type": "application/rss+xml; charset=utf-8", "cache-control": "public, max-age=600" } });
      if (pathname === "/news") return page(newsPage(await editions(env.DB, 60), !!env.DISCORD_APP));
      if (pathname === "/privacy" || pathname === "/terms") return page(legalPage(pathname));
      if (pathname === "/discord") return page(discordPage(env.DISCORD_APP));
      if (pathname === "/news/feed.xml") return new Response(newsFeed(await editions(env.DB, 14)), { headers: { ...HEADERS, "content-type": "application/rss+xml; charset=utf-8", "cache-control": "public, max-age=600" } });
      if (/^\/news\/\d{4}-\d\d-\d\d$/.test(pathname)) { const day = pathname.slice(6), [e, older] = await Promise.all([edition(env.DB, day), editions(env.DB, 1, day)]); return e ? page(newsDayPage(e, older[0])) : page(notFoundPage(), 404); }
      if (pathname.startsWith("/blog/")) { const post = POSTS.find((p) => pathname === `/blog/${p.id}`); return post ? page(postPage(post)) : page(notFoundPage(), 404); }
      if (pathname.length > 1 && pathname.endsWith("/")) { url.pathname = pathname.replace(/^\/+/, "/").replace(/\/+$/, "") || "/"; return Response.redirect(url.href, 301); }
      if (pathname === "/projects/dauntless-revived") return page(dauntlessPage());
      if (pathname === "/pulsar") return page(pulsarPage(await latest(env.DB, "pulsar")));
      if (pathname === "/ds4windows") return page(ds4Page());
      if (pathname.startsWith("/ds4windows/")) return await mirrored(req, env, pathname.slice(12));
      if (pathname === "/app") return page(appPage(await latest(env.DB, "app")));
      if (pathname === "/api/catalog") return await catalog(env);
      let m = ART.exec(pathname);
      if (m) return await art(env, m[1], m[2]);
      m = MOD.exec(pathname);
      if (m) {
        const [mod, versions] = await Promise.all([oneMod(env.DB, m[1]), history(env.DB, m[1])]);
        return mod ? page(modPage(mod, versions)) : page(notFoundPage(), 404);
      }
      m = DOWNLOAD.exec(pathname);
      if (m) return await download(req, env, ctx, m[1], m[2]);
      return page(notFoundPage(), 404);
    } catch (e) {
      console.error(JSON.stringify({ message: "request failed", path: pathname.replace(/^\/forum\/delete\/.*/, "/forum/delete/"), error: e instanceof Error ? e.message : String(e) }));
      return new Response("Something went wrong on the server. Try again in a minute.", { status: 500, headers: { ...HEADERS, "content-type": "text/plain; charset=utf-8", "cache-control": "no-store" } });
    }
  },
  /** Puts the daily AI news on the site and sends it to Discord. The times are in wrangler.jsonc. The first one only takes Claude's news, and the last one settles for plain headlines. */
  async scheduled(event, env): Promise<void> {
    const when = new Date(event.scheduledTime); const hour = when.getUTCHours(); let failed: unknown;
    try { await tidyForum(env.DB, when); } catch (e) { failed = e; }
    try { await makeNews(env, when, hour >= 5, hour >= 8); } catch (e) { failed = e; }
    const today = await edition(env.DB, when.toISOString().slice(0, 10)); if (today) await deliver(env, today); if (failed) throw failed;
  },
} satisfies ExportedHandler<Env & BotKeys>;
