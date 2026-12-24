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
    public bool Enabled { get; set; } = true;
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
    public int LeaderboardSize { get; set; } = 5;

    /// <summary>Places that get the winner roll (1) and the runner-up roll (2..N).</summary>
    public int RunnerUpPlaces { get; set; } = 2;

    /// <summary>How many recent winners and all-time names the Hall of Fame message shows.</summary>
    public int HistoryEntries { get; set; } = 10;
    public int HallOfFameSize { get; set; } = 10;

    public int MailDaysToClaim { get; set; } = 30;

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
