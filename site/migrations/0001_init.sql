-- One row per mod. manifest is the package's mod.json, page is what the website shows about it.
CREATE TABLE mods (
  id TEXT PRIMARY KEY,
  manifest TEXT NOT NULL,
  page TEXT NOT NULL,
  sort INTEGER NOT NULL DEFAULT 0
);
-- Every file that can be downloaded. mod_id 'app' is the Windows app itself.
CREATE TABLE releases (
  mod_id TEXT NOT NULL,
  version TEXT NOT NULL,
  file TEXT NOT NULL,
  sha256 TEXT NOT NULL,
  size INTEGER NOT NULL,
  notes TEXT NOT NULL,
  released TEXT NOT NULL,
  seq INTEGER NOT NULL,
  downloads INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (mod_id, version)
);
CREATE INDEX releases_latest ON releases (mod_id, seq DESC);
