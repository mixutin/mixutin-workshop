// The daily AI news by Claude. A Claude scheduled task runs this in the cloud every morning; the steps are in tools/news.md.
//   node tools/news.mjs articles   prints the new articles and the headlines of the last days
//   node tools/news.mjs check      says what's wrong with news.json
//   node tools/news.mjs publish    checks it, then puts it on the branch claude/news, where the site picks it up
import { execFileSync, spawnSync } from "node:child_process";
import { readFileSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { FROM_CLAUDE, gather, plain, readClaude } from "../site/src/gather.ts";

const file = (name) => fileURLToPath(new URL(`../${name}`, import.meta.url)), DRAFT = file("news.json"), ARTICLES = file("news-articles.json");
const git = (args, input) => execFileSync("git", args, { cwd: file("."), input, encoding: "utf8", stdio: ["pipe", "pipe", "pipe"] }).trim();
const today = () => new Date().toISOString().slice(0, 10);

async function articles() {
  const items = await gather(Date.now(), new Set(), 100); if (items.length < 3) throw new Error(`Only ${items.length} articles could be read. If the feeds are blocked here, the cloud environment needs full network access.`);
  let recent = []; try { const r = await fetch("https://0x11a.org/news/feed.xml", { signal: AbortSignal.timeout(15_000) }); if (r.ok) recent = [...(await r.text()).matchAll(/&gt;([^&]{12,130})&lt;\/a&gt;/g)].slice(0, 21).map((m) => plain(m[1], 130)); } catch { /* it works without them */ }
  writeFileSync(ARTICLES, JSON.stringify(items)); console.log(JSON.stringify({ day: today(), recent, articles: items.map((i) => ({ url: i.url, source: i.source, title: i.title, text: i.text, ...(i.points && { discussion: i.points }) })) }, null, 1));
}
function check() {
  const { stories, wrong } = readClaude(JSON.parse(readFileSync(DRAFT, "utf8")), JSON.parse(readFileSync(ARTICLES, "utf8")), today());
  for (const w of wrong) console.log(`Wrong: ${w}`); if (wrong.length || stories.length < 3) { console.log("Fix news.json and check again."); process.exitCode = 1; return false; } console.log(`All ${stories.length} stories are fine.`); return true;
}
function publish() {
  if (!check()) return;
  const [, branch, name] = /\/refs\/heads\/(.+)\/([^/]+)$/.exec(FROM_CLAUDE); let parent = ""; try { git(["fetch", "-q", "origin", `refs/heads/${branch}`]); parent = git(["rev-parse", "FETCH_HEAD"]); } catch { /* the first time */ }
  // The branch holds just this one file, with a commit for every day.
  const blob = git(["hash-object", "-w", DRAFT]), tree = git(["mktree"], `100644 blob ${blob}\t${name}\n`), commit = git(["commit-tree", tree, ...(parent ? ["-p", parent] : []), "-m", `AI news for ${today()}`]);
  git(["push", "-q", "origin", `${commit}:refs/heads/${branch}`]); console.log("Published. The site picks it up at its next run.");
}
// Claude's cloud reaches the web through a proxy, which Node only uses when it's told to before it starts.
if (process.env.HTTPS_PROXY && !process.env.NODE_USE_ENV_PROXY) process.exit(spawnSync(process.execPath, process.argv.slice(1), { stdio: "inherit", env: { ...process.env, NODE_USE_ENV_PROXY: "1" } }).status ?? 1);
const step = { articles, check, publish }[process.argv[2]]; if (!step) { console.error("Use articles, check or publish."); process.exitCode = 1; } else await Promise.resolve().then(step).catch((e) => { console.error(e.message); process.exitCode = 1; });
