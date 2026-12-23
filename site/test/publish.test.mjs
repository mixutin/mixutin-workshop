// What publish.mjs refuses to put on the site. Needs no running site.
import assert from "node:assert/strict";
import { test } from "node:test";
import { readFileSync, readdirSync } from "node:fs";
import { real } from "../../tools/check.mjs";
const pe = (size, text = "") => { const b = Buffer.alloc(size); b.write("MZ"); b.writeUInt32LE(128, 60); b.write("PE\0\0", 128, "latin1"); b.write(text, 300); return b; };

test("stand-ins and broken builds can't be published", () => {
  assert.throws(() => real("Crimson.dll", Buffer.from("dmc3coop\n"), "dmc3coop"), /only 9 bytes/);
  assert.throws(() => real("Crimson.dll", Buffer.alloc(200000, "x")), /isn't a Windows program/);
  assert.throws(() => real("Crimson.dll", pe(200000), "dmc3coop"), /doesn't have "dmc3coop"/);
  assert.throws(() => real("mod.ini", Buffer.alloc(0)), /empty/);
  assert.equal(real("Crimson.dll", pe(200000, "dmc3coop"), "dmc3coop").length, 200000); assert.ok(real("play.cmd", Buffer.from("rem mine"), "mine"));
});

test("Easier Barotrauma's files say the version that goes out", () => {
  const dir = new URL("../../mods/barotrauma-easy/", import.meta.url), { version } = JSON.parse(readFileSync(new URL("mod.json", dir), "utf8")), presets = readdirSync(new URL("presets/", dir)); assert.equal(presets.length, 3);
  for (const p of presets) { const at = new URL(`presets/${p}/Easier%20Barotrauma/`, dir), files = readdirSync(at); assert.equal(files.length, 5); for (const f of files) assert.match(readFileSync(new URL(f, at), "utf8"), new RegExp(`<!-- Easier Barotrauma ${version.replaceAll(".", "\\.")} by`), `${p}/${f}`); assert.ok(readFileSync(new URL("filelist.xml", at), "utf8").includes(`modversion="${version}"`), p); }
});
