// Connects the Discord bot to the site. Make an app on https://discord.com/developers/applications first, then run this and paste
// the token from its Bot page. The token goes to Discord and to the site's secrets on Cloudflare, and is saved nowhere else.
import { spawnSync } from "node:child_process";
import { readFileSync } from "node:fs";
import { AGENT, API, COMMANDS, PERMISSIONS } from "../site/src/bot.ts";

const site = new URL("../site/", import.meta.url), ENDPOINT = "https://0x11a.org/discord";
/** Asks without showing what is typed. */
function ask(question) {
  if (!process.stdin.isTTY) throw new Error("Run this in a terminal, so you can paste the token.");
  process.stdout.write(question); process.stdin.setRawMode(true); process.stdin.setEncoding("utf8"); process.stdin.resume();
  return new Promise((done, stop) => { let t = ""; process.stdin.on("data", function on(d) {
    for (const c of d.replace(/\x1b\[20[01]~/g, "")) { if (c === "\u0003") { process.stdin.setRawMode(false); process.exit(1); } if (c === "\r" || c === "\n") { process.stdin.off("data", on); process.stdin.setRawMode(false); process.stdin.pause(); process.stdout.write("\n"); return t.trim() ? done(t.trim()) : stop(new Error("No token was pasted.")); } if (c === "\b" || c === "\x7f") t = t.slice(0, -1); else t += c; }
  }); });
}
async function main() {
  const token = await ask("Paste the bot token (it stays hidden) and press Enter: ");
  const discord = async (method, path, body) => {
    const r = await fetch(API + path, { method, headers: { authorization: `Bot ${token}`, "user-agent": AGENT, ...(body && { "content-type": "application/json" }) }, body: body && JSON.stringify(body) }), t = await r.text();
    if (r.status === 401) throw new Error("Discord doesn't know this token. Press \"Reset Token\" on the Bot page and try again with the new one.");
    if (!r.ok) throw new Error(`Discord refused ${path}: ${r.status} ${t.slice(0, 400)}`); return JSON.parse(t);
  };
  const app = await discord("GET", "/applications/@me"), picture = `data:image/png;base64,${readFileSync(new URL("public/bot.png", site)).toString("base64")}`;
  console.log(`Found the app "${app.name}".`);
  await discord("PATCH", "/applications/@me", { icon: picture, description: "The biggest AI stories of the day in a channel of your server, every morning. Use /setup to pick the channel.\n\nhttps://0x11a.org/discord", tags: ["news", "ai"], install_params: { scopes: ["bot", "applications.commands"], permissions: PERMISSIONS } });
  await discord("PATCH", "/users/@me", { avatar: picture }).catch((e) => console.log(`The bot's picture wasn't changed: ${e.message}`));
  await discord("PUT", `/applications/${app.id}/commands`, COMMANDS); console.log("Its picture, text and commands are set.");
  // One command line without anything from outside in it; the secrets go in through stdin.
  const r = spawnSync("npx wrangler secret bulk", { cwd: site, shell: true, input: JSON.stringify({ DISCORD_TOKEN: token, DISCORD_KEY: app.verify_key, DISCORD_APP: app.id }), stdio: ["pipe", "inherit", "inherit"] }); if (r.status !== 0) throw new Error("Cloudflare didn't take the secrets. See the message above.");
  for (let i = 0; ; i++) { process.stdout.write(i ? "." : "Waiting until the site knows the bot"); await new Promise((f) => setTimeout(f, 8000)); try { await discord("PATCH", "/applications/@me", { interactions_endpoint_url: ENDPOINT }); break; } catch (e) { if (i >= 9) throw e; } }
  console.log("\nOne thing left: on the app's General Information page, set\n  Terms of Service URL  https://0x11a.org/terms\n  Privacy Policy URL    https://0x11a.org/privacy");
  console.log(`\nDone. Add the bot to a server with the button on ${ENDPOINT}`);
}
main().catch((e) => { console.error(`\n${e.message}`); process.exitCode = 1; });
