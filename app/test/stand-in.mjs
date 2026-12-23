// A made-up Steam folder and a small site for ui.ps1 and guided.ps1: node app/test/stand-in.mjs <empty folder> [port]
// Uses the real mods from their build folders. The older game and the archive from the other mod are tiny copies with the same names.
import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { existsSync, mkdirSync, readFileSync, readdirSync, statSync, writeFileSync } from "node:fs";
import { createServer } from "node:http";
import { dirname, join, relative } from "node:path";
import { fileURLToPath } from "node:url";
const repo = join(dirname(fileURLToPath(import.meta.url)), "../.."), [root, port = "8790"] = process.argv.slice(2); if (!root || (existsSync(root) && readdirSync(root).length)) throw new Error("Give an empty folder.");
const put = (f, data) => { mkdirSync(dirname(f), { recursive: true }); writeFileSync(f, data); }, sha = (b) => createHash("sha256").update(b).digest("hex"), json = (f) => JSON.parse(readFileSync(f, "utf8"));
const zip = (dir, file) => { execFileSync(join(process.env.SystemRoot, "System32/tar.exe"), ["-a", "-cf", file, "-C", dir, ...readdirSync(dir)]); return readFileSync(file); }, web = {}, steam = join(root, "steam");
for (const [id, name, exe] of [[32440, "Lego Star Wars Saga", "LEGOStarWarsSaga.exe"], [631510, "Devil May Cry HD Collection", "dmcLauncher.exe"], [602960, "Barotrauma", "Barotrauma.exe"]]) { put(join(steam, `steamapps/appmanifest_${id}.acf`), `"AppState"{"installdir" "${name}"}`); put(join(steam, `steamapps/common/${name}/${exe}`), "stand-in"); }
put(join(steam, "steamapps/common/Barotrauma/Barotrauma.exe"), readFileSync(join(process.env.SystemRoot, "System32/where.exe"))); put(join(steam, "steamapps/common/Barotrauma/LocalMods/info.txt"), "the game's own"); // where.exe has a version number, and not the one the mod was made for
put(join(steam, "steamapps/common/Devil May Cry HD Collection/dmc3.exe"), "the normal game"); put(join(steam, "userdata/1/631510/remote/dmc3.sav"), "save"); put(join(steam, "logs/console_log.txt"), "");

const entries = readdirSync(join(repo, "mods")).map((id) => {
  const dir = join(repo, "mods", id), m = json(join(dir, "mod.json")), file = (p) => { for (const d of ["build", "."]) if (existsSync(join(dir, d, p))) return readFileSync(join(dir, d, p)); return Buffer.from("stand-in dmc3coop"); };
  if (m.game.copy) { // the older copy, in a folder from where the test moves it to where Steam puts it
    const c = m.game.copy; let size = 0; for (const k of c.check) { const b = Buffer.alloc(k.path.endsWith(".nbz") ? 3e6 : 2e4, k.path); put(join(root, "older", k.path), b); k.size = b.length; k.sha256 = sha(b); size += b.length; } put(join(root, "older/data/last.bin"), "last"); c.files = c.check.length + 1; c.size = size + 4;
    const p = m.pack, out = join(root, "pack"), names = p.take.map((t) => (t.endsWith("/") ? `${t}Assets/one.txt` : t.replace("*", "1"))); for (const n of names) put(join(out, n), `stand-in ${n}`); put(join(out, "Patcher.exe"), "not wanted");
    p.files = names.length; p.room = names.reduce((a, n) => a + statSync(join(out, n)).size, 0); p.contents = sha(names.map((n) => n.toLowerCase()).sort().map((n) => `${n}\0${sha(readFileSync(join(out, names.find((x) => x.toLowerCase() === n))))}\n`).join(""));
    p.url = p.url.replace(/\.rar$/, ".zip"); const b = zip(out, join(root, "pack.zip")); p.size = b.length; p.sha256 = sha(b); web[new URL(p.url).pathname] = b;
  }
  const out = join(root, "mods", id); put(join(out, "mod.json"), JSON.stringify(m)); for (const f of m.files) put(join(out, "files", f.path), file(f.path)); if (m.variants) for (const o of m.variants.options.filter((o) => o.id !== m.variants.default)) for (const f of m.files) put(join(out, "variants", o.id, f.path), file(`variants/${o.id}/${f.path}`)); const b = zip(out, join(root, `${id}.zip`)); web[`/download/${id}/${m.version}`] = b;
  return { version: m.version, sha256: sha(b), size: b.length, notes: json(join(dir, "page.json")).notes, released: "2030-01-01T00:00:00Z", downloads: 1, cover: `/shots/steam-${m.game.steamAppId}-wide.jpg`, manifest: m };
});
const version = json(join(repo, "app/release.json")).version; // APP=<exe> offers that file as the newest version of the app, for update.ps1.
const app = process.env.APP ? readFileSync(process.env.APP) : null; if (app) web[`/download/app/${version}`] = app;
web["/api/catalog"] = JSON.stringify({ format: 1, app: { version, sha256: app ? sha(app) : "0".repeat(64), size: app ? app.length : 1, notes: "" }, mods: entries.filter((e) => e.manifest.format === 1), newer: entries.filter((e) => e.manifest.format > 1) });
for (const f of readdirSync(join(repo, "site/public/shots")).filter((f) => f.includes("."))) web[`/shots/${f}`] = readFileSync(join(repo, "site/public/shots", f));
// SITE=<the site running on this PC> gets the games' pictures from there, for screenshots.
const art = async (p) => { if (!process.env.SITE || !p.startsWith("/shots/")) return; const r = await fetch(process.env.SITE + p); if (r.ok) return (web[p] = Buffer.from(await r.arrayBuffer())); };
createServer(async (q, r) => { const b = web[q.url] ?? (await art(q.url)); r.writeHead(b ? 200 : 404); r.end(b); }).listen(Number(port), "127.0.0.1", () => console.log(`Ready on http://127.0.0.1:${port}, ${relative(process.cwd(), root)}`));
