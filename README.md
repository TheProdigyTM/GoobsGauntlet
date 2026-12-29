# Goob's Gauntlet: Weekly Contests (SPT 5.0 server mod)

Weekly kill-the-most, loot-the-most, survive-the-longest contests for your SPT / Fika server.
Every week the server picks a couple of random contests, tracks who does best, keeps a live leaderboard in Discord,
and when the week ends it rolls a prize and **mails it to the winners in game**. No clicking, no admin work.

- **Server only.** Nothing to install on anyone's PC.
- **53 contests** out of the box (51 on by default), every one of them switchable in the config, and filterable by tag (keep the weapon and ammo ones, drop the silly ones).
- **Themed prize pools** (shotgun kills win shotgun-ish stuff, Death Wish gets funny comfort prizes, and so on). 574 items in the default lists, all editable.
- **Three Discord messages** that edit themselves forever, so your channel never fills up.
- Needs **SPT 5.0.x**. Built for 5.0, not for 4.1.x.

## Install
1. Download the zip and, with the server OFF, extract it into your SPT folder so you end up with `SPT_Runtime\user\mods\GoobsGauntlet\`.
2. Start the server once. It loads, runs in **DryRun** (nothing gets mailed yet) and starts week 1.
3. Open `SPT_Runtime\user\mods\GoobsGauntlet\config\config.json`, paste your Discord webhook into `DiscordWebhookUrl` (or leave it empty for no Discord), and set `DryRun` to `false` when you're happy.
4. Restart the server. Config is only read at startup.

**Updating an existing install?** Same thing: extract the zip over your install. It only holds the DLL, so your `config.json`, webhook and state are never touched. The mod adds any new settings by itself. (The stock config is built into the DLL and only written out on a first install, when there is no `config.json` yet.)

## How it counts
Each profile's lifetime counters are read from the server every few minutes. A profile's score is how much the counter **grew** this week, so nobody starts with a head start and new profiles are welcome mid-week.

A few contests work differently:
- **Rich Extract** adds up the flea value of everything you carried out of a raid alive that wasn't in your inventory when the raid started. Bodies, floors, containers, it all counts. Die and it stays in the woods. Gear you brought in doesn't count, so you can't win by hoarding.
- **Longest Shot, Rampage, Speedrunner, Rat Award** score one raid at a time and reset every Monday. Rampage is the most kills in one raid, Longest Shot the farthest kill, Speedrunner the fastest survived raid (raids under 2 minutes don't count, so no glitch extracts), and Rat Award the most survived raids with zero kills.

## The contests
**Original 28:** Kills, PMC kills, Scav kills, Boss kills, Headshots, Knife kills, Grenade kills, Shotgun kills, SMG kills, Pistol kills, Marksman rifle kills, USEC kills, BEAR kills, Extracts, Run-throughs, Bodies looted, Rich Extract, Rounds fired, Raids played, Longest survivor, Broken bones, XP, Deaths (yes, really), Longest Shot, Rampage, Speedrunner, Rat Award and Tripwire Tactician.

**New in 1.3.0 (25 more, all read counters your profiles already have):**
- Weapons and targets: Rifleman, Carbine Club, Sniper's Nest, Suppression Fire, Thumper (grenade launchers), Fresh Meat (level 1-10 kills), Sweat Slayer (level 50-70 kills)
- Combat: Damage Dealer, Sharpshooter (hits), Medic!, Bleeding Heart (blood lost), Human Punching Bag (chest damage taken), Concussed, Limb Loss
- Movement and survival: Marathon (steps), Hydration Hero (drinks used)
- Loot: Gun Collector, Attachment Hoarder, Ammo Hoarder, Keymaster, Barter Hunter, Gear Goblin, Snack Raider, Safe Cracker, Lockpicker

**Medic!** ships **off**: healing is easy to farm (fall damage, barbed wire) and cheaters can top it. Turn it on if you trust your group.

Each one has an emoji, a description, a unit and its own prize pool. Set `Enabled` to `false` on any you don't want.

### Pick what you like with tags (v1.3.0)
Every contest carries tags: `weapons`, `ammo`, `combat`, `loot`, `survival`, `movement`, `serious`, `silly`, `rare` and `cheesable`. Two settings in `config.json` use them:
- `"ExcludeTags": ["silly"]` never picks a contest that has any of these tags.
- `"OnlyTags": ["weapons", "ammo"]` only picks contests that have at least one of these tags.
Leave both empty (default) for everything. If your `config.json` is from an older version, the mod adds both settings (empty) for you the first time it starts, with a one-time backup next to it, so nobody has to edit anything. You can still switch single contests with `"Enabled": false`. If the tags leave nothing to pick, the mod ignores them and says so in the server log.

**Updating from an older version:** copy only the new `GoobsGauntlet.Server.dll` over the old one. The mod adds the new contests in memory at startup (with the defaults above) and keeps all your own settings in `config.json`. To tune a built-in one (prize pool, `MaxScore`, wording) copy its entry from the stock `config.json` in the zip into your own `Contests` list; an entry with the same `Id` replaces the built-in one.

**Tripwire Tactician** (kills with tripwires and traps) ships **disabled**. It reads the game's tripwire kill counter, which I haven't been able to confirm gets filled in on every setup. Turn it on in the config if you want to try it, and tell me if it works.

## Discord: three messages, all edited in place
One webhook keeps three messages up to date:
1. **Contest Hall of Fame**: all-time win counts plus the most recent winners.
2. **Last Week's Results**: the full breakdown with prizes, replaced each time a week ends.
3. **This Week's Contests**: the live leaderboard.

They are created the first time the mod runs. The mod only touches Discord when a post's content changes, so if you delete one it comes back the next time that post changes (or after you clear its entry in `state.json`, see below). Webhook posts keep the name they were created with, so changing `DiscordUsername` only affects new posts.

## Config highlights (`config\config.json`)
- `DryRun`: **true** by default. Nothing is mailed, but Discord still updates.
- `DiscordWebhookUrl` / `DiscordUsername`: your webhook and the name the posts show.
- `ResetDay` / `ResetHour`: when a week ends (server local time). Default Monday 00:00.
- `ContestsPerWeek`, `LeaderboardSize`, `RunnerUpPlaces` (places 2..N get the consolation roll), `HistoryEntries`, `HallOfFameSize`.
- `ExcludeNicknames`: profiles that never take part (test profiles, admins).
- `WinnerMessage` / `RunnerUpMessage`: the in-game mail text.
- `OverCap`: what happens to a score above a contest's `MaxScore` (see "Fair play" below). `skip` (default) or `clamp`.
- `CountScavRaids`: do scav raids count for the contests? `false` by default (a scav brings nothing in, so its own starting gear would count as loot). Set `true` for a special event.
- `CommunityGoals`: the co-op mode (see "Community goals" below). Off by default.
- `Contests`: the list the server picks from. `Type` is `counter` (growth of a profile counter, named by `CounterKeys`), `xp` (XP gained), `value` (the Rich Extract rule) or `raid` (one raid at a time, picked by `Metric`: `longestshot`, `rampage`, `fastextract` with `LowerIsBetter` true and `MinRaidSeconds`, or `pacifist`).
  Optional `ScoreDivisor` divides a counter before scoring (60 turns seconds into minutes, used by Longest Survivor). `UnitSingular` is the wording for a score of exactly 1.
- `PrizePools`: named pools, each with a `Winner` list (1st place) and a `RunnerUp` list (places 2..N). A tier is picked by `Weight` (its chance), then a random prize inside the tier.
  A prize is a bundle: fixed `Items` (`Tpl` = item template id, `Count`, `FoundInRaid`) plus random `Picks`.
  A pick says "draw N different random items from this named list" (`List`, `Picks`, `Count`, optional `CountMax` for a random stack size), so every win is a fresh mix.
- `ItemLists`: the named lists that picks draw from. Add or remove ids to taste.
- Each contest has a `PrizePool` name (unknown names fall back to `default`).

## Adding your own items to the prize pools
The mod does **not** scan the server for loot. Prizes only come from the lists in your config, so you stay in control
of what players can win. Changing prizes never needs a rebuild: edit `config\config.json` with the server OFF, then start the server.
Bad ids are skipped and reported in the server log, along with how many lists and items loaded.

**1. Find the item id.** Every item has a 24-character id (the "template id"):
- In your SPT install: `SPT_Runtime\SPT_Data\database\templates\items.json` has every id. Names are in
  `SPT_Runtime\SPT_Data\database\locales\global\en.json`, written as `<id> Name`. Search for the item name and copy the id next to it.
- Items added by a mod: the mod's own page or files list its ids, and they work exactly like vanilla ones.

**2. Put it in a list.** Find the list in `ItemLists` that fits and add the id:
```json
"ItemLists": {
  "gear_top": [
    "an-id-that-is-already-in-the-list",
    "PASTE-YOUR-24-CHARACTER-ID-HERE"
  ]
}
```
Every prize that draws from `gear_top` can now give it. To make a brand new list, add a new name (for example `"my_mod_items": ["id1", "id2"]`).

**3. Use a new list in a prize** (only needed for brand new lists). Inside a pool tier:
```json
{ "List": "my_mod_items", "Picks": 1, "Count": 1 }
```
That means "give 1 random item from `my_mod_items`". Add `"FoundInRaid": true` if it should be marked found in raid.

## Monthly Grand Prize (v1.1.0)
Every weekly 1st, 2nd and 3rd place earns points (3, 2, 1 by default). At the end of the month (when the next week starts in a new month)
the top 3 players each get ONE kit by mail, and the kits are tiered. 1st: gold Grizzly with suppressor, best ammo, 4 spare mags and a Fatman suit with Br5 plates.
2nd: stainless Grizzly with extended barrel and compensator, mid ammo, 3 spare mags, no armor. 3rd: black Grizzly, basic ammo, 2 spare mags. Die with it and it is gone.
All kits are plain lists in the config, so you can swap in any items you like.

* Everything lives in `config\grandprize.json`, created with defaults on first start: winners, points, kits (every item and slot), message.
* Ties: points, then most 1st places, then most 2nd places, then a coin flip.
* Kit lockdown, done in memory at startup: the Grizzly and Fatman items are flagged uninsurable and their Ragman/Peacekeeper offers are removed.
  The Grizzly and Fatman mod files are never edited. Ban the same item ids in your flea mod to keep them off the flea.
* Needs the Grizzly Mk5 and R61 Fatman mods. If they are missing, the kit items are skipped with a warning.
* Test it: with `DryRun` on, create an empty `grandprize-now.txt` in the mod folder. The next tick shows the payout in Discord and the log, nothing is mailed and the tally is kept.
  With `DryRun` off, the same file really mails the kits and starts the month over.
* Turn off the Commando give command in SPT's `core.json` before going live, or anyone can spawn the kit.

## Fair play: score caps (v1.2.0)
Weekly contests count how much a profile's counters grew, so the mod cannot tell honest play from `give me 5000 kills` cheats. Caps are the cheap guard:
give a contest a `MaxScore` (the most one player could plausibly do in a week on your server) and anything above it is dealt with by `OverCap`:
- `"skip"` (default): that player's score in that contest is ignored this week. They stay in everything else.
- `"clamp"`: the score counts as exactly `MaxScore`, so a capped player ties at the top instead of vanishing.

Either way the server log says who went over, once per week, for example `Over the cap: Name has 5,000 kills in Most Kills (cap 1,500). Ignored in this contest this week.`
`MaxScore` is `0` (no cap) by default, so nothing changes until you set it. Add it to any contest in `config.json`, for example `"MaxScore": 1500`.
Rough starting points for a small friend server, tune to taste: kills 1500, PMC kills 300, Scav kills 800, boss kills 100, headshots 600, extracts 120, XP 2,000,000.
Caps do not apply to fastest-time contests.

## Community goals (v1.2.0)
Some groups would rather work together than race each other. Turn on `CommunityGoals` and the whole server shares targets:

```json
"CommunityGoals": { "Enabled": true }
```

That is enough, the defaults ship with goals for kills, PMC kills, Scav kills, boss kills, headshots, extracts, XP and Rich Extract.
- Each goal belongs to one contest and only runs in weeks where that contest is picked. It has tiers (Bronze, Silver, Gold by default), each with a `Target` and a `Prize`.
- The server total is every player's score added together (caps still apply per player). When the week ends, **every reached tier is mailed to every player who contributed** at least `MinContribution`.
- Discord shows a "Server Goal" box (live board) and a "Server goal" block under the contest (results) under the contest with a progress bar toward the next tier, and last week's results show what was reached.
- `LeaderboardPrizes`: `true` (default) keeps the normal 1st/2nd/3rd rolls as well. `false` makes those contests goal-only: the board still shows top contributors but nobody is ranked for prizes (and those contests earn no Grand Prize points).
- Goals work for counter, XP, value and Rat Award contests. Best-of and fastest-time contests (Longest Shot, Rampage, Speedrunner) can't be added up and are ignored with a warning.
- `Goals` is a list of `{ "ContestId": "kills", "Tiers": [ { "Name": "Bronze", "Target": 150, "Prize": { ...same Items / Picks as the prize pools... } } ] }`. Set your own to replace the defaults.
- `Message` is the mail text: `{name}`, `{contest}`, `{tier}`, `{total}`, `{unit}`, `{prize}`.

## Testing without waiting a week
Create an empty file named `finish-now.txt` in the mod folder. Within a few minutes the server ends the current week right then,
rolls prizes (mails them if DryRun is false) and starts a new week. The file deletes itself.

## State
`state.json` in the mod folder holds the week start, baselines and the Discord message ids. Delete it (server off) to start over.

**Reposting the Discord posts** (new channel, new webhook, or you deleted them): with the server OFF, open `state.json` and change the `"Hashes"` block to `"Hashes": {}`. On the next start the mod re-sends all three posts, and any message that no longer exists is posted fresh. For a brand new channel, also paste the new webhook into the config first. The server log will show a few harmless "edit failed (404), posting it again" warnings.

## Building from source
You need the .NET 10 SDK and an SPT 5.0 install. The project reads the SPT DLLs from your install (read only, nothing is copied into it).
Run `BUILD.bat`, or `dotnet build Server\Server.csproj -c Release -p:SptDir="C:\path\to\your\SPT"`. The zip lands in `Server\bin\`.

## Compatibility notes
- Uses one Harmony patch on the server's end-of-raid handler to read raid results (Rich Extract and the raid contests). If another mod replaces that handler the raid contests may not score, and the server log will say so at startup.
- Doesn't touch profiles, only reads them. Prizes go out as normal system mail.

## 💬 Join the Discord

Found a bug? Got an idea? Want to yell at the bots? Come hang out in Goob's Workshop, where I take requests and break things on purpose: https://discord.gg/S4J2jrF7q2

## License
MIT, see `LICENSE`. Made by TheProdigalGoob.
