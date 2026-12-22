// The Discord bot against a made-up Discord.
import assert from "node:assert/strict";
import { generateKeyPairSync, sign } from "node:crypto";
import { after, beforeEach, test } from "node:test";
import { COMMANDS, deliver, interact, message } from "../src/bot.ts";

const { publicKey, privateKey } = generateKeyPairSync("ed25519"), KEY = publicKey.export({ format: "der", type: "spki" }).subarray(-32).toString("hex");
const G = "111111111111111111", C = "222222222222222222", R = "333333333333333333", real = globalThis.fetch;
const NEWS = { day: "2026-12-22", made_by: "x", created: "", stories: Array.from({ length: 7 }, (_, n) => ({ headline: `Story ${n} [x](https://evil.test) @everyone`, summary: "It happened. ".repeat(38), links: [{ source: "Example", url: "https://example.com/a_(b)" }] })) };
let rows, posts, answer, home; beforeEach(() => { home = G; rows = new Map(); posts = []; answer = () => Response.json({ embeds: [{}] }); globalThis.fetch = async (u, o) => { if (!o.method) return Response.json({ guild_id: home }); posts.push({ url: u, body: JSON.parse(o.body), auth: o.headers.authorization }); return answer(u); }; }); after(() => { globalThis.fetch = real; });
/** Just enough of the database for the bot's own statements. */
const DB = { prepare: (sql) => { let v = []; const s = { bind: (...x) => { v = x; return s; }, first: async () => (rows.has(v[0]) ? { ...rows.get(v[0]) } : null), all: async () => ({ results: [...rows.values()].filter((r) => r.last_day < v[0]).map((r) => ({ ...r })) }), run: async () => {
  if (sql.startsWith("INSERT")) { const o = rows.get(v[0]); rows.set(v[0], o ? { ...o, channel: v[1], fails: 0 } : { guild: v[0], channel: v[1], role: "", stories: 5, last_day: v[2], fails: 0 }); return { meta: { changes: 1 } }; }
  if (sql.startsWith("DELETE")) return { meta: { changes: +rows.delete(v[0]) } };
  const set = /SET (.*) WHERE/.exec(sql)[1].split(/, (?![^(]*\))/), holes = (sql.split("WHERE")[0].match(/\?/g) ?? []).length, r = rows.get(v[holes]); if (!r || (sql.includes("last_day < ?") && !(r.last_day < v[holes + 1])) || (sql.includes("last_day = ?", sql.indexOf("WHERE")) && r.last_day !== v[holes + 1])) return { meta: { changes: 0 } };
  let k = 0; for (const p of set) { const [name, to] = p.split(" = "); r[name] = to === "?" ? v[k++] : to.startsWith("max") ? (r[name] > v[k] ? r[name] : v[k], v[k++]) : to.startsWith("fails +") ? r.fails + 1 : Number(to); } return { meta: { changes: 1 } };
} }; return s; } };
const env = { DB, DISCORD_TOKEN: "secret", DISCORD_KEY: KEY, DISCORD_APP: "1" };
async function send(i, { time = Math.floor(Date.now() / 1000), key = privateKey, change = (b) => b } = {}) {
  const body = JSON.stringify(i), signature = sign(null, Buffer.from(time + body), key).toString("hex"), b = change(body);
  const r = await interact(new Request("https://0x11a.org/discord", { method: "POST", body: b, headers: { "content-length": String(Buffer.byteLength(b)), "x-signature-ed25519": signature, "x-signature-timestamp": String(time) } }), env, async () => NEWS); return { status: r.status, body: r.ok ? await r.json() : null };
}
const boss = { guild_id: G, member: { permissions: "32" } }, click = (id, value, who = boss) => send({ type: 3, ...who, data: { custom_id: id, values: value === undefined ? undefined : [value] } });
const server = (n, over) => { const g = String(BigInt(G) + BigInt(n)); rows.set(g, { guild: g, channel: C, role: "", stories: 5, last_day: "2026-12-21", fails: 0, ...over }); return rows.get(g); };

test("only requests signed by Discord are answered", async () => {
  assert.deepEqual((await send({ type: 1 })).body, { type: 1 });
  assert.equal((await send({ type: 1 }, { key: generateKeyPairSync("ed25519").privateKey })).status, 401); assert.equal((await send({ type: 1 }, { change: (b) => b.replace("1", "2") })).status, 401); assert.equal((await send({ type: 1 }, { time: 1_700_000_000 })).status, 401);
  assert.equal((await interact(new Request("https://0x11a.org/discord", { method: "POST", body: "{}", headers: { "content-length": "2" } }), env)).status, 401); assert.equal((await interact(new Request("https://0x11a.org/discord", { method: "POST", body: "{}" }), { DB })).status, 404);
});
test("setup: pick a channel, a role and an amount, then turn it off", async () => {
  const open = (await send({ type: 2, ...boss, data: { name: "setup" } })).body; assert.equal(open.data.flags, 64); assert.equal(open.data.components.length, 1);
  const picked = (await click("channel", C)).body; assert.equal(picked.type, 7); assert.equal(picked.data.components.length, 4); assert.equal(posts[0].url, `https://discord.com/api/v10/channels/${C}/messages`); assert.equal(rows.get(G).last_day, NEWS.day);
  await click("role", R); await click("stories", "3"); assert.deepEqual([rows.get(G).role, rows.get(G).stories], [R, 3]); await click("stories", "999"); assert.equal(rows.get(G).stories, 3); await click("role", G); assert.equal(rows.get(G).role, R); await click("role"); assert.equal(rows.get(G).role, "");
  await click("send"); assert.equal(posts.at(-1).body.embeds[0].title, "AI news, 22 December 2026"); await click("off"); assert.equal(rows.size, 0);
});
test("setup: a channel the bot can't use isn't saved", async () => {
  answer = () => new Response("{}", { status: 403 }); assert.match((await click("channel", C)).body.data.content, /can't post/); answer = () => Response.json({ embeds: [] }); assert.match((await click("channel", C)).body.data.content, /Embed Links/); assert.equal(rows.size, 0);
  answer = () => new Response("{}", { status: 500 }); assert.match((await click("channel", C)).body.data.content, /nothing is saved/); assert.equal(rows.size, 0);
  posts = []; home = R; assert.match((await click("channel", C)).body.data.content, /can't post/); assert.equal(rows.size + posts.length, 0, "a channel of another server");
});
test("people without Manage Server can only read the news", async () => {
  for (const who of [{ guild_id: G, member: { permissions: "2048" } }, { guild_id: G }, { member: { permissions: "32" } }]) for (const i of [{ type: 2, data: { name: "setup" } }, { type: 3, data: { custom_id: "channel", values: [C] } }, { type: 3, data: { custom_id: "off" } }]) assert.match((await send({ ...i, ...who })).body.data.content, /Manage Server/);
  assert.equal(rows.size + posts.length, 0); assert.equal((await send({ type: 2, guild_id: G, data: { name: "news" } })).body.data.flags, 64);
});
test("messages fit Discord's limits, and news can't ping or hide links", () => {
  for (const n of [3, 5, 7]) { const m = message(NEWS, n, R), t = m.embeds[0].description; assert.ok(t.length <= 4096); assert.equal(t.match(/^\*\*\[/gm).length, n); assert.ok(!/@everyone|\]\(https:\/\/evil/.test(t)); assert.match(t, /a_%28b%29/); assert.deepEqual(m.allowed_mentions, { parse: [], roles: [R] }); }
  for (const c of COMMANDS) assert.ok(c.description.length <= 100);
});
test("every server gets the news once, also when the job runs again", async () => {
  for (let n = 0; n < 12; n++) server(n); await Promise.all([deliver(env, NEWS), deliver(env, NEWS)]); await deliver(env, NEWS); assert.equal(posts.length, 12); assert.ok(posts.every((p) => p.auth === "Bot secret"));
});
test("trouble: closed channels are dropped after a week, errors are tried again, silence isn't", async () => {
  const s = server(0); answer = () => new Response("{}", { status: 403 }); for (let d = 1; d <= 7; d++) { assert.equal(rows.size, 1); await deliver(env, { ...NEWS, day: `2027-01-0${d}` }); } assert.equal(rows.size, 0); assert.equal(s.fails, 6);
  server(1); answer = () => new Response("{}", { status: 500 }); await deliver(env, NEWS); answer = () => Response.json({ embeds: [{}] }); posts = []; await deliver(env, NEWS); assert.equal(posts.length, 1);
  rows.clear(); server(2); answer = () => { throw new DOMException("late", "TimeoutError"); }; await deliver(env, NEWS); posts = []; await deliver(env, NEWS); assert.equal(posts.length, 0);
  rows.clear(); for (let k = 0; k < 60; k++) server(k); let out = 0; posts = []; answer = () => { if (++out > 35) throw new Error("Too many subrequests."); return Response.json({ embeds: [{}] }); }; await deliver(env, NEWS); const got = 35; answer = () => { out++; return Response.json({ embeds: [{}] }); }; out = 0; await deliver(env, NEWS); assert.equal(out, 60 - got);
  rows.clear(); server(3); let n = 0; answer = () => (n++ ? Response.json({ embeds: [{}] }) : new Response("{}", { status: 429, headers: { "retry-after": "0.1" } })); await deliver(env, NEWS); assert.equal(n, 2);
  rows.clear(); for (let k = 0; k < 30; k++) server(k); posts = []; answer = () => new Response("{}", { status: 401 }); await deliver(env, NEWS); assert.ok(posts.length <= 5); assert.ok([...rows.values()].every((r) => r.last_day === "2026-12-21"));
});
