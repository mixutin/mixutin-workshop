import { marked } from "marked";
import { NAME } from "./brand";
import { Html, html } from "./html";
import blackHole from "../posts/black-hole.md";
import fourPlayers from "../posts/four-players.md";
import learningUnreal from "../posts/learning-unreal.md";
import splitScreenShake from "../posts/split-screen-shake.md";

/** The posts, newest first. A new one is a file in posts/ and a line here; the name is its address. */
const FILES: Record<string, string> = { "learning-unreal": learningUnreal, "split-screen-shake": splitScreenShake, "four-players": fourPlayers, "black-hole": blackHole };

export interface Post { id: string; title: string; date: string; summary: string; image: string; alt: string; body: string }
function read(id: string, file: string): Post {
  const parts = /^---\r?\n([\s\S]*?)\r?\n---\r?\n([\s\S]*)$/.exec(file); if (!parts) throw new Error(`posts/${id}.md needs a header between two lines of ---`);
  const head = Object.fromEntries(parts[1].split(/\r?\n/).map((l) => [l.slice(0, l.indexOf(":")).trim(), l.slice(l.indexOf(":") + 1).trim()]));
  for (const k of ["title", "date", "summary", "image", "alt"]) if (!head[k]) throw new Error(`posts/${id}.md has no ${k}`);
  return { id, title: head.title, date: head.date, summary: head.summary, image: head.image, alt: head.alt, body: parts[2] };
}
export const POSTS: Post[] = Object.entries(FILES).map(([id, file]) => read(id, file));
export const day = (iso: string) => new Date(iso).toLocaleDateString("en-GB", { day: "numeric", month: "long", year: "numeric", timeZone: "UTC" });

/** Cards that lead to posts. h is the heading level that fits the page. */
export const postCards = (posts: Post[]): Html => html`<div class="posts">${posts.map((p) => html`<article class="post-card" data-tilt><img src="${p.image}" alt="" width="1024" height="640" loading="lazy"><div><p class="facts"><time datetime="${p.date}">${day(p.date)}</time></p><h3><a href="/blog/${p.id}">${p.title}</a></h3><p>${p.summary}</p></div></article>`)}</div>`;
export const blogBody = (): Html => html`<section class="wrap page-head"><h1>Blog</h1><p class="lead">How the things we make work, and what went wrong on the way. Also as an <a href="/blog/feed.xml">RSS feed</a>.</p></section>
<section class="wrap" aria-label="Posts">${postCards(POSTS)}</section>`;
export function postBody(p: Post): Html {
  const next = POSTS.filter((x) => x.id !== p.id).slice(0, 2);
  return html`<article class="wrap post"><header><p class="facts"><a href="/blog">Blog</a>, <time datetime="${p.date}">${day(p.date)}</time>, by Mixutin</p><h1>${p.title}</h1><p class="lead">${p.summary}</p></header>
<img class="post-image" src="${p.image}" alt="${p.alt}" width="1024" height="640">
<div class="prose">${new Html(marked.parse(p.body, { async: false }))}</div></article>
${next.length > 0 && html`<section class="wrap"><h2>More posts</h2>${postCards(next)}</section>`}`;
}
export const feed = (): string => `<?xml version="1.0" encoding="utf-8"?>\n${html`<rss version="2.0"><channel><title>${NAME}</title><link>https://0x11a.org/blog</link><description>How the things we make work.</description><language>en</language>${POSTS.map((p) => html`<item><title>${p.title}</title><link>https://0x11a.org/blog/${p.id}</link><guid>https://0x11a.org/blog/${p.id}</guid><pubDate>${new Date(p.date).toUTCString()}</pubDate><description>${p.summary}</description></item>`)}</channel></rss>`.text}`;
