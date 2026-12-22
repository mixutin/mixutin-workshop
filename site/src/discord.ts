import { NAME, inviteLink } from "./bot";
import { type Html, html } from "./html";

export const discordBody = (app?: string): Html => html`<section class="wrap page-head bot-head"><img src="/bot.png" alt="" width="512" height="512"><div><h1>${NAME} for Discord</h1><p class="lead">The biggest <a href="/news">AI stories of the day</a> in a channel of your server, every morning.</p>
${app ? html`<p><a class="button" href="${inviteLink(app)}">Add ${NAME} to Discord</a></p>` : html`<p>The bot is almost ready. Come back soon.</p>`}</div></section>
<section class="wrap split"><div><h2>Set it up</h2><ol class="steps"><li>Add ${NAME} to your server. You need the "Manage Server" permission.</li><li>Type <b>/setup</b> and pick a channel.</li><li>If you like, pick a role to ping and how many stories you want: 3, 5 or 7.</li></ol><p>The news arrives around 4:15 UTC. Anyone can type <b>/news</b> to read the latest at any time.</p></div>
<div><h2>What it keeps</h2><p>The IDs of your server, the channel and the role, and your choices. It can't read messages. "Turn off" in /setup deletes all of it. If you remove the bot without that, it's deleted after about a week.</p><p>${NAME} is free and comes as it is. The news is picked and summed up by an AI, so it can be wrong.</p></div></section>`;
