import type { Icon } from "./icons";

/** Everyone in the studio. Each one gets a portfolio at /members/<id> and a blog at /members/<id>/blog.
    A mod belongs to the member whose handle is its author in mod.json, a project to the ids in its `by`, a post to the `author` in its header. */
export interface Member { id: string; name: string; handle: string; github: string; role: string; intro: string; about: string[]; skills: Icon[]; blog: string }
export const MEMBERS: Member[] = [
  {
    id: "michael", name: "Michael", handle: "Mixutin", github: "https://github.com/mixutin", role: "Founder and game dev",
    intro: "I mod games, bring dead ones back, make my own, and build apps and websites.",
    about: ["Some of my mods let more friends play together, others make a hard game easier. Both mean taking a finished game apart to see how it works, then teaching it something new.", "I make games in Unity and Roblox Studio, and I've just started learning Unreal Engine."],
    skills: ["unity", "robloxstudio", "lua", "csharp", "cplusplus", "rust", "typescript", "react", "nodedotjs", "python", "cloudflare", "linux"],
    blog: "What I'm building and learning, and what broke on the way.",
  },
];
export function member(id: string): Member {
  const m = MEMBERS.find((x) => x.id === id); if (!m) throw new Error(`No member called ${id} in members.ts`);
  return m;
}
