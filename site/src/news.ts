import { day as nice } from "./blog";
import { SOURCES, type Story } from "./gather";
import { NAME } from "./brand";
import { Html, html } from "./html";

export interface Edition { day: string; stories: Story[]; made_by: string; created: string }
interface Row extends Omit<Edition, "stories"> { stories: string }
const open = (r: Row): Edition => ({ ...r, stories: JSON.parse(r.stories) as Story[] });
export const editions = async (db: D1Database, most: number, before = "9999"): Promise<Edition[]> =>
  (await db.prepare("SELECT day, stories, made_by, created FROM news WHERE hidden = 0 AND day < ? ORDER BY day DESC LIMIT ?").bind(before, most).all<Row>()).results.map(open);
export async function edition(db: D1Database, day: string): Promise<Edition | null> {
  const r = await db.prepare("SELECT day, stories, made_by, created FROM news WHERE hidden = 0 AND day = ?").bind(day).first<Row>(); return r && open(r);
}

const stories = (e: Edition): Html => html`${!e.made_by && html`<p>The AI didn't manage to write today, so these are the sources' own headlines.</p>`}<ol class="news">${e.stories.map((s) => html`<li><h3><a href="${s.links[0].url}">${s.headline}</a></h3>${s.summary && html`<p>${s.summary}</p>`}<p class="facts">Read it at ${s.links.map((l, i) => html`${i > 0 && (i === s.links.length - 1 ? " or " : ", ")}<a href="${l.url}">${l.source}</a>`)}</p></li>`)}</ol>`;
const who = (e?: Edition) => (e?.made_by.startsWith("Claude") ? "Claude" : "an AI");
const how = (e?: Edition): Html => html`<section class="wrap split"><div><h2>How this is made</h2><p>${e?.made_by.startsWith("Claude") ? html`Claude, an AI by Anthropic, read` : "An AI read"} the news feeds of ${SOURCES.length} sources, picked the biggest stories and summed them up. The site drops stories with names or numbers that aren't in the articles. No person checks the text before it goes up, so it can be wrong: open the article before you rely on something.</p></div>
<div><h2>Where it comes from</h2><p>${SOURCES.map((s, i) => html`${i > 0 && ", "}<a href="https://${s.host}/">${s.name}</a>`)}. The articles belong to them.</p></div></section>`;

export const newsBody = (list: Edition[], bot: boolean): Html => html`<section class="wrap page-head"><h1>AI news</h1><p class="lead">The biggest AI stories of the day, new every morning. Picked and summed up by ${who(list[0])}, with links to the real articles. Also as an <a href="/news/feed.xml">RSS feed</a>${bot && html` and a <a href="/discord">Discord bot</a>`}.</p></section>
${list.length ? html`<section class="wrap"><h2><time datetime="${list[0].day}">${nice(list[0].day)}</time></h2>${stories(list[0])}</section>
${list.length > 1 && html`<section class="wrap"><h2>Earlier days</h2><ul class="days">${list.slice(1).map((e) => html`<li><a href="/news/${e.day}"><time datetime="${e.day}">${nice(e.day)}</time></a><p>${e.stories.slice(0, 3).map((s) => s.headline).join(". ")}.</p></li>`)}</ul></section>`}` : html`<section class="wrap"><p>The first news is on its way. Come back tomorrow morning.</p></section>`}
${how(list[0])}`;
export const dayBody = (e: Edition, older?: Edition): Html => html`<section class="wrap page-head"><p class="facts"><a href="/news">AI news</a></p><h1>AI news, <time datetime="${e.day}">${nice(e.day)}</time></h1></section>
<section class="wrap" aria-label="Stories">${stories(e)}${older && html`<p><a href="/news/${older.day}">Previous day of news: ${nice(older.day)}</a></p>`}</section>
${how(e)}`;
/** The short list on the front page. */
export const newsRow = (e: Edition): Html => html`<ol class="news few">${e.stories.slice(0, 3).map((s) => html`<li><h3><a href="${s.links[0].url}">${s.headline}</a></h3><p class="facts">${s.links[0].source}</p></li>`)}</ol>`;
export const newsFeed = (list: Edition[]): string => `<?xml version="1.0" encoding="utf-8"?>\n${html`<rss version="2.0"><channel><title>AI news from ${NAME}</title><link>https://0x11a.org/news</link><description>The biggest AI stories of the day, picked and summed up by an AI.</description><language>en</language>${list.map((e) => html`<item><title>AI news, ${nice(e.day)}: ${e.stories[0].headline}</title><link>https://0x11a.org/news/${e.day}</link><guid>https://0x11a.org/news/${e.day}</guid><pubDate>${new Date(e.created).toUTCString()}</pubDate><description>${html`<ul>${e.stories.map((s) => html`<li><a href="${s.links[0].url}">${s.headline}</a> (${s.links[0].source})${s.summary && html`<br>${s.summary}`}</li>`)}</ul>`.text}</description></item>`)}</channel></rss>`.text}`;
