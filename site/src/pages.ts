import { aboutBody } from "./about";
import { NAME } from "./brand";
import { cover } from "./data";
import type { Mod, Release } from "./data";
import { Html, html } from "./html";
import { dauntlessBody } from "./dauntless";
import { discordBody } from "./discord";
import { LEGAL, legalBody } from "./legal";
import { LOGO } from "./logo";
import { POSTS, blogBody, by, day, memberBlogBody, postBody, postCards, type Post } from "./blog";
import type { Member } from "./members";
import { ds4Body } from "./mirror";
import { dayBody, newsBody, newsRow, type Edition } from "./news";
import { PROJECTS, PULSAR, REPO, type Project } from "./projects";
import { skillsBody, skillsRow } from "./skills";

const size = (n: number) => (n < 1e6 ? `${Math.max(1, Math.round(n / 1e3))} KB` : `${(n / 1e6).toFixed(1)} MB`);
const date = (iso: string) => new Date(iso).toLocaleDateString("en-GB", { day: "numeric", month: "long", year: "numeric", timeZone: "UTC" });
const times = (n: number) => (n === 1 ? "1 download" : `${n.toLocaleString("en-US")} downloads`);

const NAV = ["Mods", "Projects", "Skills", "Blog", "News", "Forum", "App", "About"];
/** The name is added to every title that doesn't have it yet. */
export function layout(heading: string, description: string, body: Html, image = "/shots/hole.webp", name = ""): Html {
  const title = heading.includes(NAME) ? heading : `${heading}: ${NAME}`;
  return html`<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${title}</title>
<meta name="description" content="${description}">
<meta property="og:site_name" content="${NAME}">
<meta property="og:title" content="${title}">
<meta property="og:description" content="${description}">
<meta property="og:image" content="https://0x11a.org${image}">
<meta name="theme-color" content="#05060f">
<meta name="color-scheme" content="dark">
<link rel="icon" href="/icon.svg" type="image/svg+xml">
<link rel="preload" href="/fonts/rubik.woff2" as="font" type="font/woff2" crossorigin>
<link rel="alternate" type="application/rss+xml" title="${NAME}" href="/blog/feed.xml">
<link rel="alternate" type="application/rss+xml" title="AI news from ${NAME}" href="/news/feed.xml">
<link rel="stylesheet" href="/style.css">
<script src="/space.js" type="module"></script>
</head>
<body data-page="${name}">
<canvas id="space" aria-hidden="true"></canvas>
<a class="skip" href="#main">Skip to content</a>
<header class="top">
<a class="brand" href="/">${LOGO}${NAME}</a>
<nav aria-label="Main">${NAV.map((n) => html`<a href="/${n.toLowerCase()}"${n.toLowerCase() === name && new Html(' aria-current="page"')}>${n}</a>`)}<a href="${REPO}">GitHub</a></nav>
</header>
<main id="main">${body}</main>
<footer class="foot"><p>Made by <a href="/about">${NAME}</a>, an indie studio. The code of this site, the app and our mods is <a href="${REPO}">on GitHub</a>.</p>
<p>These are unofficial fan projects. They aren't made or endorsed by the games' owners, and you need your own copy of each game.</p>
<p>Something broken or unclear? <a href="/forum/new?kind=bug">Report a bug</a> or <a href="/forum/new?kind=help">ask for help</a>. No login needed.</p>
<p><a href="/about">About us</a>, <a href="/privacy">privacy policy</a> and <a href="/terms">terms of service</a></p>
<button id="motion" type="button" hidden>Pause motion</button></footer>
</body>
</html>`;
}

export const dauntlessPage = (): Html => layout("Dauntless Revived", "How Dauntless 1.4.4 came back after its servers shut down, with videos and numbers.", dauntlessBody(), "/shots/dauntless-revived.webp", "projects");

const modCards = (mods: Mod[]): Html => html`${mods.length ? mods.map((m) => html`<article class="mod" data-tilt>
<a class="mod-shot" href="/mods/${m.manifest.id}" tabindex="-1" aria-hidden="true"><img src="${cover(m)}" alt="" width="616" height="353" loading="lazy"></a>
<div><p class="game">${m.manifest.game.name}</p>
<h3><a href="/mods/${m.manifest.id}">${m.manifest.name}</a></h3>
<p>${m.manifest.summary}</p>
<p class="facts">Version ${m.release.version}, ${times(m.downloads)}</p>
<p class="actions"><a class="button" href="/mods/${m.manifest.id}">View mod</a></p></div>
</article>`) : html`<p>No mods are published yet.</p>`}`;
const projectCards = (projects: Project[]): Html => html`<div class="work">${projects.map((p) => html`<article data-tilt${p.image && new Html(' class="wide"')}>${p.image && html`<img src="${p.image.src}" alt="${p.image.alt}" width="${p.image.width}" height="${p.image.height}" loading="lazy">`}<p class="game">${p.kind}</p><h3>${p.name}</h3><p>${p.text}</p><p class="made">${p.made}</p><p class="links"><a href="${p.link}">${p.linkText}</a>${p.code && html`<a href="${p.code}">Source code</a>`}</p></article>`)}</div>`;

export function homePage(mods: Mod[], news?: Edition): Html {
  return layout(`${NAME}: game mods, games and apps`, "An AI accelerated indie studio making games, mods and open source apps.", html`
<section class="hero">
<div class="hero-text">
<h1>${"We build all kinds of stuff.".split(" ").map((w, i) => html`<span class="word w${i}">${w}</span> `)}</h1>
<p>${NAME} is an AI accelerated indie studio, built with friends. We make games, mod them, bring dead ones back, and build open source apps.</p>
<p class="actions"><a class="button" href="/mods">See the mods</a><a class="button quiet" href="/projects">See our projects</a></p></div>
</section>
<section id="skills" class="wrap"><div class="row"><h2>What we work with</h2><a href="/skills">See all skills</a></div>${skillsRow()}</section>
<section id="mods" class="wrap"><div class="row"><h2>Newest mod</h2><a href="/mods">See all mods</a></div>${modCards(mods.slice(0, 1))}</section>
<section id="work" class="wrap"><div class="row"><h2>Biggest project</h2><a href="/projects">See all projects</a></div>${projectCards(PROJECTS.slice(0, 1))}</section>
<section class="wrap"><div class="row"><h2>From the blog</h2><a href="/blog">See all posts</a></div>${postCards(POSTS.slice(0, 2))}</section>
<section class="wrap"><div class="row"><h2>Who we are</h2><a href="/about">More about us</a></div><p>A small studio run by <a href="/members/michael">Michael</a>, with friends helping out. Most of what we make is free, with the code on GitHub, so you can see how it works or help out.</p></section>
${news && html`<section class="wrap"><div class="row"><h2>AI news, <time datetime="${news.day}">${day(news.day)}</time></h2><a href="/news">See all AI news</a></div>${newsRow(news)}</section>`}`, undefined, "home");
}
export const modsPage = (mods: Mod[]): Html => layout("Mods", "Every game mod we've made, free and open source.", html`
<section class="wrap page-head"><h1>Mods</h1><p class="lead">Free, open source, and easy to remove again. The <a href="/app">app</a> installs most of them for you.</p></section>
<section class="wrap" aria-label="All mods">${modCards(mods)}</section>`, undefined, "mods");
export const projectsPage = (): Html => layout("Projects", "Revived games, websites and apps we've made.", html`
<section class="wrap page-head"><h1>Projects</h1><p class="lead">Everything that isn't a mod: a game brought back to life, websites and apps.</p></section>
<section class="wrap" aria-label="All projects">${projectCards(PROJECTS)}</section>
<section class="wrap"><h2>Mirrors</h2><p>Useful programs by other people that we keep a copy of: <a href="/ds4windows">DS4Windows</a>, for playing with a PlayStation or Switch controller on a PC.</p></section>`, undefined, "projects");
export const ds4Page = (): Html => layout("DS4Windows 3.9.9 download mirror", "An unchanged copy of DS4Windows 3.9.9, for using PlayStation and Switch controllers on a PC, with its source code.", ds4Body(), undefined, "projects");
export const skillsPage = (): Html => layout("Skills", "What we build with: Unity, Roblox Studio, full stack web, Cloudflare, desktop apps, cyber security and more.", skillsBody(), undefined, "skills");
export const blogPage = (): Html => layout("Blog", "How the things we make work, and what went wrong on the way.", blogBody(), undefined, "blog");
export const aboutPage = (): Html => layout(`About ${NAME}`, "An AI accelerated indie studio making games, mods and open source apps.", aboutBody(), undefined, "about");
export const memberPage = (m: Member, mods: Mod[]): Html => {
  const theirs = mods.filter((x) => x.manifest.author === m.handle), work = PROJECTS.filter((p) => p.by.includes(m.id)), posts = by(m);
  return layout(`${m.name}, ${m.role.toLowerCase()}`, m.intro, html`
<section class="wrap page-head"><p class="facts"><a href="/about#members">Members</a></p><h1>I'm ${m.name}</h1><p class="lead">${m.intro}</p>
<p class="actions"><a class="button" href="/members/${m.id}/blog">Read my blog</a><a class="button quiet" href="${m.github}">${m.handle} on GitHub</a></p></section>
<section class="wrap prose">${m.about.map((p) => html`<p>${p}</p>`)}</section>
${work.length > 0 && html`<section class="wrap"><h2>Projects</h2>${projectCards(work)}</section>`}
${theirs.length > 0 && html`<section class="wrap"><h2>Mods</h2>${modCards(theirs)}</section>`}
<section class="wrap"><h2>What I work with</h2>${skillsRow(m.skills)}</section>
${posts.length > 0 && html`<section class="wrap"><div class="row"><h2>From my blog</h2><a href="/members/${m.id}/blog">See all posts</a></div>${postCards(posts.slice(0, 2))}</section>`}`, undefined, "about");
};
export const memberBlogPage = (m: Member): Html => layout(`${m.name}'s blog`, m.blog, memberBlogBody(m), undefined, "blog");
export const legalPage = (path: string): Html => layout(`${LEGAL[path].title}`, LEGAL[path].summary, legalBody(LEGAL[path]));
export const discordPage = (app?: string): Html => layout("Horizon for Discord: AI news every morning", "A free Discord bot that posts the biggest AI stories of the day in your server, every morning.", discordBody(app), "/bot.png", "news");
export const newsPage = (list: Edition[], bot: boolean): Html => layout("AI news", "The biggest AI stories of the day, new every morning, with links to the real articles.", newsBody(list, bot), undefined, "news");
export const newsDayPage = (e: Edition, older?: Edition): Html => layout(`AI news, ${day(e.day)}`, `${e.stories[0].headline}, and more AI news from ${day(e.day)}.`, dayBody(e, older), undefined, "news");
export const postPage = (p: Post): Html => layout(`${p.title}`, p.summary, postBody(p), p.image, "blog");

export function modPage(m: Mod, versions: Release[]): Html {
  const { manifest: a, page: p, release: r } = m;
  return layout(`${a.name} for ${a.game.name}`, a.summary, html`
<section class="wrap mod-head">
<div><p class="game">${a.game.name}</p><h1>${a.name}</h1><p class="lead">${p.intro}</p>
<p class="actions">${p.manual ? html`<a class="button" href="/download/${a.id}/${r.version}">Download zip</a><a class="button quiet" href="${p.source}#readme">How to install</a>` : html`<a class="button" href="mixutinworkshop://install/${a.id}">Install with the app</a><a class="button quiet" href="/download/${a.id}/${r.version}">Download zip</a>`}</p>
${!p.manual && a.format !== 1 && html`<p><strong>Already have the app?</strong> Update it to version 1.1.0 or newer first. An older one says this mod isn't on the site any more. Open the app and press "Update app", or <a href="/app">get the newest one</a>.</p>`}
<p class="facts">Version ${r.version}, ${size(r.size)}, ${times(m.downloads)}. ${p.manual ? "You install this one by hand." : html`The install button needs the <a href="/app">${NAME} app</a>.`}</p></div>
${p.shots[0] ? html`<img src="${p.shots[0].src}" alt="${p.shots[0].alt}" width="1024" height="768">` : html`<img src="${cover(m)}" alt="" width="616" height="353">`}
</section>
<section class="wrap"><h2>${p.headline}</h2><dl class="features">${p.features.map((f) => html`<div><dt>${f.title}</dt><dd>${f.text}</dd></div>`)}</dl></section>
${p.shots.length > 1 && html`<section class="wrap shots">${p.shots.slice(1).map((s) => html`<figure><img src="${s.src}" alt="${s.alt}" width="1024" height="768" loading="lazy"><figcaption>${s.alt}</figcaption></figure>`)}</section>`}
<section class="wrap split"><div><h2>Good to know</h2><ul>${p.limits.map((l) => html`<li>${l}</li>`)}</ul>
<h3>Something not working?</h3><p><a href="/forum/new?kind=bug&amp;about=${a.id}">Report a bug</a>, <a href="/forum/new?kind=help&amp;about=${a.id}">ask for help</a>, or see <a href="/forum?about=${a.id}">what others have posted</a>.</p></div>
<div><h2>Versions</h2>${versions.map((v) => html`<h3>${v.version}</h3><p class="facts">${date(v.released)}</p><p>${v.notes}</p>`)}
<p><a href="${REPO}/blob/main/mods/${a.id}/CHANGELOG.md">Full changelog</a></p><p><a href="${p.source}">Read the source code</a></p></div></section>`, p.shots[0]?.src ?? cover(m), "mods");
}

export function appPage(app: Release | null): Html {
  return layout(`The ${NAME} app`, "A small Windows app that installs, updates and removes our game mods.", html`
<section class="wrap mod-head">
<div><h1>One app for all our mods</h1><p class="lead">Pick a mod, press Install, press Play. The app finds your game, sets the mod up and tells you when there's a new version.</p>
<p class="actions">${app ? html`<a class="button" href="/download/app/${app.version}">Download for Windows</a>` : html`The app isn't out yet.`}</p>
${app && html`<p class="facts">Version ${app.version}, ${size(app.size)}, for Windows 10 and 11. No installer.</p>`}</div>
<img src="/shots/app.webp" alt="The app's home page, with a black hole behind it, a Play button and the 4-player mod for LEGO Star Wars switched on." width="1240" height="800">
</section>
<section class="wrap"><h2>What it does</h2><dl class="features">
<div><dt>A library of mods</dt><dd>Browse and search everything we've made, and see what you have, what's on and what has an update.</dd></div>
<div><dt>Finds your games</dt><dd>It looks through your Steam libraries. If a game is somewhere else, you point it to the folder.</dd></div>
<div><dt>Keeps your game safe</dt><dd>If a mod replaces a file, the original is kept and put back when you turn the mod off.</dd></div>
<div><dt>Settings without text files</dt><dd>After installing, the app asks what matters, such as names, colours and keys. You can change it all later.</dd></div>
<div><dt>Takes you through the hard ones</dt><dd>Some mods need an older copy of the game or files from another mod. The app shows each step and checks that it worked.</dd></div>
<div><dt>A live black hole</dt><dd>Your graphics card draws it, and it rests while you play. You can turn it and the animations off in the settings.</dd></div>
<div><dt>Checks every download</dt><dd>A file that doesn't match what we published is thrown away.</dd></div>
</dl></section>
<section class="wrap split"><div><h2>First start</h2><p>Windows may say it doesn't know the app, because it isn't signed with a paid certificate. Choose “More info”, then “Run anyway”. If you'd rather check first, the source is on <a href="${REPO}">GitHub</a>.</p><p>Give the app a folder of its own instead of leaving it in Downloads. To get rid of it, remove your mods in the app first, then delete the file and the folder %LOCALAPPDATA%\\MixutinWorkshop. Copies of your settings and progress are in that folder too, so move the ones you want to keep first.</p></div>
<div><h2>Privacy</h2><p>No account and no tracking. The app contacts 0x11a.org to get the mod list and downloads. If a mod needs files from another mod, it gets those from that mod's page on GitHub when you press Download. The site counts downloads per file, not who made them. Cloudflare hosts the site, so it handles your IP address to deliver the files. The <a href="/privacy">privacy policy</a> has the rest.</p>
${app && html`<h3>New in version ${app.version}</h3><p>${app.notes}</p><p><a href="${REPO}/blob/main/app/CHANGELOG.md">Full changelog</a></p><h3>File check (SHA-256)</h3><p class="hash">${app.sha256}</p>`}</div></section>`, "/shots/app.webp", "app");
}

export function pulsarPage(app: Release | null): Html {
  return layout("Pulsar: a library for your console games", "A free, open source Windows app that keeps your own console games in one library and starts them in the right emulator.", html`
<section class="wrap mod-head">
<div><h1>Pulsar</h1><p class="lead">All the console games you own in one library. Pick one and press Play: Pulsar sets up the right emulator and starts it.</p>
<p class="actions">${app ? html`<a class="button" href="/download/pulsar/${app.version}">Download for Windows</a><a class="button quiet" href="${PULSAR}">Source code</a>` : html`Pulsar isn't out yet.`}</p>
${app && html`<p class="facts">Version ${app.version}, ${size(app.size)}, for Windows 10 and 11. No installer.</p>`}</div>
<img src="/shots/pulsar.webp" alt="Pulsar's home page, with a glowing pulsar in space and a row of games." width="1280" height="820">
</section>
<section class="wrap"><h2>Pulsar doesn't support piracy</h2><p>Only play games you own and copied yourself. There are no games, BIOS files, firmware or keys in Pulsar, and it won't help you find any.</p></section>
<section class="wrap shots">
<figure><img src="/shots/pulsar-library.webp" alt="The library in Pulsar, with games from many consoles." loading="lazy" width="1280" height="820"><figcaption>The library, with a filter for each console. The games in these pictures are made up.</figcaption></figure>
<figure><img src="/shots/pulsar-game.webp" alt="The page of one game, with a description, release date, maker, genre and players." loading="lazy" width="1280" height="820"><figcaption>Every game has its own page with details.</figcaption></figure></section>
<section class="wrap"><h2>What it does</h2><dl class="features">
<div><dt>One click to play</dt><dd>If the emulator is missing, Pulsar gets it from its makers, sets it up and starts your game.</dd></div>
<div><dt>Knows your games</dt><dd>Point it to your folders. It works out the console and the title, and shows what the game is about, when it came out and who made it.</dd></div>
<div><dt>36 consoles</dt><dd>From the NES to the Wii U, 3DS, PS3, Xbox 360 and PS Vita. PS4 is an early experiment.</dd></div>
<div><dt>Looks after your saves</dt><dd>They're backed up after you play, and you can bring an older one back.</dd></div>
<div><dt>Made for the couch</dt><dd>You can use every page with a controller.</dd></div>
</dl></section>
<section class="wrap split"><div><h2>First start</h2><p>Windows may say it doesn't know the app, because it isn't signed with a paid certificate. Choose “More info”, then “Run anyway”. If you'd rather check first, the source is on <a href="${PULSAR}">GitHub</a>.</p></div>
<div><h2>Good to know</h2><p>The emulators are made by other people and have their own licences. Newer consoles need a fast PC, and not every game runs. Some consoles need a BIOS or system software from you, and Pulsar tells you which.</p><p>So far it's been tested with free homebrew and a simulated controller, not with bought games or a real controller. The <a href="${PULSAR}#what-was-tested">readme lists what was tested</a>.</p><p> Pulsar isn't connected to or endorsed by any console maker.</p>
${app && html`<h3>File check (SHA-256)</h3><p class="hash">${app.sha256}</p>`}</div></section>`, "/shots/pulsar.webp", "projects");
}

export const notFoundPage = (): Html => layout("Page not found", "That page doesn't exist.", html`<section class="wrap"><h1>That page doesn't exist</h1><p>The link may be old. Try the <a href="/">front page</a> or <a href="/mods">all mods</a>.</p></section>`);
