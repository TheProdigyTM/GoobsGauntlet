using System.Text.Json.Serialization;

namespace WeeklyContests.Server;

/// <summary>One contest the mod can pick for a week.</summary>
public sealed class ContestDef
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Emoji { get; set; } = "🏆";
    public string Description { get; set; } = "";
    /// <summary>"counter" = growth of a lifetime profile counter; "xp" = growth of PMC experience; "value" = roubles of loot carried out alive that was not in the inventory at raid start; "raid" = a per-raid metric, see Metric.</summary>
    public string Type { get; set; } = "counter";
    /// <summary>Key tokens of the profile counter (all must be present, e.g. ["ExitStatus","Survived"]). Ignored for "xp".</summary>
    public List<string> CounterKeys { get; set; } = new();
    public string Unit { get; set; } = "points";
    /// <summary>Used when the score is exactly 1 (e.g. "boss kill"). Empty = same as Unit.</summary>
    public string UnitSingular { get; set; } = "";
    /// <summary>Which entry of PrizePools this contest rolls from. Unknown names fall back to "default".</summary>
    public string PrizePool { get; set; } = "default";
    /// <summary>Nobody wins with less than this.</summary>
    public long MinScore { get; set; } = 1;
    /// <summary>Divides the raw counter before scoring, e.g. 60 turns a seconds counter (LifeTime) into minutes. 1 = off.</summary>
    public long ScoreDivisor { get; set; } = 1;
    /// <summary>For Type "raid": what to measure per raid. "longestshot" (best kill distance in metres), "rampage" (most kills in one raid),
    /// "fastextract" (shortest survived raid, in seconds), "pacifist" (survived raids with zero kills, a count).</summary>
    public string Metric { get; set; } = "";
    /// <summary>true = the smallest score wins (fastest time). Only used by "raid" contests.</summary>
    public bool LowerIsBetter { get; set; } = false;
    /// <summary>"fastextract" ignores raids shorter than this, so a 10 second glitch extract can't win.</summary>
    public int MinRaidSeconds { get; set; } = 120;
    /// <summary>Fair-play cap: the most one player can plausibly score in this contest in a week. 0 = no cap.
    /// What happens above it is decided by ContestConfig.OverCap. Applies to every contest type (for "raid" contests it caps the metric, e.g. metres or kills).</summary>
    public long MaxScore { get; set; } = 0;
    public bool Enabled { get; set; } = true;
    /// <summary>Labels like "silly", "loot", "weapons", "combat", "survival", "rare", "cheesable". Used by OnlyTags / ExcludeTags in the config.</summary>
    public List<string> Tags { get; set; } = new();
}

public sealed class PrizeItem
{
    public string Tpl { get; set; } = "";
    public int Count { get; set; } = 1;
    /// <summary>true = the item arrives with the found-in-raid tick (needed for hideout upgrades and quests).</summary>
    public bool FoundInRaid { get; set; } = false;
}

/// <summary>"Give N random different items from a named list" (ItemLists in the config).</summary>
public sealed class PrizePick
{
    public string List { get; set; } = "";
    /// <summary>How many different items to draw from the list.</summary>
    public int Picks { get; set; } = 1;
    /// <summary>Stack size of each drawn item. If CountMax is higher, a random number between Count and CountMax.</summary>
    public int Count { get; set; } = 1;
    public int CountMax { get; set; } = 0;
    public bool FoundInRaid { get; set; } = false;
}

public sealed class Prize
{
    /// <summary>Optional display name. Empty = built from the item names.</summary>
    public string Name { get; set; } = "";
    /// <summary>Fixed items, always given.</summary>
    public List<PrizeItem> Items { get; set; } = new();
    /// <summary>Random draws from named item lists, rolled fresh every time.</summary>
    public List<PrizePick> Picks { get; set; } = new();
}

public sealed class PrizeTier
{
    public string Name { get; set; } = "Common";
    public int Weight { get; set; } = 1;
    public List<Prize> Prizes { get; set; } = new();
}

public sealed class PrizePool
{
    /// <summary>Rolled for 1st place. Tiers are picked by Weight, then a random prize inside the tier.</summary>
    public List<PrizeTier> Winner { get; set; } = new();
    /// <summary>Rolled for places 2..N.</summary>
    public List<PrizeTier> RunnerUp { get; set; } = new();
}

/// <summary>One step of a community goal: when the whole server together reaches Target, every contributor gets Prize.</summary>
public sealed class GoalTier
{
    public string Name { get; set; } = "Bronze";
    public long Target { get; set; } = 100;
    public Prize Prize { get; set; } = new();
}

/// <summary>A server-wide target for one contest. Only runs in weeks where that contest is picked.</summary>
public sealed class GoalDef
{
    public string ContestId { get; set; } = "";
    public List<GoalTier> Tiers { get; set; } = new();
}

/// <summary>Co-op mode: instead of (or next to) ranking players against each other, the whole server works toward shared targets.</summary>
public sealed class CommunityGoalsConfig
{
    /// <summary>Off by default so existing setups behave exactly as before.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>true = the normal 1st/2nd/3rd prizes still get rolled for contests that have a goal. false = those contests are goal-only
    /// (the board still shows who contributed most, but nobody is ranked for prizes, and those contests earn no Grand Prize points).</summary>
    public bool LeaderboardPrizes { get; set; } = true;

    /// <summary>A player must have scored at least this much in the contest to share in the goal rewards.</summary>
    public long MinContribution { get; set; } = 1;

    public string Message { get; set; } =
        "The server did it, {name}! Together we hit the {tier} goal for {contest} ({total} {unit}). Your share: {prize}. Thanks for pulling your weight!";

    public List<GoalDef> Goals { get; set; } = DefaultGoals();

    private static GoalTier T(string name, long target, params (string tpl, int count)[] items) => new()
    {
        Name = name, Target = target,
        Prize = new Prize { Items = items.Select(i => new PrizeItem { Tpl = i.tpl, Count = i.count }).ToList() }
    };

    private const string Roubles = "5449016a4bdc2d6f028b456f";
    private const string Dollars = "5696686a4bdc2da3298b456a";
    private const string GpCoin = "5d235b4d86f7742e017bc88a";
    private const string Salewa = "544fb45d4bdc2dee738b4568";
    private const string Ifak = "590c678286f77426c9660122";

    private static GoalDef G(string id, long a, long b, long c) => new()
    {
        ContestId = id,
        Tiers = new()
        {
            T("Bronze", a, (Roubles, 40000), (Ifak, 1)),
            T("Silver", b, (Roubles, 120000), (Dollars, 200), (Salewa, 1)),
            T("Gold", c, (Roubles, 300000), (Dollars, 500), (GpCoin, 2)),
        }
    };

    // Targets are tuned for a handful of friends. Change them to suit your server.
    public static List<GoalDef> DefaultGoals() => new()
    {
        G("kills", 150, 400, 800),
        G("pmckills", 20, 50, 100),
        G("scavkills", 100, 250, 500),
        G("bosskills", 5, 12, 25),
        G("headshots", 40, 100, 200),
        G("extracts", 15, 40, 80),
        G("xp", 100000, 300000, 600000),
        G("richextract", 5000000, 15000000, 40000000),
    };
}

public sealed class ContestConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>true = nothing is mailed (Discord still updates). Flip to false when you trust it.</summary>
    public bool DryRun { get; set; } = true;

    /// <summary>Paste your Discord webhook URL here. Leave empty to skip Discord.</summary>
    public string DiscordWebhookUrl { get; set; } = "";
    public string DiscordUsername { get; set; } = "Goob's Gauntlet";

    /// <summary>How often stats are read and the leaderboard is refreshed.</summary>
    public int PollMinutes { get; set; } = 5;

    /// <summary>Week rolls over at this server-local day/hour.</summary>
    public string ResetDay { get; set; } = "Monday";
    public int ResetHour { get; set; } = 0;

    public int ContestsPerWeek { get; set; } = 2;

    /// <summary>Only contests with at least one of these tags are picked (empty = no filter). Example: ["weapons","ammo"].</summary>
    public List<string> OnlyTags { get; set; } = new();
    /// <summary>Contests with any of these tags are never picked. Example: ["silly"] turns off all the silly ones.</summary>
    public List<string> ExcludeTags { get; set; } = new();
    public int LeaderboardSize { get; set; } = 5;

    /// <summary>Places that get the winner roll (1) and the runner-up roll (2..N).</summary>
    public int RunnerUpPlaces { get; set; } = 2;

    /// <summary>How many recent winners and all-time names the Hall of Fame message shows.</summary>
    public int HistoryEntries { get; set; } = 10;
    public int HallOfFameSize { get; set; } = 10;

    public int MailDaysToClaim { get; set; } = 30;

    /// <summary>What to do with a score above a contest's MaxScore: "skip" = ignore that player's score in that contest this week (logged in the server log),
    /// "clamp" = count it as exactly MaxScore. Only matters for contests with a MaxScore.</summary>
    public string OverCap { get; set; } = "skip";

    /// <summary>Co-op server-wide goals. Off by default.</summary>
    public CommunityGoalsConfig CommunityGoals { get; set; } = new();

    /// <summary>Do scav raids (including player scav runs) count for the contests? Off by default: a scav brings nothing in, so everything it
    /// carries out, even its own starting gear, would count as loot. Turn it on for a special event.</summary>
    public bool CountScavRaids { get; set; } = false;

    /// <summary>Profile nicknames that never take part (case-insensitive).</summary>
    public List<string> ExcludeNicknames { get; set; } = new();

    public string WinnerMessage { get; set; } =
        "Congrats {name}! You took 1st place in this week's contest: {contest} ({score} {unit}). Here is your prize: {prize}. Nice work!";
    public string RunnerUpMessage { get; set; } =
        "Nice shooting {name}! You finished #{place} in this week's contest: {contest} ({score} {unit}). Here is a little something: {prize}.";

    public List<ContestDef> Contests { get; set; } = DefaultContests();
    /// <summary>Named lists of item template ids that prizes can draw from.</summary>
    public Dictionary<string, List<string>> ItemLists { get; set; } = new();

    /// <summary>Named prize pools. "default" is used by any contest without its own pool.</summary>
    public Dictionary<string, PrizePool> PrizePools { get; set; } = new()
    {
        ["default"] = new PrizePool { Winner = DefaultWinnerPrizes(), RunnerUp = DefaultRunnerUpPrizes() }
    };

    // Well known template ids (config tells the mod at startup if one is wrong).
    private const string Roubles = "5449016a4bdc2d6f028b456f";
    private const string Dollars = "5696686a4bdc2da3298b456a";
    private const string Euros = "569668774bdc2da2298b4568";
    private const string GpCoin = "5d235b4d86f7742e017bc88a";
    private const string Salewa = "544fb45d4bdc2dee738b4568";
    private const string Grizzly = "590c657e86f77412b013051d";
    private const string Ifak = "590c678286f77426c9660122";

    private static ContestDef C(string id, string emoji, string title, string desc, string unit, params string[] keys) => new()
    {
        Id = id, Emoji = emoji, Title = title, Description = desc, Unit = unit, Type = "counter", CounterKeys = keys.ToList()
    };


    /// <summary>Built-in extra contests (1.3.0). Any of these missing from the player's config.json are added in memory at startup,
    /// so updating the DLL alone brings them in. The config file itself is never rewritten. To change one, copy its entry into
    /// config.json "Contests" (an entry with the same Id replaces the built-in one) or set "Enabled": false.</summary>
    public static List<ContestDef> ExtraContests() => new()
    {
        new ContestDef { Id = "rifleman", Emoji = "🪖", Title = "Rifleman", Description = "Most kills with an assault rifle this week. The classic.", Unit = "rifle kills", UnitSingular = "rifle kill", Type = "counter", CounterKeys = new() { "KilledWithAssaultRifle" }, PrizePool = "ammo", Tags = new() { "weapons", "serious" }, Enabled = true },
        new ContestDef { Id = "carbineclub", Emoji = "🧢", Title = "Carbine Club", Description = "Most kills with an assault carbine this week. Short barrels, big egos.", Unit = "carbine kills", UnitSingular = "carbine kill", Type = "counter", CounterKeys = new() { "KilledWithAssaultCarbine" }, PrizePool = "ammo", Tags = new() { "weapons" }, Enabled = true },
        new ContestDef { Id = "snipersnest", Emoji = "🦅", Title = "Sniper's Nest", Description = "Most kills with a sniper rifle this week. Patience is a virtue.", Unit = "sniper kills", UnitSingular = "sniper kill", Type = "counter", CounterKeys = new() { "KilledWithSniperRifle" }, PrizePool = "marksman", Tags = new() { "weapons", "rare" }, Enabled = true },
        new ContestDef { Id = "suppression", Emoji = "🧱", Title = "Suppression Fire", Description = "Most kills with a machine gun this week. Hold the trigger, hope for the best.", Unit = "machine gun kills", UnitSingular = "machine gun kill", Type = "counter", CounterKeys = new() { "KilledWithMachineGun" }, PrizePool = "gear", Tags = new() { "weapons", "rare" }, Enabled = true },
        new ContestDef { Id = "thumper", Emoji = "🎆", Title = "Thumper", Description = "Most kills with a grenade launcher this week. Thump. Thump. Thump.", Unit = "launcher kills", UnitSingular = "launcher kill", Type = "counter", CounterKeys = new() { "KilledWithGrenadeLauncher" }, PrizePool = "grenadier", Tags = new() { "weapons", "silly", "rare" }, Enabled = true },
        new ContestDef { Id = "freshmeat", Emoji = "🥩", Title = "Fresh Meat", Description = "Most kills of level 1-10 players this week. Not your proudest contest.", Unit = "fresh kills", UnitSingular = "fresh kill", Type = "counter", CounterKeys = new() { "KilledLevel0010" }, PrizePool = "comfort", Tags = new() { "combat", "silly" }, Enabled = true },
        new ContestDef { Id = "sweatslayer", Emoji = "🥵", Title = "Sweat Slayer", Description = "Most kills of level 50-70 players this week. Go find the sweats.", Unit = "sweat kills", UnitSingular = "sweat kill", Type = "counter", CounterKeys = new() { "KilledLevel5070" }, PrizePool = "hunter", Tags = new() { "combat" }, Enabled = true },
        new ContestDef { Id = "damagedealer", Emoji = "💢", Title = "Damage Dealer", Description = "Most total damage dealt this week, hit by hit.", Unit = "damage", UnitSingular = "damage", Type = "counter", CounterKeys = new() { "CombatDamage" }, PrizePool = "gear", Tags = new() { "combat", "serious" }, Enabled = true },
        new ContestDef { Id = "sharpshooter", Emoji = "🎯", Title = "Sharpshooter", Description = "Most bullets that actually hit something this week.", Unit = "hits", UnitSingular = "hit", Type = "counter", CounterKeys = new() { "HitCount" }, PrizePool = "marksman", Tags = new() { "combat", "weapons" }, Enabled = true },
        new ContestDef { Id = "medic", Emoji = "🩹", Title = "Medic!", Description = "Most HP healed this week. Easy to farm with a fall or barbed wire, so it ships OFF. Turn it on if you trust your friends.", Unit = "HP healed", UnitSingular = "HP healed", Type = "counter", CounterKeys = new() { "Heal" }, PrizePool = "comfort", Tags = new() { "combat", "silly", "cheesable" }, Enabled = false },
        new ContestDef { Id = "bleedingheart", Emoji = "🩸", Title = "Bleeding Heart", Description = "Most blood lost this week. You are not drinking enough water.", Unit = "blood lost", UnitSingular = "blood lost", Type = "counter", CounterKeys = new() { "BloodLoss" }, PrizePool = "comfort", Tags = new() { "combat", "silly" }, Enabled = true },
        new ContestDef { Id = "punchingbag", Emoji = "🥊", Title = "Human Punching Bag", Description = "Most chest damage taken this week. Chest day, every day.", Unit = "chest damage", UnitSingular = "chest damage", Type = "counter", CounterKeys = new() { "BodyPartDamage", "Chest" }, PrizePool = "comfort", Tags = new() { "combat", "silly" }, Enabled = true },
        new ContestDef { Id = "concussed", Emoji = "😵", Title = "Concussed", Description = "Most concussions this week. Ring ring, who is it? Nobody. Just a brain bleed.", Unit = "concussions", UnitSingular = "concussion", Type = "counter", CounterKeys = new() { "Contusions" }, PrizePool = "comfort", Tags = new() { "combat", "silly" }, Enabled = true },
        new ContestDef { Id = "limbloss", Emoji = "🦴", Title = "Limb Loss", Description = "Most blacked-out limbs this week. Please keep your arms inside the raid.", Unit = "limbs lost", UnitSingular = "limb lost", Type = "counter", CounterKeys = new() { "BodyPartsDestroyed" }, PrizePool = "comfort", Tags = new() { "combat", "silly" }, Enabled = true },
        new ContestDef { Id = "marathon", Emoji = "🏃", Title = "Marathon", Description = "Most steps walked this week. Every raid is leg day.", Unit = "steps", UnitSingular = "step", Type = "counter", CounterKeys = new() { "Pedometer" }, PrizePool = "hideout", Tags = new() { "survival", "movement", "serious" }, Enabled = true },
        new ContestDef { Id = "hydrationhero", Emoji = "🥤", Title = "Hydration Hero", Description = "Most drinks used this week. Stay hydrated, scavs.", Unit = "drinks", UnitSingular = "drink", Type = "counter", CounterKeys = new() { "UsedDrinks" }, PrizePool = "comfort", Tags = new() { "survival", "silly" }, Enabled = true },
        new ContestDef { Id = "guncollector", Emoji = "🔫", Title = "Gun Collector", Description = "Most weapons picked up this week. Every gun deserves a home.", Unit = "weapons", UnitSingular = "weapon", Type = "counter", CounterKeys = new() { "Weapons" }, PrizePool = "gear", Tags = new() { "loot", "weapons" }, Enabled = true },
        new ContestDef { Id = "attachmenthoarder", Emoji = "🔩", Title = "Attachment Hoarder", Description = "Most weapon mods picked up this week. Rails, rails everywhere.", Unit = "mods", UnitSingular = "mod", Type = "counter", CounterKeys = new() { "Mods" }, PrizePool = "gear", Tags = new() { "loot", "weapons" }, Enabled = true },
        new ContestDef { Id = "ammohoarder", Emoji = "📦", Title = "Ammo Hoarder", Description = "Most ammo picked up this week. You can never have enough.", Unit = "ammo", UnitSingular = "ammo", Type = "counter", CounterKeys = new() { "Ammunitions" }, PrizePool = "ammo", Tags = new() { "loot", "ammo" }, Enabled = true },
        new ContestDef { Id = "keymaster", Emoji = "🗝️", Title = "Keymaster", Description = "Most keys picked up this week. Jingle jingle.", Unit = "keys", UnitSingular = "key", Type = "counter", CounterKeys = new() { "Keys" }, PrizePool = "valuables", Tags = new() { "loot" }, Enabled = true },
        new ContestDef { Id = "barterhunter", Emoji = "🧲", Title = "Barter Hunter", Description = "Most barter items picked up this week. Flea market fuel.", Unit = "barter items", UnitSingular = "barter item", Type = "counter", CounterKeys = new() { "BartItems" }, PrizePool = "hideout", Tags = new() { "loot" }, Enabled = true },
        new ContestDef { Id = "geargoblin", Emoji = "🎽", Title = "Gear Goblin", Description = "Most armor, rigs and gear picked up this week. Hoard the drip.", Unit = "gear pieces", UnitSingular = "gear piece", Type = "counter", CounterKeys = new() { "Equipments" }, PrizePool = "gear", Tags = new() { "loot" }, Enabled = true },
        new ContestDef { Id = "snackraider", Emoji = "🍫", Title = "Snack Raider", Description = "Most food and drink picked up this week. Tushonka tycoon.", Unit = "snacks", UnitSingular = "snack", Type = "counter", CounterKeys = new() { "FoodDrinks" }, PrizePool = "comfort", Tags = new() { "loot", "silly" }, Enabled = true },
        new ContestDef { Id = "safecracker", Emoji = "🔐", Title = "Safe Cracker", Description = "Most safes looted this week. Rare, so every one counts.", Unit = "safes", UnitSingular = "safe", Type = "counter", CounterKeys = new() { "SafeLooted" }, PrizePool = "valuables", Tags = new() { "loot", "silly", "rare" }, Enabled = true },
        new ContestDef { Id = "lockpicker", Emoji = "🪛", Title = "Lockpicker", Description = "Most locked containers opened this week. Keys? Where we're going we don't need keys.", Unit = "containers", UnitSingular = "container", Type = "counter", CounterKeys = new() { "LockableContainers" }, PrizePool = "valuables", Tags = new() { "loot", "rare" }, Enabled = true },
    };

    /// <summary>Tags for the original contests, used when their config entry has no Tags.</summary>
    public static readonly Dictionary<string, List<string>> OriginalTags = new()
    {
        ["kills"] = new() { "combat", "serious" },
        ["pmckills"] = new() { "combat", "serious" },
        ["scavkills"] = new() { "combat" },
        ["bosskills"] = new() { "combat" },
        ["headshots"] = new() { "combat" },
        ["extracts"] = new() { "survival" },
        ["looter"] = new() { "loot" },
        ["knife"] = new() { "weapons" },
        ["traps"] = new() { "weapons", "silly", "rare" },
        ["richextract"] = new() { "loot", "serious" },
        ["deathwish"] = new() { "silly" },
        ["raidaddict"] = new() { "survival" },
        ["runthrough"] = new() { "survival" },
        ["triggerhappy"] = new() { "ammo", "weapons" },
        ["grenadier"] = new() { "weapons" },
        ["shotgunsurgeon"] = new() { "weapons" },
        ["spraypray"] = new() { "weapons" },
        ["sidearm"] = new() { "weapons" },
        ["marksman"] = new() { "weapons" },
        ["usechunter"] = new() { "combat" },
        ["bearhunter"] = new() { "combat" },
        ["glasscannon"] = new() { "silly" },
        ["xp"] = new() { "serious" },
        ["longestsurvivor"] = new() { "survival" },
        ["longestshot"] = new() { "weapons" },
        ["rampage"] = new() { "combat" },
        ["speedrunner"] = new() { "survival" },
        ["ratnaward"] = new() { "silly", "survival" }
    };

    public static List<ContestDef> DefaultContests() => new()
    {
        C("kills", "🔫", "Most Kills", "Total kills of anything that moves (and some things that shouldn't).", "kills", "Kills"),
        C("pmckills", "☠️", "PMC Hunter", "Most PMC kills this week.", "PMC kills", "KilledPmc"),
        C("scavkills", "🐀", "Scav Sweeper", "Most Scav kills this week.", "Scav kills", "KilledSavage"),
        C("bosskills", "👑", "Boss Slayer", "Most boss kills this week.", "boss kills", "KilledBoss"),
        C("headshots", "🎯", "Headshot Heroes", "Most headshots this week.", "headshots", "HeadShots"),
        C("extracts", "🚪", "Survivor", "Most successful extractions this week.", "extracts", "ExitStatus", "Survived"),
        C("looter", "🎒", "Body Looter", "Most bodies looted this week.", "bodies", "BodiesLooted"),
        C("knife", "🔪", "Knife Fight", "Most knife kills this week.", "knife kills", "KilledWithKnife"),
        C("traps", "💥", "Trap Victims", "Most kills with tripwires and traps (thanks Dumber Bots).", "trap kills", "KilledWithTripwires"),
        new ContestDef
        {
            Id = "richextract", Emoji = "💰", Title = "Rich Extract",
            Description = "Most roubles of loot carried out alive, anything you didn't bring in (bodies, floors, containers). Die and it all stays in the woods.",
            Unit = "roubles", UnitSingular = "rouble", Type = "value", PrizePool = "valuables", MinScore = 1000
        },
        new ContestDef
        {
            Id = "xp", Emoji = "⭐", Title = "XP Grind", Description = "Most experience gained this week.",
            Unit = "XP", Type = "xp"
        },
    };

    private static Prize P(string name, params (string tpl, int count)[] items) => new()
    {
        Name = name, Items = items.Select(i => new PrizeItem { Tpl = i.tpl, Count = i.count }).ToList()
    };

    public static List<PrizeTier> DefaultWinnerPrizes() => new()
    {
        new PrizeTier { Name = "Common", Weight = 60, Prizes = new()
        {
            P("", (Roubles, 150000)), P("", (Dollars, 400)), P("", (Euros, 350)),
        }},
        new PrizeTier { Name = "Rare", Weight = 30, Prizes = new()
        {
            P("", (GpCoin, 5)), P("", (Grizzly, 2)), P("", (Roubles, 400000)),
        }},
        new PrizeTier { Name = "Jackpot", Weight = 10, Prizes = new()
        {
            P("", (GpCoin, 20)), P("", (Dollars, 3000)), P("", (Roubles, 1000000)),
        }},
    };

    public static List<PrizeTier> DefaultRunnerUpPrizes() => new()
    {
        new PrizeTier { Name = "Consolation", Weight = 100, Prizes = new()
        {
            P("", (Roubles, 50000)), P("", (Dollars, 150)), P("", (Salewa, 1)), P("", (Ifak, 2)),
        }},
    };
}
