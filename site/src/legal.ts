import { marked } from "marked";
import privacy from "../legal/privacy.md";
import terms from "../legal/terms.md";
import { day } from "./blog";
import { Html, html } from "./html";

/** The privacy policy and the terms. Give a page a new date when its text changes. */
export const LEGAL: Record<string, { title: string; summary: string; date: string; text: string }> = {
  "/privacy": { title: "Privacy policy", summary: "What the site, the forum, the app, the mods and the Discord bot store, and how to delete it.", date: "2026-12-23", text: privacy },
  "/terms": { title: "Terms of service", summary: "The rules for using the site, the forum, the app, the mods and the Discord bot.", date: "2026-12-23", text: terms },
};
export const legalBody = (l: (typeof LEGAL)[string]): Html => html`<article class="wrap post"><header><h1>${l.title}</h1><p class="facts">In effect since <time datetime="${l.date}">${day(l.date)}</time></p></header>
<div class="prose">${new Html(marked.parse(l.text, { async: false }))}</div></article>`;
