-- One row per day of AI news. stories is a JSON list: headline, summary and links to the articles.
-- Set hidden to 1 to take a day off the site; the daily job won't write it again.
CREATE TABLE news (
  day TEXT PRIMARY KEY,
  stories TEXT NOT NULL,
  made_by TEXT NOT NULL,
  created TEXT NOT NULL,
  hidden INTEGER NOT NULL DEFAULT 0
);

-- What the AI may have used each day (UTC), so the job can stop long before anything costs money.
CREATE TABLE ai_use (
  day TEXT PRIMARY KEY,
  neurons INTEGER NOT NULL
);
