// Shared by the site and tools/forum.mjs, so this file imports nothing. ?1 is the thread.
export const KINDS: Record<string, { label: string; add: string; done: string }> = {
  bug: { label: "Bug report", add: "Report a bug", done: "Fixed" },
  help: { label: "Help", add: "Ask for help", done: "Answered" },
  talk: { label: "Talk", add: "Start a topic", done: "Done" },
};
/** Works out a thread's replies, last activity and whether it is listed. Run it after anything that adds, hides or shows a post.
 * A topic goes on without its first post only if the author deleted that post, and then its key starts with gone: */
export const RECOUNT = `UPDATE forum_threads SET
  replies = (SELECT count(*) FROM forum_posts WHERE thread = ?1 AND first = 0 AND hidden = 0),
  active = COALESCE((SELECT max(created) FROM forum_posts WHERE thread = ?1 AND hidden = 0), active),
  title = CASE WHEN EXISTS (SELECT 1 FROM forum_posts WHERE thread = ?1 AND first = 1 AND text = '') THEN 'Deleted topic' ELSE title END,
  version = CASE WHEN EXISTS (SELECT 1 FROM forum_posts WHERE thread = ?1 AND first = 1 AND text = '') THEN '' ELSE version END,
  hidden = CASE WHEN EXISTS (SELECT 1 FROM forum_posts WHERE thread = ?1 AND first = 1 AND hidden = 1) OR (key NOT LIKE 'gone:%' AND NOT EXISTS (SELECT 1 FROM forum_posts WHERE thread = ?1 AND first = 1)) OR NOT EXISTS (SELECT 1 FROM forum_posts WHERE thread = ?1 AND hidden = 0) THEN 1 ELSE 0 END
  WHERE id = ?1`;
/** What the daily tidy runs, in order. It forgets who sent what, and clears out what was taken down or deleted a month ago. Posts hidden by reports have no removed date, so they wait for a decision. */
export const tidying = (now: Date): [string, ...string[]][] => {
  const day = now.toISOString().slice(0, 10), month = new Date(now.getTime() - 30 * 864e5).toISOString();
  return [
    ["UPDATE forum_posts SET who = NULL WHERE who IS NOT NULL AND created < ?", day], ["UPDATE forum_reports SET who = NULL WHERE who IS NOT NULL AND created < ?", day], ["DELETE FROM forum_state WHERE key LIKE 'salt:%' AND key < ?", `salt:${day}`],
    ["DELETE FROM forum_posts WHERE hidden != 0 AND removed < ?", month], ["DELETE FROM forum_reports WHERE post NOT IN (SELECT id FROM forum_posts) OR (created < ? AND post NOT IN (SELECT id FROM forum_posts WHERE hidden = 1))", month],
    // The replies of a topic whose first post was taken down go with it, unless one of them is still waiting for a decision.
    ["DELETE FROM forum_posts WHERE thread IN (SELECT id FROM forum_threads WHERE hidden = 1) AND thread NOT IN (SELECT thread FROM forum_posts WHERE first = 1) AND thread NOT IN (SELECT thread FROM forum_posts WHERE hidden != 0 AND (removed IS NULL OR removed >= ?))", month],
    ["DELETE FROM forum_threads WHERE id NOT IN (SELECT thread FROM forum_posts)"],
  ];
};
