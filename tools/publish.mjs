// Publishes a mod, the app or Pulsar to the site: node tools/publish.mjs <mod id | app | pulsar> [--local]
// Uses your own wrangler sign-in. The site itself has no way to upload anything.
import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { crc32, deflateRawSync } from "node:zlib";
import { real } from "./check.mjs";

const root = join(dirname(fileURLToPath(import.meta.url)), ".."), site = join(root, "site"), dist = join(root, "dist");
const args = process.argv.slice(2), where = args.includes("--local") ? "--local" : "--remote", id = args.find((a) => !a.startsWith("--"));
if (!id || !/^[a-z0-9][a-z0-9-]{0,63}$/.test(id)) throw new Error("Usage: node tools/publish.mjs <mod id | app | pulsar> [--local]");
const json = (f) => JSON.parse(readFileSync(f, "utf8")), quote = (s) => `'${String(s).replaceAll("'", "''")}'`;
const wrangler = (...a) => execFileSync(process.execPath, [join(site, "node_modules/wrangler/bin/wrangler.js"), ...a], { cwd: site, encoding: "utf8", stdio: ["ignore", "pipe", "inherit"] });

/** Same input, same bytes: no dates, files in the given order. */
export function zip(files) {
  const parts = [], index = []; let at = 0;
  for (const { name, data } of files) {
    const n = Buffer.from(name), packed = deflateRawSync(data, { level: 9 }), h = Buffer.alloc(30), c = Buffer.alloc(46);
    h.writeUInt32LE(0x04034b50, 0); h.writeUInt16LE(20, 4); h.writeUInt16LE(0x800, 6); h.writeUInt16LE(8, 8); h.writeUInt16LE(0x21, 12);
    h.writeUInt32LE(crc32(data), 14); h.writeUInt32LE(packed.length, 18); h.writeUInt32LE(data.length, 22); h.writeUInt16LE(n.length, 26);
    c.writeUInt32LE(0x02014b50, 0); c.writeUInt16LE(20, 4); h.copy(c, 6, 4, 28); c.writeUInt32LE(at, 42);
    parts.push(h, n, packed); index.push(c, n); at += 30 + n.length + packed.length;
  }
  const dir = Buffer.concat(index), end = Buffer.alloc(22);
  end.writeUInt32LE(0x06054b50, 0); end.writeUInt16LE(files.length, 8); end.writeUInt16LE(files.length, 10); end.writeUInt32LE(dir.length, 12); end.writeUInt32LE(at, 16);
  return Buffer.concat([...parts, dir, end]);
}

let version, notes, bytes, name, sql = "";
if (id === "app") {
  ({ version, notes } = json(join(root, "app/release.json"))); bytes = real("MixutinWorkshop.exe", readFileSync(join(root, "app/build/MixutinWorkshop.exe"))); name = `app/MixutinWorkshop-${version}.exe`;
  const built = execFileSync("powershell", ["-NoProfile", "-Command", `(Get-Item -LiteralPath '${join(root, "app/build/MixutinWorkshop.exe").replaceAll("'", "''")}').VersionInfo.FileVersion`], { encoding: "utf8" }).trim();
  if (built !== `${version}.0`) throw new Error(`The built app is ${built}, but release.json says ${version}. Run app/build.ps1 first.`);
} else if (id === "pulsar") { // lives in its own repository, next to this one
  const dir = join(root, "..", "emulator-manager"), exe = join(dir, "build/Pulsar.exe");
  ({ version, notes } = json(join(dir, "release.json"))); bytes = real("Pulsar.exe", readFileSync(exe)); name = `pulsar/Pulsar-${version}.exe`;
  const built = execFileSync("powershell", ["-NoProfile", "-Command", `(Get-Item -LiteralPath '${exe.replaceAll("'", "''")}').VersionInfo.FileVersion`], { encoding: "utf8" }).trim();
  if (built !== `${version}.0` && built !== version) throw new Error(`The built Pulsar is ${built}, but release.json says ${version}. Build it first.`);
} else {
  const dir = join(root, "mods", id), manifest = json(join(dir, "mod.json")), page = json(join(dir, "page.json"));
  if (manifest.id !== id) throw new Error(`mod.json says the id is ${manifest.id}`);
  if (manifest.format === 1 && (manifest.game.copy || manifest.pack || manifest.made || manifest.saves)) throw new Error("copy, pack, made and saves need format 2 in mod.json");
  const marks = new Map(manifest.files.map((f) => [f.path, f.marker]));
  const file = (p) => { for (const d of ["build", "."]) { let b; try { b = readFileSync(join(dir, d, p)); } catch { continue; } return real(p, b, marks.get(p.replace(/^variants\/[^/]+\//, ""))); } throw new Error(`${p} is missing. Build the mod first.`); };
  const more = manifest.variants ? manifest.variants.options.filter((o) => o.id !== manifest.variants.default).flatMap((o) => manifest.files.filter((f) => !f.keep).map((f) => `variants/${o.id}/${f.path}`)) : []; // the default one is in files/, where app 1.0 looks
  ({ version } = manifest); notes = page.notes; name = `mods/${id}/${id}-${version}.zip`;
  const text = (p) => ({ name: `${p.replace(/\.md$/, "")}.txt`, data: readFileSync(join(dir, p)) });
  bytes = page.manual ? zip([...manifest.files.map((f) => ({ name: f.path, data: file(f.path) })), text("README.md"), text("LICENSE")]) : zip([{ name: "mod.json", data: Buffer.from(JSON.stringify(manifest)) }, ...manifest.files.map((f) => ({ name: `files/${f.path}`, data: file(f.path) })), ...more.map((p) => ({ name: p, data: file(p) })), ...(manifest.format > 1 ? [text("README.md"), text("LICENSE")] : [])]);
  sql = `INSERT INTO mods (id, manifest, page) VALUES (${quote(id)}, ${quote(JSON.stringify(manifest))}, ${quote(JSON.stringify(page))}) ON CONFLICT (id) DO UPDATE SET manifest = excluded.manifest, page = excluded.page;\n`;
}
if (!/^\d{1,3}\.\d{1,3}\.\d{1,3}$/.test(version)) throw new Error("The version must look like 1.2.3");
const sha = createHash("sha256").update(bytes).digest("hex"), seq = version.split(".").reduce((a, n) => a * 1000 + Number(n), 0), path = join(dist, name);
const have = JSON.parse(wrangler("d1", "execute", "DB", where, "--json", "--command", `SELECT version, sha256, seq FROM releases WHERE mod_id = ${quote(id)}`))[0].results, old = have.find((r) => r.version === version), newest = have.sort((a, b) => b.seq - a.seq)[0];
if (newest && newest.seq > seq) throw new Error(`${id} ${newest.version} is already out, so ${version} would be a step back.`);
if (old && old.sha256 !== sha) throw new Error(`${id} ${version} is already published with different contents. Raise the version number.`);
mkdirSync(dirname(path), { recursive: true }); writeFileSync(path, bytes);
sql += `INSERT INTO releases (mod_id, version, file, sha256, size, notes, released, seq) VALUES (${[id, version, name, sha].map(quote)}, ${bytes.length}, ${quote(notes)}, ${quote(new Date().toISOString())}, ${seq}) ON CONFLICT (mod_id, version) DO UPDATE SET notes = excluded.notes;`;
writeFileSync(join(dist, "publish.sql"), sql);
wrangler("r2", "object", "put", `mixutin-workshop/${name}`, where, "--file", path);
wrangler("d1", "execute", "DB", where, "--yes", "--file", join(dist, "publish.sql"));
console.log(`Published ${id} ${version} (${bytes.length} bytes, ${sha}) ${where}`);
