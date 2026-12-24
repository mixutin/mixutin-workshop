// Runs against a started site: SITE=http://127.0.0.1:8787 npm test  (publish the mod with --local and load test/news.sql first)
import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { test } from "node:test";
const site = process.env.SITE ?? "http://127.0.0.1:8787", get = (p, o) => fetch(site + p, { redirect: "manual", ...o });

test("pages load, are escaped and have the security headers", async () => {
  for (const p of ["/", "/mods", "/projects", "/skills", "/blog", "/blog/four-players", "/blog/black-hole", "/blog/split-screen-shake", "/blog/learning-unreal", "/blog/launcher-1-1", "/blog/trying-lore", "/blog/first-unreal-game-vr", "/app", "/mods/lsw-4-players", "/projects/dauntless-revived", "/news", "/news/2001-01-01", "/discord", "/about", "/members/michael", "/members/michael/blog", "/privacy", "/terms", "/ds4windows", "/pulsar", "/forum", "/forum/new?kind=bug", "/forum/new?kind=help&about=lsw-4-players"]) {
    const r = await get(p), t = await r.text();
    assert.equal(r.status, 200, p); assert.match(r.headers.get("content-security-policy"), /default-src 'none'/); assert.ok(!/undefined|\[object/.test(t), p);
  }
  const home = await (await get("/")).text(); assert.match(home, /Dauntless Revived/); assert.match(home, /class="mod"/); assert.match(await (await get("/mods")).text(), /4 Players/);
});
test("the catalog matches the file it points to, and downloads are counted", async () => {
  const c = await (await get("/api/catalog")).json(), m = c.mods.find((x) => x.manifest.id === "lsw-4-players");
  assert.equal(c.format, 1); assert.ok(m); assert.ok(!("page" in m));
  const r = await get(`/download/${m.manifest.id}/${m.version}`), b = Buffer.from(await r.arrayBuffer());
  assert.equal(b.length, m.size); assert.equal(createHash("sha256").update(b).digest("hex"), m.sha256); assert.match(r.headers.get("content-disposition"), /lsw-4-players-1/);
  await new Promise((f) => setTimeout(f, 500));
  assert.equal((await (await get(`/api/catalog?${Date.now()}`)).json()).mods.find((x) => x.manifest.id === "lsw-4-players").downloads, m.downloads + 1);
  const h = await get(`/download/${m.manifest.id}`, { method: "HEAD" }); assert.equal(h.status, 200); assert.equal(Number(h.headers.get("content-length")), m.size);
});
test("mods that need steps first are kept away from app 1.0, and their page says so", async () => {
  const c = await (await get("/api/catalog")).json(), co = c.newer.find((x) => x.manifest.id === "dmc3-couch-co-op");
  assert.ok(c.mods.length && c.mods.every((x) => x.manifest.format === 1)); assert.ok(c.newer.every((x) => x.manifest.format > 1)); assert.ok(co.manifest.game.copy && co.manifest.pack); assert.equal(c.mods.find((x) => x.manifest.id === "barotrauma-easy").manifest.variants.options.length, 3);
  const page = await (await get("/mods/dmc3-couch-co-op")).text(); assert.match(page, /mixutinworkshop:/); assert.match(page, /class="actions">.*<\/p>\s*<p><strong>Already have the app\?<\/strong> Update it to version 1\.1\.0 or newer first/s); assert.doesNotMatch(await (await get("/mods/dmc-baby-mode")).text(), /1\.1\.0 or newer/);
});
test("mirrored programs are exactly the official files", async () => {
  const { MIRROR } = await import("../src/mirror-files.ts"), t = await (await get("/ds4windows")).text();
  for (const f of MIRROR) { const r = await get(`/ds4windows/${f.name}`), b = Buffer.from(await r.arrayBuffer()); assert.equal(r.status, 200, f.name); assert.equal(b.length, f.size); assert.equal(createHash("sha256").update(b).digest("hex"), f.sha256); assert.ok(t.includes(`/ds4windows/${f.name}`)); }
  for (const p of ["/ds4windows/nope.zip", "/ds4windows/..%2fmods", "/ds4windows/copying.txt"]) assert.equal((await get(p)).status, 404, p);
});
test("game art comes from Steam, only for games with a mod", async () => {
  const c = await (await get("/api/catalog")).json(), lsw = c.mods.find((x) => x.manifest.id === "lsw-4-players"); assert.match(lsw.cover, /^\/shots\/[a-z0-9-]+\.(jpg|png)$/);
  for (const p of [lsw.cover, "/shots/steam-32440-tall.jpg", "/shots/steam-32440-hero.jpg"]) { const r = await get(p), b = Buffer.from(await r.arrayBuffer()); assert.equal(r.status, 200, p); assert.equal(r.headers.get("content-type"), "image/jpeg"); assert.ok(b[0] === 0xff && b[1] === 0xd8 && b.length > 10000); }
  for (const p of ["/shots/steam-440-tall.jpg", "/shots/steam-32440-other.jpg"]) assert.equal((await get(p)).status, 404, p);
});
test("every link and picture on the site leads somewhere", async () => {
  const seen = new Set(["/"]), todo = ["/"];
  while (todo.length) { const p = todo.pop(), r = await get(p); assert.equal(r.status, 200, p); if (!r.headers.get("content-type").includes("html")) { await r.body?.cancel(); continue; }
    const t = await r.text(); for (const [, a] of t.matchAll(/(?:href|src)="(\/[^"#]*)[^"]*"/g)) if (!a.startsWith("/download/") && !/^\/forum\/\d/.test(a) && !seen.has(a)) { seen.add(a); todo.push(a); } }
  for (const p of ["/skills", "/projects", "/blog/black-hole", "/blog/feed.xml"]) assert.ok(seen.has(p), p);
  const feed = await (await get("/blog/feed.xml")).text(); assert.equal(feed.match(/<item>/g).length, 7); assert.equal((await get("/mods/")).status, 301); assert.equal(new URL((await get("//example.com/")).headers.get("location")).host, new URL(site).host);
});
test("AI news is escaped, linked by day and in its feed", async () => {
  const t = await (await get("/news/2001-01-02")).text(); assert.ok(!/<script>alert|<img src=x/.test(t)); assert.match(t, /Lab &lt;script&gt;/); assert.match(t, /href="https:\/\/example\.org\/b"/); assert.match(t, /href="\/news\/2001-01-01"/);
  const r = await get("/news/feed.xml"), feed = await r.text(); assert.match(r.headers.get("content-type"), /rss/); assert.ok(!/<script|<img/.test(feed)); assert.match(feed, /&amp;lt;script|<item>/);
  for (const p of ["/news/2001-01-03", "/news/nope", "/news/2001-1-1", "/news/2001-01-01/x"]) assert.equal((await get(p)).status, 404, p);
});
test("members have a portfolio, a blog and a feed", async () => {
  const t = await (await get("/members/michael")).text(); for (const x of ["4 Players", "Dauntless Revived", "/blog/first-unreal-game-vr", "/members/michael/blog"]) assert.ok(t.includes(x), x);
  assert.match(await (await get("/members/michael/blog")).text(), /\/blog\/four-players/); const f = await get("/members/michael/feed.xml"); assert.match(f.headers.get("content-type"), /rss/); assert.equal((await f.text()).match(/<item>/g).length, 7);
  assert.match(await (await get("/blog/four-players")).text(), /by <a href="\/members\/michael">Michael<\/a>/); assert.equal((await get("/members")).status, 302);
  for (const p of ["/members/nope", "/members/nope/blog", "/members/michael/x"]) assert.equal((await get(p)).status, 404, p);
});
test("wrong addresses and methods are refused", async () => {
  for (const p of ["/nope", "/mods/nope", "/blog/nope", "/download/nope", "/download/lsw-4-players/9.9.9", "/download/..%2f..%2fx", "/mods/' OR 1=1", "/download/lsw-4-players/1.0.0/x"]) assert.equal((await get(p)).status, 404, p);
  assert.ok([401, 404].includes((await get("/discord", { method: "POST", body: "{}" })).status));
  for (const method of ["POST", "PUT", "DELETE"]) assert.equal((await get("/api/catalog", { method })).status, 405);
});
