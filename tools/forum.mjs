// Looks after the forum. Add --local to try it on the test site.
//   node tools/forum.mjs                      the newest posts
//   node tools/forum.mjs reports              reported posts that wait for a decision
//   node tools/forum.mjs read <topic>         one topic with everything in it
//   node tools/forum.mjs answer <topic> "…"   reply as Mixutin
//   node tools/forum.mjs done|close|open <topic>
//   node tools/forum.mjs remove <post>        take a post down (deleted for good after 30 days), also one that reports already hid
//   node tools/forum.mjs restore <post>       show it again, and ignore reports about it
//   node tools/forum.mjs sweep <post>         take down everything its sender posted that day
//   node tools/forum.mjs off|on               stop or allow new posts
import { execFileSync } from "node:child_process";
import { mkdirSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { RECOUNT } from "../site/src/forum-sql.ts";

const root = join(dirname(fileURLToPath(import.meta.url)), ".."), site = join(root, "site"), args = process.argv.slice(2).filter((a) => a !== "--local"), where = process.argv.includes("--local") ? "--local" : "--remote";
const quote = (s) => `'${String(s).replaceAll("'", "''").replaceAll("\0", "")}'`, now = quote(new Date().toISOString()), recount = (t) => `${RECOUNT.replaceAll("?1", t)};`;
const run = (...a) => execFileSync(process.execPath, [join(site, "node_modules/wrangler/bin/wrangler.js"), "d1", "execute", "DB", where, "--yes", ...a], { cwd: site, encoding: "utf8", stdio: ["ignore", "pipe", "inherit"], maxBuffer: 256 << 20, env: { ...process.env, WRANGLER_HIDE_BANNER: "true" } });
const ask = (sql) => JSON.parse(run("--json", "--command", sql))[0].results;
const change = (sql) => { const f = join(root, "dist", "forum.sql"); mkdirSync(dirname(f), { recursive: true }); writeFileSync(f, sql); run("--file", f); };
// Posts are written by strangers, so nothing in them may control the terminal.
const clean = (s) => String(s).replace(/[^\P{C}\n]/gu, "");
const state = (p) => (!p.text ? " [DELETED BY ITS AUTHOR]" : !p.hidden ? "" : p.removed ? " [TAKEN DOWN]" : " [HIDDEN BY REPORTS, WAITING FOR YOU]");
const show = (p) => console.log(`\n#${p.id} in topic ${p.thread}, "${clean(p.title)}" (${p.kind}${p.about ? `, ${p.about}` : ""})${state(p)}${p.reports ? ` reported ${p.reports}x${p.reasons ? `: ${clean(p.reasons)}` : ""}` : ""}\n${clean(p.name)}, ${p.created}\n${clean(p.text).replace(/^/gm, "  ")}`);
const POSTS = "SELECT p.*, t.title, t.kind, t.about, (SELECT count(*) FROM forum_reports WHERE post = p.id) AS reports, (SELECT group_concat(reason, ' / ') FROM forum_reports WHERE post = p.id AND reason != '') AS reasons FROM forum_posts p JOIN forum_threads t ON t.id = p.thread";
const id = () => { if (!/^[1-9]\d{0,8}$/.test(args[1] ?? "")) throw new Error("Say which one, as a number."); return Number(args[1]); };
const one = (table) => { const r = ask(`SELECT * FROM ${table} WHERE id = ${id()}`)[0]; if (!r) throw new Error("There is no such number."); return r; };

const commands = { // the answer is written as hex, because Wrangler trips over some words in it
  new: () => { const l = ask(`${POSTS} ORDER BY p.id DESC LIMIT 20`); l.reverse().forEach(show); if (!l.length) console.log("No posts yet."); },
  reports: () => { const l = ask(`${POSTS} WHERE p.text != '' AND ((p.hidden = 1 AND p.removed IS NULL) OR (p.kept = 0 AND p.hidden = 0 AND EXISTS (SELECT 1 FROM forum_reports WHERE post = p.id))) ORDER BY p.id`); l.forEach(show); if (!l.length) console.log("Nothing to look at."); },
  read: () => { const l = ask(`${POSTS} WHERE p.thread = ${id()} ORDER BY p.id`); l.forEach(show); if (!l.length) console.log("There is no such topic."); },
  answer: () => { const t = one("forum_threads"), text = (args[2] ?? "").trim(); if (!text || text.length > 5000) throw new Error("Write the answer in quotes, up to 5,000 characters."); change(`INSERT INTO forum_posts (thread, owner, name, text, created) VALUES (${t.id}, 1, 'Mixutin', CAST(X'${Buffer.from(text).toString("hex")}' AS TEXT), ${now});\n${recount(t.id)}`); console.log(`Answered: https://0x11a.org/forum/${t.id}`); },
  remove: () => { const p = one("forum_posts"); if (p.hidden === 2 || p.removed) return console.log("It's already gone."); change(`UPDATE forum_posts SET hidden = 1, removed = ${now} WHERE id = ${p.id} AND removed IS NULL;\n${recount(p.thread)}`); console.log("Taken down."); },
  restore: () => { const p = one("forum_posts"); if (!p.text) throw new Error("Its author deleted it, so it can't come back."); change(`UPDATE forum_posts SET hidden = 0, removed = NULL, kept = 1 WHERE id = ${p.id} AND hidden != 2;\n${recount(p.thread)}`); console.log("It's shown, and reports won't hide it again."); },
  sweep: () => {
    const p = one("forum_posts"); if (!p.who) throw new Error("It's too old to know what else its sender posted. Use remove.");
    const l = ask(`SELECT id, thread FROM forum_posts WHERE who = ${quote(p.who)} AND removed IS NULL`); if (!l.length) return console.log("Nothing left to take down.");
    change(`UPDATE forum_posts SET hidden = 1, removed = ${now} WHERE removed IS NULL AND id IN (${l.map((x) => x.id)});\n${[...new Set(l.map((x) => x.thread))].map(recount).join("\n")}`); console.log(`Took down ${l.length}.`);
  },
};
for (const [word, status] of [["done", "done"], ["close", "closed"], ["open", "open"]]) commands[word] = () => { change(`UPDATE forum_threads SET status = '${status}' WHERE id = ${one("forum_threads").id};`); console.log(`The topic is ${status}.`); };
for (const [word, mode] of [["off", "closed"], ["on", "open"]]) commands[word] = () => { change(`INSERT INTO forum_state (key, value) VALUES ('mode', '${mode}') ON CONFLICT (key) DO UPDATE SET value = excluded.value;`); console.log(`New posts are ${word}.`); };
const command = args[0] ?? "new";
if (!Object.hasOwn(commands, command)) throw new Error(`Use one of: ${Object.keys(commands).join(", ")}`);
commands[command]();
