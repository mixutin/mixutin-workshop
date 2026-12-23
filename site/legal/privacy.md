This covers 0x11a.org, the Multiverse Studio app (called Mixutin Workshop before), Pulsar, our game mods and the Horizon Discord bot. Multiverse Studio is a hobby indie studio, not a registered company. I'm Mixutin, who started it. I run these things as a hobby, and I'm the one responsible for your data. I keep as little as I can. There are no accounts, no ads and no tracking, and I don't sell data or share it for advertising.

## The website

- **No cookies of mine.** If you press "Pause motion", your browser remembers that choice. It stays on your device, and you can clear it with your browser's site data.
- **Download counts.** I count how often each file is downloaded, but not who downloaded it.
- **Error logs.** When something breaks, the site logs the error and the address of the page for up to 7 days. It doesn't log your IP address.
- **Hosting.** Cloudflare delivers the site, so it handles your IP address and basic browser details. It uses them to send you the pages and to stop attacks, and it shows me traffic statistics. If a connection to the site fails, your browser may send Cloudflare a short error report. It may run a security check or set a security cookie. See [Cloudflare's privacy policy](https://www.cloudflare.com/privacypolicy/).
- **Videos.** The YouTube and TikTok players only load when you press play. Those companies then get your IP address and may use cookies, under their own privacy policies.

The AI news is made from public news feeds. Nothing about visitors goes to the AI.

## The forum

You can post without an account. When you do, I store what you wrote, the name you chose, the topic and the time. All of that is public, and search engines can copy it, so leave out anything private.

- **Spam protection.** Your IP address is turned into a code that shows which posts came from the same connection on the same day. I use it for daily limits and to take down spam. The address itself isn't saved. The code is erased within about a day after that day ends, together with the random value it was made from. Cloudflare also counts posts per address for a minute.
- **Reports.** If you report a post, I store your reason with the same kind of code. The reason is deleted after about 30 days, or when I've dealt with a post that was hidden.
- **Deleting a post.** After posting you see a private link once, and opening it lets you delete the post at any time. The text and name are erased right away. If you lost the link, contact me.
- **Posts I take down** disappear from the site right away and are deleted for good after about 30 days. If the post started a topic, the replies go with it. Posts hidden by reports are kept, out of sight, until I decide. Other posts stay until you or I delete them.

Backups of the database disappear within 30 days.

## The app and the mods

The app contacts 0x11a.org, to get the list of mods, pictures and downloads. It sends its version number with that. The site sees which mod or picture the app asks for, but I don't record who asked. The app doesn't send your name, your files or a list of your games. My mods don't send anything anywhere.

Some mods need files from someone else's mod. When you press Download on that step, the app gets them from that mod's page on **GitHub**, which then sees your IP address and the app's name and version. See [GitHub's privacy statement](https://docs.github.com/site-policy/privacy-policies/github-privacy-statement). If you download the file yourself, the app doesn't contact GitHub.

To find a game, the app reads Steam's list of installed games on your PC. For an older copy of a game it also reads what Steam's console wrote about that download. It never sees your Steam sign-in, and none of this leaves your PC.

Your settings, game folders and installed mods are kept on your PC, in `%LOCALAPPDATA%\MixutinWorkshop`. So are copies of your saves, if you ask the app to make them, and copies of your settings, your progress and other files that didn't come with a mod, which the app makes before it replaces or removes them. The app also adds a Windows registry entry, so that the install buttons on the site can open it. **Deleting it:** remove your mods in the app, then delete the app and that folder. The copies are in that folder too, so move the ones you want to keep first. The registry entry only holds the app's location, and you can delete it too: `HKEY_CURRENT_USER\Software\Classes\mixutinworkshop`.

## Pulsar

Pulsar has no account, no tracking and no server of its own, and it sends me nothing. To do its job it contacts other sites, which see your IP address and Pulsar's name and version:

- **GitHub** for lists of game details. It only says which console's list it wants.
- **Wikipedia and Wikidata** when those lists don't know a game or have no description. They get the game's title and console.
- **GitHub, dolphin-emu.org and libretro.com** when it gets or updates an emulator.
- **Twitch and IGDB**, only if you add your own IGDB key. They get the key, the title and the console.

You can turn the first two off in Pulsar's settings. It never sends file names, folders, your user name or play time.

Your library, settings, save backups and the emulators it installed are in `%LOCALAPPDATA%\Mixutin Pulsar`. **Deleting it:** delete Pulsar.exe and that folder. Your saves are in there too, so copy the ones you want to keep first.

## The Horizon Discord bot

When a server manager sets the bot up, I store:

- the ID of the server, the channel and the role to ping, if there is one
- how many stories the server wants
- the day of the last news it got, and how many times in a row posting has failed

I need these to post the news in the right place, and use them for nothing else.

When someone uses a command or a button, Discord also sends details such as their user ID, name and permissions. The bot checks the permissions, answers, and stores none of it. It can't read your messages.

**Deleting it:** press "Turn off" in `/setup` and the server's settings are deleted right away. If you remove the bot without that, they are deleted after about a week of failed posts. Backups of the database disappear within 30 days.

Discord handles your data under [its own privacy policy](https://discord.com/privacy).

## Who else gets data

Cloudflare hosts all of this and stores the data for me. Discord gets what the bot posts. If you write to me on GitHub, GitHub handles that. These companies may process data outside your country, including in the United States. I would give data to authorities only if the law made me.

## Your rights

Depending on where you live, you can ask what I have about you, get a copy, have it corrected or deleted, or object to how I use it. In the EU, my legal ground is legitimate interest: running the site and the forum safely, showing the posts people send, and posting the news a server asked for. You can also complain to your data protection authority.

## Contact

[Open an issue on GitHub](https://github.com/mixutin/mixutin-workshop/issues). Issues are public, so don't put anything private in one. Say that it's about privacy, and we'll find a private way to talk.

## Changes

If this changes, the new version goes here with a new date. Every older version is in the [history on GitHub](https://github.com/mixutin/mixutin-workshop/commits/main/site/legal/privacy.md).
