export interface Manifest {
  id: string; name: string; version: string; author: string; summary: string;
  game: { name: string; steamAppId: number; exe: string };
  [key: string]: unknown;
}
export interface Page {
  headline: string; intro: string; cover?: string; shots: { src: string; alt: string }[];
  manual?: boolean; features: { title: string; text: string }[]; limits: string[]; source: string;
}
export interface Release { version: string; sha256: string; size: number; notes: string; released: string; file: string }
export interface Mod { manifest: Manifest; page: Page; release: Release; downloads: number }

interface Row extends Release { manifest: string; page: string; total: number }
const LATEST = `SELECT m.manifest, m.page, r.version, r.file, r.sha256, r.size, r.notes, r.released,
  (SELECT SUM(downloads) FROM releases WHERE mod_id = m.id) AS total
  FROM mods m JOIN releases r ON r.mod_id = m.id
  WHERE r.seq = (SELECT MAX(seq) FROM releases WHERE mod_id = m.id)`;

const toMod = (r: Row): Mod => ({
  manifest: JSON.parse(r.manifest) as Manifest, page: JSON.parse(r.page) as Page, downloads: r.total,
  release: { version: r.version, sha256: r.sha256, size: r.size, notes: r.notes, released: r.released, file: r.file },
});
export async function allMods(db: D1Database): Promise<Mod[]> {
  return (await db.prepare(`${LATEST} ORDER BY m.sort, (SELECT MIN(released) FROM releases WHERE mod_id = m.id) DESC, m.id`).all<Row>()).results.map(toMod);
}
export async function oneMod(db: D1Database, id: string): Promise<Mod | null> {
  const r = await db.prepare(`${LATEST} AND m.id = ?`).bind(id).first<Row>();
  return r && toMod(r);
}
/** The picture on a mod's card: its own cover, or the game's art from Steam. */
export const cover = (m: Mod) => m.page.cover ?? `/shots/steam-${m.manifest.game.steamAppId}-wide.jpg`;
export const history = async (db: D1Database, id: string) =>
  (await db.prepare("SELECT version, notes, released FROM releases WHERE mod_id = ? ORDER BY seq DESC LIMIT 20").bind(id).all<Release>()).results;
export const latest = (db: D1Database, id: string) =>
  db.prepare("SELECT version, file, sha256, size, notes, released FROM releases WHERE mod_id = ? ORDER BY seq DESC LIMIT 1").bind(id).first<Release>();
export const release = (db: D1Database, id: string, version: string) =>
  db.prepare("SELECT version, file, sha256, size, notes, released FROM releases WHERE mod_id = ? AND version = ?").bind(id, version).first<Release>();
export const countDownload = (db: D1Database, id: string, version: string) =>
  db.prepare("UPDATE releases SET downloads = downloads + 1 WHERE mod_id = ? AND version = ?").bind(id, version).run();
