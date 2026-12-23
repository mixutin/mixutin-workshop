-- The forum. A bug report, a question and a chat are all threads; kind says which.
-- hidden is worked out from the posts, see RECOUNT in src/forum-sql.ts. key ties a new thread to its first post.
CREATE TABLE forum_threads (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  key TEXT NOT NULL UNIQUE,
  kind TEXT NOT NULL,
  about TEXT NOT NULL DEFAULT '',
  version TEXT NOT NULL DEFAULT '',
  title TEXT NOT NULL,
  status TEXT NOT NULL DEFAULT 'open',
  created TEXT NOT NULL,
  active TEXT NOT NULL,
  replies INTEGER NOT NULL DEFAULT 0,
  hidden INTEGER NOT NULL DEFAULT 0
);
CREATE INDEX forum_threads_active ON forum_threads (hidden, active DESC);

-- hidden: 0 shown, 1 taken down (by Mixutin or by reports), 2 deleted by its author, with the text erased.
-- who is a code made from the sender's IP address and a random value that is thrown away after a day. It is erased then too.
-- secret is the hash of the link that lets the author delete the post.
CREATE TABLE forum_posts (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  thread INTEGER NOT NULL,
  first INTEGER NOT NULL DEFAULT 0,
  owner INTEGER NOT NULL DEFAULT 0,
  name TEXT NOT NULL,
  text TEXT NOT NULL,
  created TEXT NOT NULL,
  hidden INTEGER NOT NULL DEFAULT 0,
  removed TEXT,
  kept INTEGER NOT NULL DEFAULT 0,
  who TEXT,
  secret TEXT NOT NULL DEFAULT ''
);
CREATE INDEX forum_posts_thread ON forum_posts (thread, id);
CREATE INDEX forum_posts_created ON forum_posts (created);
CREATE INDEX forum_posts_who ON forum_posts (who);
CREATE INDEX forum_posts_secret ON forum_posts (secret);

CREATE TABLE forum_reports (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  post INTEGER NOT NULL,
  who TEXT,
  reason TEXT NOT NULL DEFAULT '',
  created TEXT NOT NULL,
  UNIQUE (post, who)
);
CREATE INDEX forum_reports_who ON forum_reports (who);

-- The random value of each day, and whether people can post: mode is open or closed.
CREATE TABLE forum_state (
  key TEXT PRIMARY KEY,
  value TEXT NOT NULL
);
