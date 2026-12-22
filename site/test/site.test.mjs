// Runs against a started site: SITE=http://127.0.0.1:8787 npm test  (publish the mod with --local first)
import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { test } from "node:test";
const site = process.env.SITE ?? "http://127.0.0.1:8787", get = (p, o) => fetch(site + p, { redirect: "manual", ...o });

test("pages load, are escaped and have the security headers", async () => {
  for (const p of ["/", "/app", "/mods/lsw-4-players", "/projects/dauntless-revived"]) {
    const r = await get(p), t = await r.text();
    assert.equal(r.status, 200, p); assert.match(r.headers.get("content-security-policy"), /default-src 'none'/); assert.ok(!/undefined|\[object/.test(t), p);
  }
  const home = await (await get("/")).text(); assert.match(home, /Dauntless Revived/); assert.match(home, /4 Players/);
});
test("the catalog matches the file it points to, and downloads are counted", async () => {
  const c = await (await get("/api/catalog")).json(), m = c.mods.find((x) => x.manifest.id === "lsw-4-players");
  assert.equal(c.format, 1); assert.ok(m); assert.ok(!("page" in m));
  const r = await get(`/download/${m.manifest.id}/${m.version}`), b = Buffer.from(await r.arrayBuffer());
  assert.equal(b.length, m.size); assert.equal(createHash("sha256").update(b).digest("hex"), m.sha256); assert.match(r.headers.get("content-disposition"), /lsw-4-players-1/);
  await new Promise((f) => setTimeout(f, 500));
  assert.equal((await (await get(`/api/catalog?${Date.now()}`)).json()).mods[0].downloads, m.downloads + 1);
  const h = await get(`/download/${m.manifest.id}`, { method: "HEAD" }); assert.equal(h.status, 200); assert.equal(Number(h.headers.get("content-length")), m.size);
});
test("wrong addresses and methods are refused", async () => {
  for (const p of ["/nope", "/mods/nope", "/download/nope", "/download/lsw-4-players/9.9.9", "/download/..%2f..%2fx", "/mods/' OR 1=1", "/download/lsw-4-players/1.0.0/x"]) assert.equal((await get(p)).status, 404, p);
  for (const method of ["POST", "PUT", "DELETE"]) assert.equal((await get("/api/catalog", { method })).status, 405);
});
