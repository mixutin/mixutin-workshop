// Copies the mirrored programs from their official pages to the site: node tools/mirror.mjs [--local]
// A file that isn't exactly the one named in site/src/mirror-files.ts is never uploaded.
import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { mkdirSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { MIRROR } from "../site/src/mirror-files.ts";

const root = join(dirname(fileURLToPath(import.meta.url)), ".."), site = join(root, "site"), dist = join(root, "dist", "mirror"), where = process.argv.includes("--local") ? "--local" : "--remote";
mkdirSync(dist, { recursive: true });
const files = await Promise.all(MIRROR.map(async (f) => {
  const r = await fetch(f.from); if (!r.ok) throw new Error(`${f.from} answered ${r.status}`);
  const bytes = Buffer.from(await r.arrayBuffer()), sha = createHash("sha256").update(bytes).digest("hex");
  if (sha !== f.sha256 || bytes.length !== f.size) throw new Error(`${f.name} isn't the expected file: ${bytes.length} bytes, ${sha}`);
  return { ...f, bytes };
}));
for (const f of files) {
  writeFileSync(join(dist, f.name), f.bytes);
  execFileSync(process.execPath, [join(site, "node_modules/wrangler/bin/wrangler.js"), "r2", "object", "put", `mixutin-workshop/mirror/${f.name}`, where, "--file", join(dist, f.name)], { cwd: site, stdio: ["ignore", "ignore", "inherit"] });
  console.log(`${f.name} (${f.size} bytes) ${where}`);
}
