# Changelog

## 1.3.1
- One zip for everyone: the zip now holds only the DLL. The stock config (all 53 contests) is built into the DLL and written out on first start when there is no `config.json`, so new installs and updates use the same download and your config is never overwritten.
- The mod now adds the `OnlyTags` / `ExcludeTags` settings to an older `config.json` by itself (two empty lines under `ContestsPerWeek`, nothing else touched, one-time backup `config.json.bak-before-tags`). Nobody has to edit anything.

## 1.3.0
- New: 25 more contests (24 on, Medic! off). Weapons (Rifleman, Carbine Club, Sniper's Nest, Suppression Fire, Thumper), targets (Fresh Meat, Sweat Slayer), combat (Damage Dealer, Sharpshooter, Medic!, Bleeding Heart, Human Punching Bag, Concussed, Limb Loss), movement and survival (Marathon, Hydration Hero) and loot (Gun Collector, Attachment Hoarder, Ammo Hoarder, Keymaster, Barter Hunter, Gear Goblin, Snack Raider, Safe Cracker, Lockpicker).
- New: tags and `OnlyTags` / `ExcludeTags`. Keep the weapon and ammo contests and drop the silly ones with `"ExcludeTags": ["silly"]`. Empty by default.
- The new contests are built in: updating the DLL alone adds them (in memory). Your `config.json` keeps all your own settings. A config entry with the same `Id` overrides the built-in one.
- No behavior change for existing contests, prizes, caps, goals or Discord posts.

## 1.2.1
- New: `CountScavRaids` (default `false`). Scav raids no longer count for any contest (loot value, longest shot, rampage, fastest extract, pacifist), because a scav brings nothing in and so even its own starting gear counts as loot. Set it to `true` for a special event. A line in the server log says when a scav raid was skipped.
- Updating from 1.2.0: copy only `GoobsGauntlet.Server.dll` over the old one and keep your own `config.json` (the zip contains a stock config that would overwrite yours). Missing settings use their defaults.
- Heads up: this changes behavior for existing servers. Scav raids counted before; now they don't unless you turn it on.

## 1.2.0
- New: score caps. Give a contest a `MaxScore` and a player above it is ignored (`OverCap: "skip"`, default) or counted as the cap (`"clamp"`). Logged once per week. Off until you set a cap.
- New: community goals (co-op mode). Server-wide targets with Bronze/Silver/Gold tiers; every contributor gets every reached tier by mail. Progress bar on the Discord board. Off by default: `"CommunityGoals": { "Enabled": true }`.
- Goal-only contests are possible with `LeaderboardPrizes: false`.
- Fix: "#1" in prize mails showed up as raw color/link tags in game. A # in mail text now reads "No. ".
- Existing configs keep working unchanged.

## 1.1.0
- New: monthly Grand Prize. Weekly 1st/2nd/3rd earn points (3/2/1), and at the end of the month the top 3 each get one prize kit by mail.
- Kits are tiered and fully configurable in `config/grandprize.json` (created on first start). Defaults use the Grizzly Mk5 pistol and R61 Fatman suit mods as an example: 1st gets the full set, 2nd a good gun, 3rd a basic gun.
- New: prize-only lockdown. Items in the lock list are marked uninsurable and their trader offers removed at startup, in memory only. No mod files are edited.
- New: Discord shows the Grand Prize race on the live board and the payout under last week's results.
- New: `grandprize-now.txt` test trigger.

## 1.0.1
- Mod GUID changed to `com.theprodigalgoob.goobsgauntlet`.

## 1.0.0
- First release: weekly contests with random prize rolls, Discord leaderboard, Hall of Fame.
