import { allMods } from "./data";
import { KINDS, RECOUNT, tidying } from "./forum-sql";
import { Html, html } from "./html";
import { layout } from "./pages";

/** The forum has no accounts, so these limits are what keeps it usable. All of them are per day (UTC) unless they say otherwise. */
const LIMIT = { posts: 20, threads: 5, reports: 30, everyone: 300, replies: 200, hideAfter: 3 }, PER_PAGE = 30, BODY = 256_000;
interface Thread { id: number; kind: string; about: string; version: string; title: string; status: string; created: string; active: string; replies: number; hidden: number }
interface Post { id: number; first: number; owner: number; name: string; text: string; created: string }
type Fields = Record<"kind" | "about" | "version" | "title" | "name" | "text" | "once", string>;
type Answer = { body: Html; status: number } | null;

const hex = (b: ArrayBuffer | Uint8Array) => [...new Uint8Array(b as ArrayBuffer)].map((x) => x.toString(16).padStart(2, "0")).join("");
const sha = async (s: string) => hex(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(s)));
const random = () => hex(crypto.getRandomValues(new Uint8Array(16)));
const when = (iso: string) => html`<time datetime="${iso}">${new Date(iso).toLocaleString("en-GB", { day: "numeric", month: "long", year: "numeric", hour: "2-digit", minute: "2-digit", timeZone: "UTC" })} UTC</time>`;
const count = (n: number) => (n === 1 ? "1 reply" : `${n} replies`);

/** Takes out characters that are invisible, turn text around or pile up on top of each other. */
const plain = (s: string) => s.normalize("NFC").replace(/\r\n?/g, "\n").replace(/[^\P{C}\n\t\u200d]|[\u2028\u2029\u115f\u1160\u3164\uffa0]/gu, "").replace(/(\p{M}{3})\p{M}+/gu, "$1");
const line = (s: string) => plain(s).replace(/\s+/g, " ").trim();
const block = (s: string) => plain(s).replace(/[^\S\n]+\n/g, "\n").replace(/\n{3,}/g, "\n\n").trim();
/** Names that would look like they speak for the site. A letter that isn't plain a to z becomes a ?, which may stand for any letter, so look-alikes don't help. */
const taken = (name: string) => {
  const s = name.normalize("NFKD").toLowerCase().replace(/[1l|!]/g, "i").replace(/0/g, "o").replace(/7/g, "t").replace(/4|@/g, "a").replace(/\P{L}/gu, "").replace(/[^a-z]/gu, "?");
  return /^(the|site)?(admin|administrator|moderator|mod|owner)$/.test(s) || [...s.matchAll(/(?=([m?][i?][x?][u?][t?][i?][n?]))/g)].some((m) => m[1].replaceAll("?", "").length > 3);
};

async function topics(env: Env): Promise<[string, string][]> {
  return [...(await allMods(env.DB)).map((m): [string, string] => [m.manifest.id, `${m.manifest.name} (${m.manifest.game.name})`]), ["app", "The Workshop app"], ["pulsar", "Pulsar"], ["horizon", "Horizon for Discord"], ["site", "This website"]];
}
/** A code for whoever is sending this, good for one day. The random value behind it is deleted afterwards, so it can't be traced back. */
async function sender(req: Request, env: Env, day: string): Promise<string> {
  const ip = address(req);
  const [, r] = await env.DB.batch<{ value: string }>([env.DB.prepare("INSERT OR IGNORE INTO forum_state (key, value) VALUES (?, ?)").bind(`salt:${day}`, random()), env.DB.prepare("SELECT value FROM forum_state WHERE key = ?").bind(`salt:${day}`)]);
  return sha(`${r.results[0].value} ${ip}`);
}
/** One home connection has many IPv6 addresses that share the first half, so only that half counts. */
function address(req: Request): string {
  const ip = req.headers.get("cf-connecting-ip") ?? "unknown"; if (!ip.includes(":") || ip.includes(".")) return ip;
  const [a, b] = ip.toLowerCase().split("::"), left = a ? a.split(":") : [], right = b ? b.split(":") : [];
  return [...left, ...Array(Math.max(0, ip.includes("::") ? 8 - left.length - right.length : 0)).fill("0"), ...right].slice(0, 4).map((x) => x.replace(/^0+(?=.)/, "")).join(":");
}

const options = (list: [string, string][], now: string) => html`${list.map(([v, l]) => html`<option value="${v}"${v === now && new Html(" selected")}>${l}</option>`)}`;
const problem = (error?: string) => error && html`<p class="problem" role="alert">${error}</p>`;
/** Name, text and button, the same for a new thread and a reply. Real people never see "subject". "once" makes a double click count as one post. */
const writer = (f: Fields, label: string, hint: string, button: string) => html`<label for="text">${label}</label>${hint && html`<p class="hint" id="hint">${hint}</p>`}
<textarea id="text" name="text" rows="9" required${hint && new Html(' aria-describedby="hint"')}>${"\n"}${f.text}</textarea>
<label for="name">Your name, if you like</label><input id="name" name="name" maxlength="30" autocomplete="nickname" value="${f.name}" placeholder="Guest">
<div class="extra" aria-hidden="true"><label for="subject">Leave this empty</label><input id="subject" name="subject" tabindex="-1" autocomplete="off"></div><input type="hidden" name="once" value="${random()}">
<p class="hint">Everyone can read this, so leave out private things like your email address, passwords or your real name.</p>
<p class="actions"><button class="button">${button}</button></p>`;

const CLOSED = "New posts are switched off for the moment. You can still read everything.";
const open = async (env: Env) => (await env.DB.prepare("SELECT value FROM forum_state WHERE key = 'mode'").first<string>("value")) !== "closed";

async function listPage(env: Env, q: URLSearchParams): Promise<Html> {
  const kind = Object.hasOwn(KINDS, q.get("kind") ?? "") ? q.get("kind")! : "", names = await topics(env), about = names.some(([v]) => v === q.get("about")) ? q.get("about")! : "";
  const n = Math.min(500, Math.max(1, Math.trunc(Number(q.get("page"))) || 1));
  const { results } = await env.DB.prepare("SELECT * FROM forum_threads WHERE hidden = 0 AND (?1 = '' OR kind = ?1) AND (?2 = '' OR about = ?2) ORDER BY active DESC LIMIT ?3 OFFSET ?4").bind(kind, about, PER_PAGE + 1, (n - 1) * PER_PAGE).all<Thread>();
  const link = (k: string, p = 1) => `/forum?${new URLSearchParams({ ...(k && { kind: k }), ...(about && { about }), ...(p > 1 && { page: String(p) }) })}`.replace(/\?$/, ""), name = new Map(names);
  return layout("Forum: Mixutin Workshop", "Report bugs, ask for help and talk about the mods, the app and the games. No login needed.", html`
<section class="wrap page-head"><h1>Forum</h1><p class="lead">Something broken, stuck, or just want to talk? Post it here. You don't need an account.</p>
<p class="actions"><a class="button" href="/forum/new?kind=bug">Report a bug</a><a class="button quiet" href="/forum/new?kind=help">Ask for help</a><a class="button quiet" href="/forum/new?kind=talk">Start a topic</a></p></section>
<section class="wrap"><nav class="tabs" aria-label="Show">${[["", "Everything"], ["bug", "Bug reports"], ["help", "Help"], ["talk", "Talk"]].map(([k, l]) => html`<a href="${link(k)}"${k === kind && new Html(' aria-current="page"')}>${l}</a>`)}</nav>
${about && html`<p>Only showing ${name.get(about)}. <a href="/forum">Show everything</a></p>`}
${results.length ? html`<ul class="threads">${results.slice(0, PER_PAGE).map((t) => html`<li><h2><a href="/forum/${t.id}">${t.title}</a></h2><p class="facts">${KINDS[t.kind].label}${t.about && html`, ${name.get(t.about) ?? t.about}`}. ${count(t.replies)}, last post ${when(t.active)}</p>${badge(t)}</li>`)}</ul>` : html`<p>${n > 1 ? "There's nothing on this page." : "Nothing here yet. Yours can be the first."}</p>`}
${(n > 1 || results.length > PER_PAGE) && html`<p class="actions">${n > 1 && html`<a class="button quiet" href="${link(kind, n - 1)}">Newer</a>`}${results.length > PER_PAGE && html`<a class="button quiet" href="${link(kind, n + 1)}">Older</a>`}</p>`}</section>`, undefined, "forum");
}
const badge = (t: Thread) => t.status !== "open" && html`<span class="badge">${t.status === "done" ? KINDS[t.kind].done : "Closed"}</span>`;

async function newPage(env: Env, f: Fields, error?: string): Promise<Html> {
  const kind = Object.hasOwn(KINDS, f.kind) ? f.kind : "talk", bug = kind === "bug", on = await open(env);
  return layout(`${KINDS[kind].add}: Mixutin Workshop`, "Post on the Mixutin Workshop forum. No login needed.", html`
<section class="wrap post"><p><a href="/forum">Back to the forum</a></p><h1>${KINDS[kind].add}</h1>${on ? html`${problem(error)}
<form class="form" method="post" action="/forum/new"><input type="hidden" name="kind" value="${kind}">
<label for="about">${bug ? "What's broken?" : "What's it about?"}</label><select id="about" name="about">${options([["", "Something else"], ...(await topics(env))], f.about)}</select>
${bug && html`<label for="version">Which version, if you know?</label><input id="version" name="version" maxlength="30" value="${f.version}" placeholder="1.0.0">`}
<label for="title">Title</label><input id="title" name="title" minlength="4" maxlength="100" required value="${f.title}">
${writer(f, bug ? "What happened?" : "Your post", bug ? "Say what you did, what went wrong, and what you expected. If the mod has a log file, paste the last lines. There's room for 5,000 characters." : "Up to 5,000 characters.", bug ? "Send bug report" : "Post")}</form>` : html`<p>${CLOSED}</p>`}</section>`, undefined, "forum");
}

async function threadPage(env: Env, id: number, f: Fields, error?: string): Promise<Html | null> {
  const [a, b] = await env.DB.batch([env.DB.prepare("SELECT * FROM forum_threads WHERE id = ? AND hidden = 0").bind(id), env.DB.prepare("SELECT id, first, owner, name, text, created FROM forum_posts WHERE thread = ? AND hidden = 0 ORDER BY id LIMIT 500").bind(id)]);
  const t = a.results[0] as Thread | undefined, posts = b.results as Post[]; if (!t) return null;
  const about = new Map(await topics(env)).get(t.about) ?? t.about, full = t.replies >= LIMIT.replies, on = await open(env);
  return layout(`${t.title}: Mixutin Workshop`, `${KINDS[t.kind].label} on the Mixutin Workshop forum.`, html`
<section class="wrap post"><p><a href="/forum">Back to the forum</a></p><h1 class="topic">${t.title}</h1><p class="facts">${KINDS[t.kind].label}${about && html`, ${about}`}${t.version && html`, version ${t.version}`}</p>${badge(t)}
${!posts[0]?.first && html`<p>The first post was deleted by the person who wrote it.</p>`}
${posts.map((p) => html`<article class="entry${p.owner ? " owner" : ""}" id="p${p.id}"><p class="facts"><b>${p.name}</b>${p.owner ? html` <span class="badge">Made this site</span>` : ""} ${when(p.created)}</p><div class="said">${p.text}</div>
${!p.owner && html`<details><summary>Report this post</summary><form class="form" method="post" action="/forum/report"><input type="hidden" name="post" value="${p.id}"><label for="r${p.id}">What's wrong with it?</label><input id="r${p.id}" name="reason" maxlength="200"><p><button class="button quiet">Report</button></p></form></details>`}</article>`)}
${t.status === "closed" ? html`<p>This topic is closed, so it can't get new replies.</p>` : full ? html`<p>This topic is full. Start a new one if there's more to say.</p>` : !on ? html`<p>${CLOSED}</p>` : html`<h2 id="reply">Reply</h2>${problem(error)}<form class="form" method="post" action="/forum/${id}#reply">${writer(f, "Your reply", "", "Post reply")}</form>`}</section>`, undefined, "forum");
}
const note = (title: string, body: Html, status = 200): Answer => ({ status, body: layout(`${title}: Mixutin Workshop`, title, html`<section class="wrap post"><h1>${title}</h1>${body}<p><a href="/forum">Back to the forum</a></p></section>`, undefined, "forum") });

/** Reads a form of ours. Anything too big, of another type or sent from another site is refused. */
async function read(req: Request, url: URL): Promise<URLSearchParams | null> {
  const from = req.headers.get("sec-fetch-site"), origin = req.headers.get("origin"), size = Number(req.headers.get("content-length") ?? NaN);
  if (from ? from !== "same-origin" : origin !== url.origin) return null;
  if (!(size <= BODY) || !/^application\/x-www-form-urlencoded\b/i.test(req.headers.get("content-type") ?? "")) return null;
  return new URLSearchParams(await req.text());
}
const fields = (q: URLSearchParams): Fields => ({ kind: q.get("kind") ?? "", about: q.get("about") ?? "", version: line(q.get("version") ?? ""), title: line(q.get("title") ?? ""), name: line(q.get("name") ?? ""), text: block(q.get("text") ?? ""), once: /^[0-9a-f]{32}$/.test(q.get("once") ?? "") ? q.get("once")! : random() });

/** What's wrong with a post, in words for the person who wrote it. */
function wrong(f: Fields, thread: boolean): string | undefined {
  if (thread && (f.title.length < 4 || f.title.length > 100)) return "The title needs 4 to 100 characters.";
  if (f.version.length > 30) return "The version can have up to 30 characters.";
  if (f.name.length > 30) return "The name can have up to 30 characters.";
  if (taken(f.name)) return "That name is reserved. Please pick another one.";
  if (f.text.length < (thread ? 10 : 1)) return thread ? "Write a bit more, so others know what it's about." : "The reply is empty.";
  if (f.text.length > 5000) return "That's too long. A post can have up to 5,000 characters.";
  if (f.text.split("\n").length > 200) return "That's too many lines. A post can have up to 200.";
  if ((f.text.match(/https?:\/\/|www\./gi)?.length ?? 0) > 3) return "A post can have up to 3 links.";
}
/** Saves a post, and its thread if it starts one. The limits are checked again while saving, so sending many at once doesn't get around them. */
async function save(req: Request, env: Env, f: Fields, thread: number): Promise<{ error: string } | { thread: number; secret: string }> {
  const now = new Date().toISOString(), day = now.slice(0, 10), who = await sender(req, env, day), secret = (await sha([f.once, who, thread, f.title, f.text].join("\n"))).slice(0, 32), key = await sha(secret), db = env.DB;
  // The same form sent twice, by a double click or a bad connection, leads to the same post and the same private link.
  const before = async () => { const p = await db.prepare("SELECT thread, hidden FROM forum_posts WHERE secret = ?").bind(key).first<{ thread: number; hidden: number }>(); return p && (p.hidden ? { error: "This post was taken down." } : { thread: p.thread, secret }); }, sent = await before(); if (sent) return sent;
  const used = (await db.prepare(`SELECT (SELECT count(*) FROM forum_posts WHERE who = ?1) AS mine, (SELECT count(*) FROM forum_posts WHERE who = ?1 AND first = 1) AS topics, (SELECT count(*) FROM forum_posts WHERE created >= ?2 AND owner = 0) AS everyone,
    EXISTS (SELECT 1 FROM forum_posts WHERE created >= ?2 AND text = ?3 AND (who = ?1 OR (hidden = 0 AND length(text) >= 40))) AS same`).bind(who, day, f.text).first<{ mine: number; topics: number; everyone: number; same: number }>())!;
  if (used.same) return { error: "That's already posted." };
  if (used.mine >= LIMIT.posts || (!thread && used.topics >= LIMIT.threads)) return { error: "You've posted a lot today. Try again tomorrow." };
  if (used.everyone >= LIMIT.everyone) return { error: "The forum has had very many posts today. Try again tomorrow." };
  const room = `(SELECT count(*) FROM forum_posts WHERE who = ?1) < ${LIMIT.posts} AND (SELECT count(*) FROM forum_posts WHERE created >= ?2 AND owner = 0) < ${LIMIT.everyone} AND NOT EXISTS (SELECT 1 FROM forum_posts WHERE who = ?1 AND text = ?3)`;
  const post = (where: string) => `INSERT INTO forum_posts (thread, first, name, text, created, who, secret) SELECT id, ?4, ?5, ?3, ?6, ?1, ?7 FROM forum_threads WHERE ${where} AND ${room}`, values = [who, day, f.text, thread ? 0 : 1, f.name || "Guest", now, key];
  if (thread) {
    const [r] = await db.batch([db.prepare(post(`id = ?8 AND hidden = 0 AND status != 'closed' AND replies < ${LIMIT.replies}`)).bind(...values, thread), db.prepare(RECOUNT).bind(thread)]);
    return r.meta.changes ? { thread, secret } : (await before()) ?? { error: "That couldn't be posted. The topic may have been closed." };
  }
  const [, r, t] = await db.batch<{ id: number }>([
    db.prepare(`INSERT INTO forum_threads (key, kind, about, version, title, created, active) SELECT ?4, ?5, ?6, ?7, ?8, ?9, ?9 WHERE ${room} AND (SELECT count(*) FROM forum_posts WHERE who = ?1 AND first = 1) < ${LIMIT.threads}`).bind(who, day, f.text, key, f.kind, f.about, f.version, f.title, now),
    db.prepare(post("key = ?7")).bind(...values), db.prepare("SELECT id FROM forum_threads WHERE key = ?").bind(key),
  ]);
  return r.meta.changes ? { thread: t.results[0].id, secret } : (await before()) ?? { error: "That couldn't be posted. Try again in a minute." };
}
async function send(req: Request, env: Env, url: URL, thread: number): Promise<Answer> {
  const q = await read(req, url); if (!q) return note("That didn't work", html`<p>Open the forum on this site and send your post from there.</p>`, 400);
  const f = fields(q), again = async (error: string, status: number): Promise<Answer> => { const body = thread ? await threadPage(env, thread, f, error) : await newPage(env, f, error); return body ? { body, status } : lost("This topic is gone.", 404); };
  const lost = (why: string, status: number) => note("That couldn't be posted", html`<p>${why}</p>${f.text && html`<div class="form"><label for="text">Here's what you wrote, so you can copy it</label><textarea id="text" rows="9" readonly>${"\n"}${f.text}</textarea></div>`}`, status);
  if (!(await open(env))) return lost(CLOSED, 503);
  if (thread) {
    const t = await env.DB.prepare("SELECT status, replies FROM forum_threads WHERE id = ? AND hidden = 0").bind(thread).first<{ status: string; replies: number }>();
    if (!t) return lost("This topic is gone.", 404); if (t.status === "closed" || t.replies >= LIMIT.replies) return lost("This topic was closed or is full, so it can't get new replies.", 409);
  }
  if (q.get("subject")) return again("Something filled in a hidden field that has to stay empty, which is what spam bots do. If you're a person, just send it again.", 422);
  if (!thread) { if (!Object.hasOwn(KINDS, f.kind)) return again("Pick what kind of post it is.", 422); if (f.about && !(await topics(env)).some(([v]) => v === f.about)) f.about = ""; if (f.kind !== "bug") f.version = ""; }
  const bad = wrong(f, !thread); if (bad) return again(bad, 422);
  if (!(await env.POSTING.limit({ key: address(req) })).success) return again("That was quick. Wait a minute, then send it again.", 429);
  const r = await save(req, env, f, thread); if ("error" in r) return again(r.error, 409);
  return note("Your post is up", html`<p>Everyone can read it now. There are no notifications, so come back to see the replies.</p><p class="actions"><a class="button" href="/forum/${r.thread}">See it</a></p>
<h2>Want to delete it later?</h2><p>Save this private link. It's shown only once, and anyone who has it can delete your post.</p><p class="hash"><a href="/forum/delete/${r.secret}">${url.host}/forum/delete/${r.secret}</a></p>`);
}
async function report(req: Request, env: Env, url: URL): Promise<Answer> {
  const q = await read(req, url), id = Number(q?.get("post")); if (!q || !Number.isSafeInteger(id) || id < 1) return note("That didn't work", html`<p>Open the post on this site and report it from there.</p>`, 400);
  if (!(await env.POSTING.limit({ key: address(req) })).success) return note("That was quick", html`<p>Wait a minute, then try again.</p>`, 429);
  const now = new Date().toISOString(), who = await sender(req, env, now.slice(0, 10)), db = env.DB, thread = await db.prepare("SELECT thread FROM forum_posts WHERE id = ? AND hidden = 0 AND owner = 0").bind(id).first<number>("thread");
  if (!thread) return note("There's nothing to report", html`<p>This post is already gone.</p>`, 404);
  if (((await db.prepare("SELECT count(*) AS n FROM forum_reports WHERE who = ?").bind(who).first<number>("n")) ?? 0) >= LIMIT.reports) return note("That's a lot of reports", html`<p>You've reported a lot today. Try again tomorrow.</p>`, 429);
  await db.batch([
    db.prepare(`INSERT OR IGNORE INTO forum_reports (post, who, reason, created) SELECT ?1, ?2, ?3, ?4 WHERE (SELECT count(*) FROM forum_reports WHERE who = ?2) < ${LIMIT.reports}`).bind(id, who, line(q.get("reason") ?? "").slice(0, 200), now),
    db.prepare(`UPDATE forum_posts SET hidden = 1 WHERE id = ?1 AND hidden = 0 AND owner = 0 AND kept = 0 AND (SELECT count(DISTINCT who) FROM forum_reports WHERE post = ?1 AND created >= ?2) >= ${LIMIT.hideAfter}`).bind(id, now.slice(0, 10)),
    db.prepare(RECOUNT).bind(thread),
  ]);
  return note("Thanks for the report", html`<p>I'll take a look at it. A post that several people report on the same day is hidden until then.</p>`);
}
/** The private link from right after posting. Opening it only asks, so a link preview can't delete anything. */
async function erase(req: Request, env: Env, url: URL, secret: string): Promise<Answer> {
  const db = env.DB, key = await sha(secret), p = await db.prepare("SELECT id, thread, text, hidden FROM forum_posts WHERE secret = ? AND text != ''").bind(key).first<{ id: number; thread: number; text: string; hidden: number }>();
  if (!p) return note("There's nothing to delete", html`<p>This post is already gone, or the link isn't complete.</p>`, 404);
  if (req.method !== "POST") return note("Delete your post?", html`<div class="entry said">${p.text}</div><p>This can't be undone.</p><form method="post" action="/forum/delete/${secret}"><p class="actions"><button class="button">Delete my post</button></p></form>`);
  if (!(await read(req, url))) return note("That didn't work", html`<p>Open your private link and press the button there.</p>`, 400);
  await db.batch([db.prepare("UPDATE forum_posts SET hidden = CASE hidden WHEN 1 THEN 1 ELSE 2 END, removed = ?2, name = '', text = '', secret = '' WHERE id = ?1").bind(p.id, new Date().toISOString()), db.prepare("DELETE FROM forum_reports WHERE post = ?").bind(p.id), db.prepare("UPDATE forum_threads SET key = ? WHERE key = ?").bind(`${p.hidden ? "down" : "gone"}:${p.thread}`, key), db.prepare(RECOUNT).bind(p.thread)]);
  return note("Your post is deleted", html`<p>Its text and name are gone from the site.</p>`);
}

/** Everything under /forum. null means there is no such page. */
export async function forum(req: Request, env: Env, url: URL): Promise<Answer> {
  const path = url.pathname.slice(6), post = req.method === "POST", empty = { ...fields(url.searchParams), version: "", title: "", name: "", text: "" }; let m: RegExpExecArray | null;
  if (path === "" && !post) return { body: await listPage(env, url.searchParams), status: 200 };
  if (path === "/new") return post ? send(req, env, url, 0) : { body: await newPage(env, empty), status: 200 };
  if (path === "/report" && post) return report(req, env, url);
  if ((m = /^\/delete\/([0-9a-f]{32})$/.exec(path))) return erase(req, env, url, m[1]);
  if ((m = /^\/([1-9]\d{0,8})$/.exec(path))) { if (post) return send(req, env, url, Number(m[1])); const body = await threadPage(env, Number(m[1]), empty); return body && { body, status: 200 }; }
  return null;
}
/** Runs every day. */
export const tidyForum = async (db: D1Database, now: Date): Promise<void> => { await db.batch(tidying(now).map(([sql, ...v]) => db.prepare(sql).bind(...v))); };
