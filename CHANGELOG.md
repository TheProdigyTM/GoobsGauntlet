# Changelog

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
