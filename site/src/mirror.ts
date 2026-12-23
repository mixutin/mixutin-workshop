import { type Html, html } from "./html";
import { DS4, MIRROR, type MirrorFile } from "./mirror-files";

const [app, source, licence] = MIRROR, at = (f: MirrorFile) => `/ds4windows/${f.name}`, mb = (n: number) => `${(n / 1e6).toFixed(1)} MB`;

export const ds4Body = (): Html => html`<section class="wrap page-head"><h1>DS4Windows</h1><p class="lead">Use a PlayStation or Switch controller on your PC. Games see it as an Xbox 360 controller.</p>
<p class="actions"><a class="button" href="${at(app)}">Download DS4Windows 3.9.9</a><a class="button quiet" href="${at(source)}">Source code</a></p>
<p class="facts">${mb(app.size)}, for 64-bit Windows 10 and 11. This is an unofficial mirror: we didn't make DS4Windows, we only keep a copy of it.</p></section>
<section class="wrap split"><div><h2>Set it up</h2><ol class="steps"><li>Install Microsoft's <a href="https://dotnet.microsoft.com/en-us/download/dotnet/8.0">.NET 8 Desktop Runtime</a> (x64) and the <a href="https://aka.ms/vs/17/release/vc_redist.x64.exe">Visual C++ Redistributable</a>, if you don't have them.</li><li>Unpack the zip to a folder of its own and start DS4Windows.exe.</li><li>Let it install the ViGEmBus driver when it asks. Then connect your controller.</li></ol><p>If a game sees two controllers, turn off Steam's own PlayStation and Xbox controller support.</p></div>
<div><h2>Where it comes from</h2><p>The file is the same, byte for byte, as version 3.9.9 on <a href="${DS4}/releases/tag/v3.9.9">schmaldeo's GitHub page</a>, released on 6 January 2025. That project is archived now, so don't expect updates.</p><p>Made by Scarlet.Crush Productions, InhexSTER, HecticSeptic, electrobrains, Jays2Kings, Ryochan7, schmaldeo and others. It's free software under the <a href="${at(licence)}">GNU GPL, version 3</a>, and comes without any warranty.</p>
<h3>File check (SHA-256)</h3><p class="hash">${app.sha256}</p></div></section>`;
