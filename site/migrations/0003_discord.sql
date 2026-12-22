-- The Discord servers that get the AI news, and where. last_day is the last day of news the server got.
CREATE TABLE discord (
  guild TEXT PRIMARY KEY,
  channel TEXT NOT NULL,
  role TEXT NOT NULL DEFAULT '',
  stories INTEGER NOT NULL DEFAULT 5,
  last_day TEXT NOT NULL,
  fails INTEGER NOT NULL DEFAULT 0
);
