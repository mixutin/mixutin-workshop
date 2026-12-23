import { Html, html } from "./html";
import { ICONS, type Icon } from "./icons";

/** What's on the Skills page. A new logo goes in icons.ts first. */
const SKILLS: { id: string; name: string; text: string; icons: Icon[] }[] = [
  { id: "games", name: "Game development", text: "Games in Unity and Roblox Studio, from first-person and VR projects to small arcade ideas. Shaders, tools for the editor and 3D models included.", icons: ["unity", "robloxstudio", "blender"] },
  { id: "modding", name: "Modding and reverse engineering", text: "Working out how a finished game does things, then changing it: new players, new controls, private servers for games that were switched off.", icons: ["cplusplus", "c", "cmake"] },
  { id: "languages", name: "Languages", text: "Whatever the job needs. Luau for Roblox, C# for Unity and Windows, TypeScript for the web, Rust and C close to the machine.", icons: ["csharp", "lua", "luau", "typescript", "javascript", "python", "rust", "openjdk", "kotlin", "swift", "gnubash", "powershell"] },
  { id: "web", name: "Websites", text: "Full stack, from the first sketch to a site that's live. This one is hand-written, with its own black hole.", icons: ["html5", "css", "react", "nextdotjs", "tailwindcss", "vite"] },
  { id: "backend", name: "Backend", text: "APIs, databases, sign-ins, game servers and bots.", icons: ["nodedotjs", "hono", "fastapi", "postgresql", "sqlite", "prisma", "drizzle", "discord"] },
  { id: "cloud", name: "Cloudflare and hosting", text: "Workers, D1 databases, R2 storage and DNS. This site and every mod download run there, and new code is tested before it goes out.", icons: ["cloudflare", "cloudflareworkers", "docker", "nginx", "githubactions"] },
  { id: "desktop", name: "Desktop apps", text: "Apps for Windows, macOS and Linux, plus audio plugins for music programs like FL Studio.", icons: ["dotnet", "tauri", "electron", "juce"] },
  { id: "mobile", name: "Mobile apps", text: "Phone apps with React Native, or native ones in Kotlin and Swift.", icons: ["expo", "android", "firebase"] },
  { id: "security", name: "Cyber security", text: "Capture-the-flag competitions, mostly cryptography and reverse engineering: finding the mistake in a cipher, or taking a program apart to see what it does.", icons: ["hackthebox", "sagemath"] },
  { id: "linux", name: "Linux and systems", text: "Servers, scripts and a few experiments with operating systems.", icons: ["linux", "debian", "openbsd", "qemu", "git"] },
];
const logo = (i: Icon) => html`<svg viewBox="0 0 24 24" width="40" height="40" fill="${ICONS[i].color}" aria-hidden="true"><path d="${ICONS[i].path}"/></svg>`;

export const skillsBody = (): Html => html`
<section class="wrap page-head"><h1>What we can do</h1><p class="lead">Games, mods, websites, servers and apps. These are the tools we've built things with.</p></section>
<section class="wrap skills">${SKILLS.map((s) => html`<section class="skill" id="${s.id}"><div><h2>${s.name}</h2><p>${s.text}</p></div><ul>${s.icons.map((i) => html`<li>${logo(i)}${ICONS[i].name}</li>`)}</ul></section>`)}
<p class="facts">The logos belong to their owners.</p></section>`;

const FEW: Icon[] = ["unity", "robloxstudio", "lua", "csharp", "cplusplus", "rust", "typescript", "react", "nodedotjs", "python", "cloudflare", "linux"];
/** The short row on the front page. */
export const skillsRow = (icons = FEW): Html => html`<ul class="logos">${icons.map((i) => html`<li>${logo(i)}${ICONS[i].name}</li>`)}</ul>`;
