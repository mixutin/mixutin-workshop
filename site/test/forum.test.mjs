// Runs against a started test site. It posts, so never point it at the real one.
import assert from "node:assert/strict";
import { randomBytes } from "node:crypto";
import { readFileSync } from "node:fs";
import { DatabaseSync } from "node:sqlite";
import { test } from "node:test";
import { RECOUNT, tidying } from "../src/forum-sql.ts";
const site = process.env.SITE ?? "http://127.0.0.1:8787"; if (!/127\.0\.0\.1|localhost/.test(site)) throw new Error("Only for a test site");
const ip = () => `2001:db8:${randomBytes(2).toString("hex")}:${randomBytes(2).toString("hex")}::1`, word = () => randomBytes(12).toString("hex");
const get = async (p) => { const r = await fetch(site + p, { redirect: "manual" }); return { status: r.status, text: await r.text(), headers: r.headers }; };
const post = async (p, body, from = ip(), headers = {}) => { const r = await fetch(site + p, { method: "POST", redirect: "manual", headers: { "sec-fetch-site": "same-origin", "content-type": "application/x-www-form-urlencoded", "cf-connecting-ip": from, ...headers }, body: typeof body === "string" ? body : new URLSearchParams(body) }); return { status: r.status, text: await r.text() }; };
const topic = async (o = {}, from) => { const r = await post("/forum/new", { kind: "bug", title: "Test topic", text: `It broke ${word()}`, ...o }, from); return { ...r, id: r.text.match(/href="\/forum\/(\d+)"/)?.[1], secret: r.text.match(/href="\/forum\/delete\/([0-9a-f]{32})"/)?.[1] }; };

test("a bug report shows up, escaped, and can be answered", async () => {
  const mark = word(), t = await topic({ about: "lsw-4-players", version: "1.0.0", title: `<b>${mark}</b>`, name: `"><script>x`, text: `<script>alert(1)</script>\n</textarea><img src=x> ${mark}` });
  assert.equal(t.status, 200, t.text); assert.ok(t.id && t.secret);
  const p = await get(`/forum/${t.id}`); assert.equal(p.status, 200); assert.ok(!/<script>alert|<img src=x|<b>[0-9a-f]{24}/.test(p.text)); assert.match(p.text, /&lt;script&gt;alert/); assert.match(p.text, /version 1\.0\.0/); assert.equal(p.headers.get("cache-control"), "no-store"); assert.match(p.headers.get("content-security-policy"), /form-action 'self'/); assert.equal(p.headers.get("set-cookie"), null);
  assert.ok(!p.text.includes(t.secret)); assert.match((await get("/forum?kind=bug&about=lsw-4-players")).text, new RegExp(mark)); assert.ok(!(await get("/forum?kind=help")).text.includes(mark));
  const r = await post(`/forum/${t.id}`, { text: "Same here" }); assert.equal(r.status, 200, r.text); const after = await get(`/forum/${t.id}`); assert.match(after.text, /Same here/); assert.match(after.text, /<b>Guest<\/b>/);
});
test("bad posts are explained and nothing typed is lost", async () => {
  const from = ip(), bad = [{ title: "x" }, { text: "short" }, { text: "a".repeat(5001) }, { text: "x\n".repeat(300) }, { name: "Mixutin" }, { name: "M1xut\u200bin" }, { name: "Admin" }, { name: "M\u0456xutin" }, { name: "Site owner" }, { name: "M\u0131xutin" }, { name: "Mixu\u0167in" }, { kind: "__proto__" }, { kind: "nope" }, { text: "http://a http://b http://c http://d spam" }, { name: "n".repeat(31) }];
  for (const b of bad) { const r = await topic(b, from); assert.equal(r.status, 422, JSON.stringify(b).slice(0, 60)); assert.match(r.text, /role="alert"/); }
  assert.match((await topic({ title: "x", text: "keep <this> text" })).text, /keep &lt;this&gt; text/); assert.equal((await topic({ name: "Bj\u00f8rn \u0416\u0435\u043d\u044f" })).status, 200); assert.equal((await topic({ name: "Badminton fan" })).status, 200);
});
test("other sites, wrong types and huge posts are refused", async () => {
  const ok = { kind: "talk", title: "Hello there", text: `Some text ${word()}` };
  for (const h of [{ "sec-fetch-site": "cross-site" }, { "sec-fetch-site": "same-site" }, { "sec-fetch-site": "none" }, { "sec-fetch-site": "", origin: "https://evil.example" }, { "content-type": "text/plain" }]) assert.equal((await post("/forum/new", ok, ip(), h)).status, 400, JSON.stringify(h));
  assert.equal((await post("/forum/new", { ...ok, text: "a".repeat(300000) })).status, 400); assert.equal((await post("/forum/new", { ...ok, text: "a".repeat(70000) })).status, 422);
  for (const p of ["/forum/0", "/forum/999999999", "/forum/abc", "/forum/1x", "/forum/report", "/forum/delete/abc", `/forum/delete/${"0".repeat(32)}`, "/forumx"]) assert.equal((await get(p)).status, 404, p);
  for (const q of ["page=-1", "page=1e99", "page=abc", "kind=constructor", "about=' OR 1=1", "kind=%00"]) assert.equal((await get(`/forum?${q}`)).status, 200, q);
  assert.equal((await post("/forum/999999999", { text: "hello" })).status, 404); assert.equal((await post("/forum", ok)).status, 404); assert.equal((await get("/forum/")).status, 301);
});
test("bots, floods and doubles are stopped", async () => {
  const mark = word(), b = await topic({ title: mark, subject: "http://spam" }); assert.equal(b.status, 422); assert.ok(!b.id); assert.ok(!(await get("/forum")).text.includes(mark));
  const from = ip(), text = `The very same text ${word()} that is long enough`; assert.equal((await topic({ text }, from)).status, 200); assert.equal((await topic({ text }, from)).status, 409); assert.equal((await topic({ text })).status, 409, "someone else with the same text");
  const same = word(), twice = ip(), once = randomBytes(16).toString("hex"), many = await Promise.all(Array.from({ length: 4 }, () => topic({ title: same, text: `At once ${same}`, once }, twice))); assert.ok(many.every((r) => r.status === 200 && r.secret === many[0].secret && r.id === many[0].id), "a double click is one post with one link");
  const flood = ip(), got = []; for (let i = 0; i < 8; i++) got.push((await topic({}, flood.replace(/::1$/, `::${i + 1}`))).status); assert.ok(got.includes(429), got.join()); assert.ok(got.filter((s) => s === 200).length <= 5);
});
test("the private link deletes a post, and only that one", async () => {
  const text = `Secret plan ${word()}`, t = await topic({ title: `Mine ${word()}`, version: "9.9.9", text }); await post(`/forum/${t.id}`, { text: "A reply that stays" });
  const ask = await get(`/forum/delete/${t.secret}`); assert.equal(ask.status, 200); assert.ok((await get(`/forum/${t.id}`)).text.includes(text), "opening the link deletes nothing");
  assert.equal((await post(`/forum/delete/${t.secret}`, "", ip(), { "sec-fetch-site": "cross-site" })).status, 400); assert.equal((await post(`/forum/delete/${t.secret}`, "")).status, 200);
  const p = await get(`/forum/${t.id}`); assert.equal(p.status, 200); assert.ok(!p.text.includes(text) && !/Mine [0-9a-f]|9\.9\.9/.test(p.text)); assert.match(p.text, /A reply that stays/); assert.equal((await get(`/forum/delete/${t.secret}`)).status, 404);
  const alone = await topic(); await post(`/forum/delete/${alone.secret}`, ""); assert.equal((await get(`/forum/${alone.id}`)).status, 404);
});
test("three different people can hide a post, one person can't", async () => {
  const t = await topic(), id = (await get(`/forum/${t.id}`)).text.match(/name="post" value="(\d+)"/)[1], one = ip();
  for (let i = 0; i < 4; i++) assert.equal((await post("/forum/report", { post: id, reason: "spam" }, one)).status, 200);
  assert.equal((await get(`/forum/${t.id}`)).status, 200); await post("/forum/report", { post: id }); assert.equal((await get(`/forum/${t.id}`)).status, 200); await post("/forum/report", { post: id }); assert.equal((await get(`/forum/${t.id}`)).status, 404);
  assert.equal((await post("/forum/report", { post: "999999999" })).status, 404); for (const p of ["", "abc", "-1", "1 OR 1=1"]) assert.ok([400].includes((await post("/forum/report", { post: p })).status), p);
});
test("deleting can't bring back a topic that was taken down, and a lost reply is given back", async () => {
  const t = await topic(); await post(`/forum/${t.id}`, { text: "still here" }); const id = (await get(`/forum/${t.id}`)).text.match(/name="post" value="(\d+)"/)[1];
  for (let i = 0; i < 3; i++) await post("/forum/report", { post: id }); assert.equal((await get(`/forum/${t.id}`)).status, 404);
  const r = await post(`/forum/${t.id}`, { text: "my long <reply>" }); assert.equal(r.status, 404); assert.match(r.text, /my long &lt;reply&gt;/);
  assert.equal((await post(`/forum/delete/${t.secret}`, "")).status, 200); assert.equal((await get(`/forum/${t.id}`)).status, 404); assert.equal((await get(`/forum/delete/${t.secret}`)).status, 404);
});
test("the daily tidy forgets senders and only clears out old, decided posts", () => {
  const db = new DatabaseSync(":memory:"); db.exec(readFileSync(new URL("../migrations/0004_forum.sql", import.meta.url), "utf8"));
  const now = new Date("2026-12-23T12:00:00Z"), ago = (d) => new Date(now - d * 864e5).toISOString(), thread = (id) => db.prepare("INSERT INTO forum_threads (id, key, kind, title, created, active) VALUES (?, ?, 'talk', 'T', ?, ?)").run(id, `k${id}`, ago(50), ago(50));
  const add = (id, t, first, hidden, removed, text = "x", made = 50) => db.prepare("INSERT INTO forum_posts (id, thread, first, name, text, created, hidden, removed, who) VALUES (?, ?, ?, 'n', ?, ?, ?, ?, 'w')").run(id, t, first, text, ago(made), hidden, removed);
  [1, 2, 3, 4, 5, 6].forEach(thread);
  add(1, 1, 1, 1, ago(40)); add(2, 1, 0, 0, null); // taken down long ago: all of it goes
  add(3, 2, 1, 1, ago(5)); add(4, 2, 0, 0, null); // taken down lately: stays, hidden
  add(5, 3, 1, 2, ago(40), ""); add(6, 3, 0, 0, null); // the author left, the replies stay
  add(7, 4, 1, 2, ago(40), ""); add(8, 4, 0, 1, null); // the last reply was hidden by reports: waits for a decision
  add(9, 5, 1, 0, null, "x", 0);
  add(10, 6, 1, 1, ago(40)); add(11, 6, 0, 0, null); add(12, 6, 0, 1, null); // taken down, but a reply still waits: never comes back
  db.exec("UPDATE forum_threads SET key = 'gone:' || id WHERE id IN (3, 4)"); for (const t of [1, 2, 3, 4, 5, 6]) db.prepare(RECOUNT).run({ "?1": t }); db.exec(`INSERT INTO forum_state VALUES ('salt:2026-12-22', 'a'), ('salt:2026-12-23', 'b'), ('mode', 'open'); INSERT INTO forum_reports (post, who, created) VALUES (8, 'w', '${ago(40)}'), (6, 'w', '${ago(40)}'), (1, 'w', '${ago(1)}')`);
  for (let i = 0; i < 2; i++) for (const [sql, ...v] of tidying(now)) db.prepare(sql).run(...v);
  db.exec("UPDATE forum_posts SET hidden = 0 WHERE id = 12"); db.prepare(RECOUNT).run({ "?1": 6 });
  const list = (q) => db.prepare(q).all().map((r) => Object.values(r).join(":")).join(" ");
  assert.equal(list("SELECT id FROM forum_posts ORDER BY id"), "3 4 6 8 9 11 12"); assert.equal(list("SELECT id, hidden FROM forum_threads ORDER BY id"), "2:1 3:0 4:1 5:0 6:1"); assert.equal(list("SELECT id FROM forum_posts WHERE who IS NOT NULL"), "9"); assert.equal(list("SELECT key FROM forum_state ORDER BY key"), "mode salt:2026-12-23"); assert.equal(list("SELECT post FROM forum_reports"), "8");
});
test("sending the same form again after deleting or a takedown is answered honestly", async () => {
  const from = ip(), o = { once: randomBytes(16).toString("hex"), text: `Once more ${word()}` }, a = await topic(o, from); await post(`/forum/delete/${a.secret}`, ""); const b = await topic(o, from); assert.equal(b.status, 200); assert.notEqual(b.id, a.id);
  const id = (await get(`/forum/${b.id}`)).text.match(/name="post" value="(\d+)"/)[1]; for (let i = 0; i < 3; i++) await post("/forum/report", { post: id });
  const c = await topic(o, from); assert.equal(c.status, 409); assert.match(c.text, /taken down/); assert.equal((await topic({ text: o.text }, from)).status, 409, "the same text in a new form");
});
