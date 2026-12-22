// The Discord bot. Discord sends every command and click to POST /discord, so nothing has to stay online for it.
// tools/discord.mjs connects it and uses COMMANDS from here, so this file imports nothing but types.
import type { Edition } from "./news";

/** Set by tools/discord.mjs. Without them the bot is off. */
export interface BotKeys { DISCORD_TOKEN?: string; DISCORD_KEY?: string; DISCORD_APP?: string }
type BotEnv = Pick<Env, "DB"> & BotKeys;
export const NAME = "Horizon", API = "https://discord.com/api/v10", AGENT = "DiscordBot (https://0x11a.org/discord, 1.0)";
/** View channels, send messages, embed links. */
export const PERMISSIONS = "19456";
const ADMIN = 0x8n, MANAGE_SERVER = 0x20n, ONLY_YOU = 64, SERVER_ONLY = { contexts: [0], integration_types: [0] };
export const COMMANDS = [
  { name: "setup", description: "Choose the channel that gets the daily AI news", default_member_permissions: String(MANAGE_SERVER), ...SERVER_ONLY },
  { name: "news", description: "Read the latest AI news (only you see it)", ...SERVER_ONLY },
];
export const inviteLink = (app: string) => `https://discord.com/oauth2/authorize?client_id=${app}&scope=bot+applications.commands&permissions=${PERMISSIONS}`;

interface Server { guild: string; channel: string; role: string; stories: number; last_day: string; fails: number }
interface Interaction { type: number; guild_id?: string; member?: { permissions: string }; data?: { name?: string; custom_id?: string; values?: string[] } }

const safe = (s: string) => s.replace(/[\\*_~`|<>[\]]/g, "\\$&").replace(/:\/\//g, ":\u200b//").replace(/@/g, "@\u200b");
const nice = (day: string) => new Date(`${day}T12:00:00Z`).toLocaleDateString("en-GB", { day: "numeric", month: "long", year: "numeric", timeZone: "UTC" });
/** One day of news as a Discord message. Summaries are left out when they don't fit any more. */
export function message(e: Edition, stories: number, role = ""): Record<string, unknown> {
  let text = "", left = 3900;
  const picked = e.stories.slice(0, stories).map((s) => ({ head: `**[${safe(s.headline)}](${s.links[0].url.replace(/[()]/g, (c) => (c === "(" ? "%28" : "%29"))})**\n`, body: s.summary && `${safe(s.summary)}\n`, from: `-# ${safe(s.links.map((l) => l.source).join(", "))}\n\n` }));
  let heads = picked.reduce((n, s) => n + s.head.length + s.from.length, 0);
  for (const s of picked) { heads -= s.head.length + s.from.length; const body = s.head.length + s.body.length + s.from.length + heads <= left ? s.body : "", part = s.head + body + s.from; if (part.length > left) break; text += part; left -= part.length; }
  return {
    content: role ? `<@&${role}>` : "", allowed_mentions: { parse: [], roles: role ? [role] : [] },
    embeds: [{ title: `AI news, ${nice(e.day)}`, url: `https://0x11a.org/news/${e.day}`, description: text.trim(), color: 0xffab45, footer: { text: "Picked and summed up by an AI. Open the article before you rely on it." } }],
    components: [{ type: 1, components: [{ type: 2, style: 5, label: "All of today's stories", url: `https://0x11a.org/news/${e.day}` }] }],
  };
}

type Sent = { ok: true; embeds: number } | { ok: false; status: number };
/** Posts to a channel. status 0 means no answer in time, so the message may be there. -1 means it never left. */
async function post(token: string, channel: string, body: unknown, wait: number): Promise<Sent> {
  for (let tries = 0; ; tries++) {
    let r: Response;
    try { r = await fetch(`${API}/channels/${channel}/messages`, { method: "POST", headers: { authorization: `Bot ${token}`, "content-type": "application/json", "user-agent": AGENT }, body: JSON.stringify(body), signal: AbortSignal.timeout(wait) }); } catch (e) { return { ok: false, status: (e as Error)?.name === "TimeoutError" ? 0 : -1 }; }
    if (r.ok) return { ok: true, embeds: ((await r.json().catch(() => ({}))) as { embeds?: unknown[] }).embeds?.length ?? 0 };
    const pause = Number(r.headers.get("retry-after")); await r.body?.cancel();
    if (r.status !== 429 || tries >= 2 || wait < 5000 || !(pause <= 20)) return { ok: false, status: r.status };
    await new Promise((f) => setTimeout(f, pause * 1000 + 100));
  }
}

/** Whether the channel is one of this server's. Discord offers only those, but a changed app could send any ID. */
async function inServer(token: string, channel: string, guild: string): Promise<number> {
  try {
    const r = await fetch(`${API}/channels/${channel}`, { headers: { authorization: `Bot ${token}`, "user-agent": AGENT }, signal: AbortSignal.timeout(900) }); if (!r.ok) { await r.body?.cancel(); return r.status; }
    return ((await r.json()) as { guild_id?: string }).guild_id === guild ? 200 : 403;
  } catch { return 0; }
}
const find = (db: D1Database, guild: string) => db.prepare("SELECT * FROM discord WHERE guild = ?").bind(guild).first<Server>();
/** What /setup shows. The other choices open up once there is a channel. */
function panel(s: Server | null, note = ""): Record<string, unknown> {
  const now = s ? `The daily AI news goes to <#${s.channel}>, with ${s.stories} stories${s.role ? ` and a ping for <@&${s.role}>` : ""}. It arrives every morning, usually between 4 and 6 UTC.` : "Pick the channel that should get the daily AI news. It arrives every morning, usually between 4 and 6 UTC.";
  const row = (c: object) => ({ type: 1, components: [c] });
  return { flags: ONLY_YOU, allowed_mentions: { parse: [] }, content: note ? `${note}\n\n${now}` : now, components: [
    row({ type: 8, custom_id: "channel", placeholder: "Pick a channel", channel_types: [0, 5], ...(s && { default_values: [{ id: s.channel, type: "channel" }] }) }),
    ...(s ? [
      row({ type: 6, custom_id: "role", placeholder: "Role to ping (optional)", min_values: 0, max_values: 1, ...(s.role && { default_values: [{ id: s.role, type: "role" }] }) }),
      row({ type: 3, custom_id: "stories", options: [3, 5, 7].map((n) => ({ label: `${n} stories a day`, value: String(n), default: n === s.stories })) }),
      { type: 1, components: [{ type: 2, style: 1, custom_id: "send", label: "Send the latest news now" }, { type: 2, style: 4, custom_id: "off", label: "Turn off" }] },
    ] : []),
  ] };
}
const cant = (channel: string) => `I can't post in <#${channel}>. Give me "View Channel", "Send Messages" and "Embed Links" there, then try again.`, SLOW = "Discord didn't answer properly, so nothing is saved. Wait a minute and try again.";
const closed = (status: number) => status === 403 || status === 404;

async function click(env: BotEnv, guild: string, id: string, value: string, latest: () => Promise<Edition | undefined>): Promise<Record<string, unknown>> {
  const s = await find(env.DB, guild), token = env.DISCORD_TOKEN!, saved = async (note: string) => panel(await find(env.DB, guild), note);
  if (id === "channel" && /^\d{17,20}$/.test(value)) {
    if (s?.channel === value) return panel(s);
    const there = await inServer(token, value, guild); if (there !== 200) return panel(s, closed(there) ? cant(value) : SLOW);
    const hello = await post(token, value, { allowed_mentions: { parse: [] }, embeds: [{ title: "The daily AI news will arrive here", url: "https://0x11a.org/news", description: "Every morning: the biggest AI stories of the day, with links to the articles.", color: 0xffab45 }] }, 1400);
    if (hello.ok ? !hello.embeds : closed(hello.status)) return panel(s, cant(value));
    if (!hello.ok && hello.status !== 0) return panel(s, SLOW);
    // The day of the latest news counts as had, so the first post is tomorrow's. "Send the latest news now" is there for today.
    await env.DB.prepare("INSERT INTO discord (guild, channel, last_day) VALUES (?1, ?2, ?3) ON CONFLICT (guild) DO UPDATE SET channel = ?2, fails = 0").bind(guild, value, (await latest())?.day ?? "").run();
    return saved("Saved.");
  }
  if (!s) return panel(null);
  if (id === "role") {
    if (value === guild) return panel(s, "I don't ping everyone. Pick another role.");
    await env.DB.prepare("UPDATE discord SET role = ? WHERE guild = ?").bind(/^\d{17,20}$/.test(value) ? value : "", guild).run(); return saved(value ? "Saved. If the ping doesn't work, turn on \"Allow anyone to @mention this role\" in the role's settings." : "Saved.");
  }
  if (id === "stories" && ["3", "5", "7"].includes(value)) { await env.DB.prepare("UPDATE discord SET stories = ? WHERE guild = ?").bind(Number(value), guild).run(); return saved("Saved."); }
  if (id === "send") {
    const e = await latest(); if (!e) return panel(s, "There is no news yet. It comes tomorrow morning.");
    const r = await post(token, s.channel, message(e, s.stories), 1800); if (!r.ok) return panel(s, closed(r.status) ? cant(s.channel) : "Discord didn't answer in time. Look in the channel before you try again.");
    await env.DB.prepare("UPDATE discord SET last_day = max(last_day, ?), fails = 0 WHERE guild = ?").bind(e.day, guild).run(); return panel(s, "Sent.");
  }
  if (id === "off") { await env.DB.prepare("DELETE FROM discord WHERE guild = ?").bind(guild).run(); return panel(null, "The daily AI news is off, and this server's settings are deleted."); }
  return panel(s);
}

const bytes = (hex: string) => Uint8Array.from(hex.match(/../g) ?? [], (h) => parseInt(h, 16));
/** Whether Discord really sent this. */
export async function signed(key: string, signature: string, time: string, body: string): Promise<boolean> {
  if (!/^[0-9a-f]{128}$/i.test(signature) || !/^\d{1,12}$/.test(time) || Math.abs(Date.now() / 1000 - Number(time)) > 300) return false;
  const k = await crypto.subtle.importKey("raw", bytes(key), { name: "Ed25519" }, false, ["verify"]); return crypto.subtle.verify("Ed25519", k, bytes(signature), new TextEncoder().encode(time + body));
}
/** Answers a command or a click. */
export async function interact(request: Request, env: BotEnv, latest: () => Promise<Edition | undefined>): Promise<Response> {
  if (!env.DISCORD_TOKEN || !env.DISCORD_KEY) return new Response("The bot isn't connected.", { status: 404 });
  if (!(Number(request.headers.get("content-length")) <= 100_000)) return new Response("Too big", { status: 413 });
  const signature = request.headers.get("x-signature-ed25519") ?? "", time = request.headers.get("x-signature-timestamp") ?? "";
  if (!signature || !time) return new Response("Not signed", { status: 401 });
  const body = await request.text(); if (!(await signed(env.DISCORD_KEY, signature, time, body))) return new Response("Wrong signature", { status: 401 });
  const i = JSON.parse(body) as Interaction, say = (type: number, data?: object) => Response.json({ type, ...(data && { data }) }), whisper = (content: string) => say(4, { content, flags: ONLY_YOU });
  if (i.type === 1) return say(1);
  if (i.type === 2 && i.data?.name === "news") { const e = await latest(); return e ? say(4, { ...message(e, 7), flags: ONLY_YOU }) : whisper("There is no news yet. It comes tomorrow morning."); }
  if (!i.guild_id || !(BigInt(i.member?.permissions ?? 0) & (ADMIN | MANAGE_SERVER))) return whisper("You need the \"Manage Server\" permission to change this.");
  if (i.type === 2 && i.data?.name === "setup") return say(4, panel(await find(env.DB, i.guild_id)));
  if (i.type === 3) return say(7, await click(env, i.guild_id, i.data?.custom_id ?? "", i.data?.values?.[0] ?? "", latest));
  return whisper("I don't know that one.");
}

/** Sends a day of news to every server that hasn't had it. Safe to run again: each server is marked before its message goes out. */
export async function deliver(env: BotEnv, e: Edition): Promise<void> {
  if (!env.DISCORD_TOKEN) return;
  const token = env.DISCORD_TOKEN, list = (await env.DB.prepare("SELECT * FROM discord WHERE last_day < ? ORDER BY guild").bind(e.day).all<Server>()).results, count = { sent: 0, refused: 0, later: 0 }; let stop = false;
  const mark = (s: Server, sql: string, ...v: unknown[]) => env.DB.prepare(`UPDATE discord SET ${sql} WHERE guild = ? AND last_day = ?`).bind(...v, s.guild, e.day).run();
  const one = async (s: Server) => {
    if (!(await env.DB.prepare("UPDATE discord SET last_day = ? WHERE guild = ? AND last_day < ?").bind(e.day, s.guild, e.day).run()).meta.changes) return;
    const r = await post(token, s.channel, message(e, s.stories, s.role), 15_000);
    if (r.ok) { count.sent++; if (s.fails) await mark(s, "fails = 0"); return; }
    // The channel is gone or closed to the bot. After a week of that the server's settings are deleted.
    if (closed(r.status)) { count.refused++; if (s.fails >= 6) await env.DB.prepare("DELETE FROM discord WHERE guild = ? AND channel = ?").bind(s.guild, s.channel).run(); else await mark(s, "fails = fails + 1"); return; }
    // No answer: the message may be there, so it isn't sent twice. Any other error gets another go at the next run.
    // When the token is wrong or nothing gets out any more, the rest waits too.
    count.later++; if (r.status === 401 || r.status === -1) stop = true; if (r.status) await mark(s, "last_day = ?", s.last_day);
  };
  const lane = async () => { for (let s = list.shift(); s && !stop; s = list.shift()) try { await one(s); } catch (x) { console.error(JSON.stringify({ message: "news post failed", error: String(x) })); } };
  await Promise.all(Array.from({ length: 5 }, lane)); console.log(JSON.stringify({ message: "news sent to Discord", day: e.day, ...count }));
}
