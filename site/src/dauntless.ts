import { Html, html } from "./html";

/** Counted by hand from GitHub, YouTube, TikTok and Discord. Change the date when you change a number. */
const COUNTED = "22 December 2026";
const STATS: [string, string, string][] = [
  ["238,800", "plays on one TikTok", "Posted by Solteki on 8 October, with 21,000 likes."],
  ["157,000", "views on YouTube", "Across the eight videos we found that show Dauntless Revived."],
  ["12,600", "launcher downloads", "From GitHub, all versions for Windows and Linux. Automatic updates aren't counted."],
  ["17,600", "people on Discord", "The same server is now home to Ramsgate Reborn."],
  ["47", "launcher versions", "Released between 21 September and 30 October."],
];
const VIDEOS = [
  { id: "rD_GYu7h3QU", title: "I Finally Got To Play Dauntless Again! (And How You Can Too!)", by: "Dxrk Shvdow", when: "14 October 2026", views: "99,200" },
  { id: "yK7LC5Ima6M", title: "Is Dauntless Revived Actually Good? Server Tour!", by: "Dxrk Shvdow", when: "18 October 2026", views: "20,300" },
  { id: "qrJKoWA3qhY", title: "How To Play Dauntless in 2026! All 3 Launcher Showcase", by: "Dxrk Shvdow", when: "23 October 2026", views: "20,100" },
  { id: "VdFmjbJckg4", title: "Dauntless Revived Is No More... Ramsgate Reborn Is Here", by: "Dxrk Shvdow", when: "16 November 2026", views: "13,500" },
  { id: "bpxI93KRO3k", title: "Dauntles!!! Finalmente está de volta", by: "Elmohyr, in Portuguese", when: "20 October 2026", views: "2,100" },
  { id: "jB7Z_M7PmJE", title: "2026 How to Install Dauntless Revived 1.4.4", by: "DUDDYX5", when: "31 October 2026", views: "1,700" },
];
const TIKTOK = { id: "7694325363840650529", url: "https://www.tiktok.com/@soltekl/video/7694325363840650529" };
const STORY: [string, string][] = [
  ["30 May 2025", "The official Dauntless servers shut down."],
  ["21 September 2026", "Dauntless Revived starts, built on Undaunted. The first launcher is out the same day."],
  ["22 September 2026", "Two players meet in Ramsgate and hunt together over the internet."],
  ["October 2026", "Videos about it spread. The launcher gets a Linux version and servers in more regions."],
  ["30 October 2026", "The last launcher version, 0.1.47."],
  ["November 2026", "The work continues as Ramsgate Reborn, on the newer Dauntless 1.12. Dauntless Revived is archived."],
];

export const dauntlessBody = (): Html => html`
<section class="wrap">
<img class="banner" src="/shots/dauntless-revived.webp" width="1600" height="400" alt="">
<div class="intro"><h1>Dauntless Revived</h1>
<p class="lead">Dauntless was a monster hunting game that disappeared when its servers shut down. We got version 1.4.4 running again on servers anyone can host.</p>
<p>The project is archived. It continues as <a href="https://afterlifeinteractive.com/ramsgate-reborn">Ramsgate Reborn</a>, run by Afterlife Interactive, which can move your old progress over.</p>
<p class="actions"><a class="button" href="https://github.com/mixutin/dauntless-revived">See the code</a><a class="button quiet" href="https://mixutin.github.io/dauntless-revived/">Read the docs</a></p></div>
</section>
<section class="wrap"><h2>In numbers</h2>
<dl class="stats">${STATS.map(([n, what, more]) => html`<div><dt><b data-count>${n}</b> ${what}</dt><dd>${more}</dd></div>`)}</dl>
<p class="facts">Rounded down, counted on ${COUNTED}.</p></section>
<section class="wrap"><h2>What people made about it</h2>
<div class="media">
<figure class="tall"><a class="play" href="${TIKTOK.url}" data-embed="https://www.tiktok.com/player/v1/${TIKTOK.id}?autoplay=1" data-title="TikTok by Solteki: NOBODY Expected Dauntless To Come Back!"><span class="play-text">NOBODY Expected Dauntless To Come Back!</span><span class="play-button">Play TikTok</span></a><figcaption><a href="${TIKTOK.url}">Solteki on TikTok</a><br>8 October 2026, 238,800 plays</figcaption></figure>
${VIDEOS.map((v) => html`<figure><a class="play" href="https://www.youtube.com/watch?v=${v.id}" data-embed="https://www.youtube-nocookie.com/embed/${v.id}?autoplay=1" data-title="${v.title}"><img src="/shots/youtube/${v.id}.webp" alt="" width="480" height="360" loading="lazy"><span class="play-button">Play video</span></a><figcaption><a href="https://www.youtube.com/watch?v=${v.id}">${v.title}</a><br>${v.by}. ${v.when}, ${v.views} views</figcaption></figure>`)}
</div>
<p class="facts">The players from YouTube and TikTok load when you press play. Those sites may then use cookies.</p></section>
<section class="wrap split"><div><h2>How it went</h2><dl class="story">${STORY.map(([when, what]) => html`<dt>${when}</dt><dd>${what}</dd>`)}</dl></div>
<div><h2>Who made it</h2><p>It's a fork of <a href="https://github.com/SyST3MDeV/Undaunted">Undaunted</a> by gwog and contributors, who worked out how to turn the game itself into a server.</p>
<p>This version was built by Mixutin with Vvoidddd, ridjan-xhika, ZFXSTATIC and other contributors. It added saved progress, parties, a launcher for Windows and Linux, a server kit and setup guides.</p>
<p>It's an unofficial fan project, not connected to Phoenix Labs. The code is AGPL-3.0, and no game files are in it.</p></div></section>
<script src="/play.js" defer></script>`;
