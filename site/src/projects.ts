import { NAME } from "./brand";

/** Everything on the Projects page. The first one is also on the front page. Mods come from the database. `by` has ids from members.ts. */
export interface Project { name: string; by: string[]; kind: string; text: string; made: string; link: string; linkText: string; code?: string; image?: { src: string; alt: string; width: number; height: number } }
export const REPO = "https://github.com/mixutin/mixutin-workshop";
export const PULSAR = "https://github.com/mixutin/pulsar";
export const PROJECTS: Project[] = [
  {
    name: "Dauntless Revived", by: ["michael"], kind: "Server revival",
    text: "Dauntless disappeared when its servers shut down in 2025. This brought version 1.4.4 back, and its launcher was downloaded more than 12,000 times.",
    made: "A fork of Undaunted by gwog and contributors, built with a team. Now archived and continued as Ramsgate Reborn.",
    link: "/projects/dauntless-revived", linkText: "Watch the videos and see the numbers", code: "https://github.com/mixutin/dauntless-revived",
    image: { src: "/shots/dauntless-revived.webp", alt: "Dauntless Revived, a private server revival of Dauntless 1.4.4.", width: 1600, height: 400 },
  },
  {
    name: "Constellation", by: ["michael"], kind: "Website",
    text: "Your links, music and Discord status on one page that looks like you. Pick a theme or change every detail.",
    made: "Free to use, with paid extras like video backgrounds and your own domain.",
    link: "https://constellation.rip/", linkText: "Visit constellation.rip",
    image: { src: "/shots/constellation.webp", alt: "The front page of constellation.rip: Your world, in one link.", width: 1600, height: 640 },
  },
  {
    name: `${NAME} app`, by: ["michael"], kind: "Windows app",
    text: "Installs our mods, keeps them up to date and puts the game back how it was when you remove them.",
    made: "One small file made with C# and WPF. The site and downloads run on Cloudflare Workers.",
    link: "/app", linkText: "See the app", code: REPO,
  },
  {
    name: "Pulsar", by: ["michael"], kind: "Windows app",
    text: "One library for the console games you own. It sets up the right emulator and starts the game with one click.",
    made: "Free and open source, made with C# and WPF. It has no games in it and doesn't support piracy.",
    link: "/pulsar", linkText: "See Pulsar", code: PULSAR,
    image: { src: "/shots/pulsar.webp", alt: "Pulsar's home page, with a glowing pulsar in space and a row of games.", width: 1280, height: 820 },
  },
  {
    name: "Zipline Workers", by: ["michael"], kind: "File sharing",
    text: "An upload server for ShareX and Flameshot that runs on Cloudflare for free.",
    made: "A fork of Zipline by diced, moved to Cloudflare Workers.",
    link: "https://github.com/mixutin/zipline-workers", linkText: "See Zipline Workers",
  },
];
