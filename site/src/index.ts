import { allMods, countDownload, history, latest, oneMod, release } from "./data";
import { Html } from "./html";
import { appPage, dauntlessPage, homePage, modPage, notFoundPage } from "./pages";

const HEADERS: Record<string, string> = {
  "content-security-policy": "default-src 'none'; style-src 'self'; img-src 'self'; frame-src https://www.youtube-nocookie.com https://www.tiktok.com; font-src 'self'; script-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'",
  "x-content-type-options": "nosniff",
  "referrer-policy": "strict-origin-when-cross-origin",
  "strict-transport-security": "max-age=31536000",
};
const page = (body: Html, status = 200) =>
  new Response(body.text, { status, headers: { ...HEADERS, "content-type": "text/html; charset=utf-8", "cache-control": status === 200 ? "public, max-age=60" : "no-store" } });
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
      "content-disposition": `attachment; filename="${id === "app" ? "MixutinWorkshop.exe" : `${id}-${r.version}.zip`}"`, "x-sha256": r.sha256,
    },
  });
}

/** Everything the app needs to know: its own newest version and every mod with its settings. */
async function catalog(env: Env): Promise<Response> {
  const [app, mods] = await Promise.all([latest(env.DB, "app"), allMods(env.DB)]);
  const pick = (r: { version: string; sha256: string; size: number; notes: string; released: string }) =>
    ({ version: r.version, sha256: r.sha256, size: r.size, notes: r.notes, released: r.released });
  return json({ format: 1, app: app && pick(app), mods: mods.map((m) => ({ ...pick(m.release), downloads: m.downloads, cover: m.page.cover, manifest: m.manifest })) });
}

export default {
  async fetch(req, env, ctx): Promise<Response> {
    if (req.method !== "GET" && req.method !== "HEAD") return new Response("Method not allowed", { status: 405, headers: { ...HEADERS, allow: "GET, HEAD" } });
    const url = new URL(req.url), { pathname } = url;
    if (req.headers.get("cf-visitor")?.includes('"http"')) // set by Cloudflare, so not when running locally
      { url.protocol = "https:"; return Response.redirect(url.href, 301); }
    try {
      if (pathname === "/") {
        return page(homePage(await allMods(env.DB)));
      }
      if (pathname === "/projects/dauntless-revived") return page(dauntlessPage());
      if (pathname === "/app") return page(appPage(await latest(env.DB, "app")));
      if (pathname === "/api/catalog") return await catalog(env);
      let m = MOD.exec(pathname);
      if (m) {
        const [mod, versions] = await Promise.all([oneMod(env.DB, m[1]), history(env.DB, m[1])]);
        return mod ? page(modPage(mod, versions)) : page(notFoundPage(), 404);
      }
      m = DOWNLOAD.exec(pathname);
      if (m) return await download(req, env, ctx, m[1], m[2]);
      return page(notFoundPage(), 404);
    } catch (e) {
      console.error(JSON.stringify({ message: "request failed", path: pathname, error: e instanceof Error ? e.message : String(e) }));
      return new Response("Something went wrong on the server. Try again in a minute.", { status: 500, headers: { ...HEADERS, "content-type": "text/plain; charset=utf-8", "cache-control": "no-store" } });
    }
  },
} satisfies ExportedHandler<Env>;
