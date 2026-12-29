using System.Security.Cryptography;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Match;
using SPTarkov.Server.Core.Models.Spt.Dialog;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services;
using SPTarkov.Server.Core.Services.Ragfair;
using SPTarkov.Server.Core.Services.Commerce;

namespace WeeklyContests.Server;

public sealed class FieldDto
{
    public string Name { get; set; } = "";
    public string Value { get; set; } = "";
}

public sealed class HistoryEntry
{
    public string Week { get; set; } = "";
    public string Emoji { get; set; } = "";
    public string Contest { get; set; } = "";
    public string Winner { get; set; } = "";
    public long Score { get; set; }
    public string Unit { get; set; } = "";
}

/// <summary>Saved between restarts (state.json). Not part of config so edits to config never touch it.</summary>
public sealed class WeekState
{
    public string WeekStartLocal { get; set; } = "";
    public List<string> ContestIds { get; set; } = new();
    public List<string> LastContestIds { get; set; } = new();
    /// <summary>profileId -> contestId -> value at the moment the profile joined this week.</summary>
    public Dictionary<string, Dictionary<string, long>> Baselines { get; set; } = new();

    /// <summary>"raid" contests: contestId -> profileId -> this week's best or running score. Wiped every Monday.</summary>
    public Dictionary<string, Dictionary<string, long>> RaidScores { get; set; } = new();

    /// <summary>Old single-message field, only read once to migrate into MessageIds["current"].</summary>
    public string LeaderboardMessageId { get; set; } = "";
    public string LastBoardHash { get; set; } = "";

    /// <summary>Discord message ids: "history", "results", "current". All three are edited in place forever.</summary>
    public Dictionary<string, string> MessageIds { get; set; } = new();
    public Dictionary<string, string> Hashes { get; set; } = new();

    public string ResultsWeek { get; set; } = "";
    public bool ResultsWereDryRun { get; set; }
    public List<FieldDto> ResultsFields { get; set; } = new();

    public List<HistoryEntry> History { get; set; } = new();
    /// <summary>Nickname -> number of 1st places, all time.</summary>
    public Dictionary<string, int> WinCounts { get; set; } = new();

    /// <summary>profileId -> lifetime roubles of found-in-raid loot carried out alive (grows with every survived raid). Used by "value" contests.</summary>
    public Dictionary<string, long> ExtractValueTotals { get; set; } = new();

    /// <summary>Grand Prize race: profileId -> points and placings since the last monthly payout.</summary>
    public Dictionary<string, MonthRec> Month { get; set; } = new();
    /// <summary>Discord text for the last monthly payout (shown under last week's results).</summary>
    public string GrandText { get; set; } = "";
    public string GrandMonth { get; set; } = "";
    public bool GrandWasDryRun { get; set; }
}

public sealed class MonthRec
{
    public string Name { get; set; } = "";
    public int Points { get; set; }
    public int Firsts { get; set; }
    public int Seconds { get; set; }
    public int Thirds { get; set; }
}

internal sealed record Row(string ProfileId, string Name, long Score);

[Injectable(InjectionType.Singleton)]
public sealed class ContestService(
    ISptLogger<ContestService> logger, SaveServer saveServer, MailSendService mail,
    ItemHelper itemHelper, ModHelper modHelper, RagfairPriceService prices, KitService kits)
{
    private static readonly JsonSerializerOptions ReadOpts = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, PropertyNameCaseInsensitive = true
    };
    private static readonly JsonSerializerOptions WriteOpts = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions DiscordOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _valueLock = new();
    private ContestConfig _cfg = new();
    private WeekState _state = new();
    private string _modPath = "";
    private string _statePath = "";
    private string _finishNowPath = "";
    private string _grandNowPath = "";

    private string? Webhook =>
        string.IsNullOrWhiteSpace(_cfg.DiscordWebhookUrl) || !_cfg.DiscordWebhookUrl.StartsWith("http") ? null : _cfg.DiscordWebhookUrl.TrimEnd('/');

    // ---------------------------------------------------------------- startup

    public bool Initialise()
    {
        _modPath = modHelper.GetAbsolutePathToModFolder(typeof(Plugin).Assembly);
        var cfgDir = System.IO.Path.Combine(_modPath, "config");
        Directory.CreateDirectory(cfgDir);
        var cfgPath = System.IO.Path.Combine(cfgDir, "config.json");
        _statePath = System.IO.Path.Combine(_modPath, "state.json");
        _finishNowPath = System.IO.Path.Combine(_modPath, "finish-now.txt");
        _grandNowPath = System.IO.Path.Combine(_modPath, "grandprize-now.txt");

        if (!File.Exists(cfgPath))
        {
            string? stock = null;
            try
            {
                using var rs = typeof(Plugin).Assembly.GetManifestResourceStream("GoobsGauntlet.default-config.json");
                if (rs != null) { using var sr = new StreamReader(rs); stock = sr.ReadToEnd(); }
            }
            catch { /* fall back to the code defaults below */ }
            File.WriteAllText(cfgPath, stock ?? JsonSerializer.Serialize(new ContestConfig(), WriteOpts));
            logger.Info("[GoobsGauntlet] Wrote a default config.json (DryRun is ON, nothing gets mailed until you turn it off).");
        }
        AddMissingSettings(cfgPath);
        try { _cfg = JsonSerializer.Deserialize<ContestConfig>(File.ReadAllText(cfgPath), ReadOpts) ?? new ContestConfig(); }
        catch (Exception ex) { logger.Error($"[GoobsGauntlet] config.json is broken, mod disabled: {ex.Message}"); return false; }

        if (File.Exists(_statePath))
        {
            try { _state = JsonSerializer.Deserialize<WeekState>(File.ReadAllText(_statePath), ReadOpts) ?? new WeekState(); }
            catch (Exception ex) { logger.Warning($"[GoobsGauntlet] state.json unreadable, starting a fresh week: {ex.Message}"); _state = new WeekState(); }
        }

        MergeExtraContests();
        ValidatePrizes();
        ValidateGoals();
        try { kits.Load(_modPath); kits.Lockdown(); }
        catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Grand Prize setup failed, monthly kit is off: {ex.Message}"); }
        return _cfg.Enabled;
    }


    /// <summary>Older config.json files do not have the tag settings. Adds them (empty = no filter) right under ContestsPerWeek so people see them and never have to edit anything. Makes a one-time backup first.</summary>
    private void AddMissingSettings(string cfgPath)
    {
        try
        {
            var text = File.ReadAllText(cfgPath);
            if (text.Contains("\"OnlyTags\"")) return;
            var rx = new System.Text.RegularExpressions.Regex("(\\r?\\n)([ \\t]*)\"ContestsPerWeek\"[ \\t]*:[ \\t]*(\\d+)(,?)");
            if (!rx.IsMatch(text)) return;
            var bak = cfgPath + ".bak-before-tags";
            if (!File.Exists(bak)) File.Copy(cfgPath, bak);
            var fixedText = rx.Replace(text, m => m.Groups[1].Value + m.Groups[2].Value + "\"ContestsPerWeek\": " + m.Groups[3].Value + "," +
                m.Groups[1].Value + m.Groups[2].Value + "\"OnlyTags\": []," +
                m.Groups[1].Value + m.Groups[2].Value + "\"ExcludeTags\": []" + m.Groups[4].Value, 1);
            JsonDocument.Parse(fixedText).Dispose();
            File.WriteAllText(cfgPath, fixedText);
            logger.Info("[GoobsGauntlet] Added the new OnlyTags / ExcludeTags settings to your config.json (empty = every contest can be picked). Backup: config.json.bak-before-tags");
        }
        catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Could not add the new tag settings to config.json (the mod still works with defaults): {ex.Message}"); }
    }

    /// <summary>Adds the built-in extra contests that the config.json does not have, and fills in tags for the original ones. In memory only.</summary>
    private void MergeExtraContests()
    {
        var have = _cfg.Contests.Select(c => c.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var extra in ContestConfig.ExtraContests())
            if (have.Add(extra.Id)) { _cfg.Contests.Add(extra); added++; }
        foreach (var c in _cfg.Contests)
            if (c.Tags.Count == 0 && ContestConfig.OriginalTags.TryGetValue(c.Id, out var tags)) c.Tags = tags.ToList();
        if (added > 0) logger.Info($"[GoobsGauntlet] Added {added} built-in contest(s) that are not in your config.json. Set \"Enabled\": false or use ExcludeTags to turn any off.");
    }

    private bool TagAllowed(ContestDef c)
    {
        var only = _cfg.OnlyTags.Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
        var skip = _cfg.ExcludeTags.Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
        bool Has(string t) => c.Tags.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase));
        if (only.Count > 0 && !only.Any(Has)) return false;
        if (skip.Any(Has)) return false;
        return true;
    }

    public int PollMinutes => Math.Max(1, _cfg.PollMinutes);

    private void ValidatePrizes()
    {
        if (!_cfg.PrizePools.ContainsKey("default"))
            logger.Warning("[GoobsGauntlet] No \"default\" prize pool in config, contests without their own pool will give nothing.");

        foreach (var (listName, list) in _cfg.ItemLists)
        {
            var before = list.Count;
            list.RemoveAll(t => !ItemExists(t));
            if (list.Count != before)
                logger.Warning($"[GoobsGauntlet] Item list '{listName}': {before - list.Count} unknown item id(s) were dropped ({list.Count} left).");
        }

        foreach (var (poolName, pool) in _cfg.PrizePools)
            foreach (var tiers in new[] { pool.Winner, pool.RunnerUp })
                foreach (var tier in tiers)
                    tier.Prizes.RemoveAll(p =>
                    {
                        var bad = (p.Items.Count == 0 && p.Picks.Count == 0)
                            || p.Items.Any(i => !ItemExists(i.Tpl) || i.Count < 1)
                            || p.Picks.Any(k => k.Picks < 1 || !_cfg.ItemLists.TryGetValue(k.List, out var l) || l.Count == 0);
                        if (bad) logger.Warning($"[GoobsGauntlet] Pool '{poolName}' tier '{tier.Name}': a prize has an unknown item id, bad count or missing item list and was ignored.");
                        return bad;
                    });

        foreach (var c in _cfg.Contests)
            if (!_cfg.PrizePools.ContainsKey(c.PrizePool))
                logger.Warning($"[GoobsGauntlet] Contest '{c.Id}' uses prize pool '{c.PrizePool}' which does not exist, falling back to 'default'.");

        logger.Info($"[GoobsGauntlet] Prize pools ready: {string.Join(", ", _cfg.PrizePools.Select(p => $"{p.Key} ({p.Value.Winner.Sum(t => t.Prizes.Count)} winner / {p.Value.RunnerUp.Sum(t => t.Prizes.Count)} runner-up prizes)"))}; {_cfg.ItemLists.Count} item lists, {_cfg.ItemLists.Sum(l => l.Value.Count)} items.");
    }

    // ---------------------------------------------------------------- community goals

    private bool GoalsOn => _cfg.CommunityGoals.Enabled;

    private static bool Summable(ContestDef c) =>
        !c.LowerIsBetter && (!c.Type.Equals("raid", StringComparison.OrdinalIgnoreCase) || c.Metric.Equals("pacifist", StringComparison.OrdinalIgnoreCase));

    private GoalDef? GoalFor(ContestDef c) =>
        GoalsOn ? _cfg.CommunityGoals.Goals.FirstOrDefault(g => g.ContestId == c.Id && g.Tiers.Count > 0) : null;

    private void ValidateGoals()
    {
        var cg = _cfg.CommunityGoals;
        if (!cg.Enabled) return;
        if (!new[] { "skip", "clamp" }.Contains(_cfg.OverCap.ToLowerInvariant()))
            logger.Warning($"[GoobsGauntlet] OverCap '{_cfg.OverCap}' is not 'skip' or 'clamp', using 'skip'.");

        cg.Goals.RemoveAll(g =>
        {
            var c = _cfg.Contests.FirstOrDefault(x => x.Id == g.ContestId);
            if (c == null) { logger.Warning($"[GoobsGauntlet] Community goal for unknown contest '{g.ContestId}' ignored."); return true; }
            if (!Summable(c)) { logger.Warning($"[GoobsGauntlet] Community goal for '{c.Id}' ignored: that contest can't be added up across players (best-of or fastest-time)."); return true; }
            g.Tiers.RemoveAll(t =>
            {
                var p = t.Prize;
                var bad = t.Target < 1 || (p.Items.Count == 0 && p.Picks.Count == 0)
                    || p.Items.Any(i => !ItemExists(i.Tpl) || i.Count < 1)
                    || p.Picks.Any(k => k.Picks < 1 || !_cfg.ItemLists.TryGetValue(k.List, out var l) || l.Count == 0);
                if (bad) logger.Warning($"[GoobsGauntlet] Community goal '{g.ContestId}' tier '{t.Name}' has a bad target or prize and was ignored.");
                return bad;
            });
            g.Tiers = g.Tiers.OrderBy(t => t.Target).ToList();
            return g.Tiers.Count == 0;
        });
        logger.Info($"[GoobsGauntlet] Community goals ON for: {string.Join(", ", cg.Goals.Select(g => g.ContestId))}. Leaderboard prizes {(cg.LeaderboardPrizes ? "still rolled" : "OFF for those contests")}.");
    }

    private string GoalPrizeLabel(Prize p)
    {
        var fixedText = p.Items.Count > 0 ? PrizeText(new Prize { Items = p.Items }, p.Items) : "";
        if (!string.IsNullOrWhiteSpace(p.Name)) return p.Name;
        return p.Picks.Count == 0 ? fixedText : string.IsNullOrEmpty(fixedText) ? "mystery loot" : fixedText + " + mystery loot";
    }

    private static string Bar(double frac)
    {
        var n = (int)Math.Round(Math.Clamp(frac, 0, 1) * 10);
        return new string('▰', n) + new string('▱', 10 - n);
    }

    /// <summary>Pays every reached tier to everyone who contributed. Returns the Discord text for that goal.</summary>
    private string PayGoal(GoalDef g, ContestDef c, List<Row> rows)
    {
        var cg = _cfg.CommunityGoals;
        var who = rows.Where(r => r.Score >= Math.Max(1, cg.MinContribution)).ToList();
        var total = rows.Sum(r => r.Score);
        var reached = g.Tiers.Where(t => total >= t.Target).ToList();
        var lines = new List<string> { $"🤝 **Server goal**: {total:N0} {Units(c, total)} from {who.Count} player{(who.Count == 1 ? "" : "s")}" };
        foreach (var t in g.Tiers)
        {
            if (!reached.Contains(t)) { lines.Add($"❌ {t.Name} ({t.Target:N0}) - missed"); continue; }
            var sent = 0;
            foreach (var r in who)
            {
                var drawn = Resolve(t.Prize);
                var prizeText = string.IsNullOrWhiteSpace(t.Prize.Name) ? PrizeText(t.Prize, drawn) : t.Prize.Name;
                if (SendGoalPrize(r, c, t, total, drawn, prizeText)) sent++;
            }
            lines.Add($"✅ {t.Name} ({t.Target:N0}) -> 🎁 {GoalPrizeLabel(t.Prize)}{(_cfg.DryRun ? " _(dry run)_" : sent == who.Count ? "" : " _(some mail failed, see server log)_")}");
            logger.Info($"[GoobsGauntlet] Community goal {c.Title}: {t.Name} reached ({total}/{t.Target}), {who.Count} contributor(s){(_cfg.DryRun ? " [dry run, not mailed]" : $", {sent} mailed")}");
        }
        if (reached.Count == 0) logger.Info($"[GoobsGauntlet] Community goal {c.Title}: no tier reached ({total}/{g.Tiers[0].Target}).");
        return string.Join("\n", lines);
    }

    private bool SendGoalPrize(Row row, ContestDef c, GoalTier t, long total, List<PrizeItem> drawn, string prizeText)
    {
        if (_cfg.DryRun) return false;
        try
        {
            var items = BuildItems(drawn);
            var text = _cfg.CommunityGoals.Message.Replace("{name}", row.Name).Replace("{contest}", c.Title).Replace("{tier}", t.Name)
                .Replace("{total}", total.ToString("N0")).Replace("{unit}", Units(c, total)).Replace("{prize}", prizeText);
            text = MailSafe(text);
            mail.SendSystemMessageToPlayer(new MongoId(row.ProfileId), text, items,
                (long)TimeSpan.FromDays(Math.Max(1, _cfg.MailDaysToClaim)).TotalSeconds, new List<ProfileChangeEvent>());
            return true;
        }
        catch (Exception ex)
        {
            logger.Error($"[GoobsGauntlet] Could not mail the community goal prize to {row.Name}: {ex.Message}");
            return false;
        }
    }

    private string GoalProgress(GoalDef g, ContestDef c, List<Row> rows)
    {
        var total = rows.Sum(r => r.Score);
        var next = g.Tiers.FirstOrDefault(t => total < t.Target);
        var lines = new List<string>();
        var prev = 0L;
        foreach (var t in g.Tiers)
        {
            if (total >= t.Target) lines.Add($"✅ **{t.Name}** ({t.Target:N0}) - {GoalPrizeLabel(t.Prize)}");
            else if (t == next) lines.Add($"{Bar((double)(total - prev) / (t.Target - prev))} **{t.Name}** ({total:N0} / {t.Target:N0}) - {GoalPrizeLabel(t.Prize)}");
            else lines.Add($"🔒 **{t.Name}** ({t.Target:N0}) - {GoalPrizeLabel(t.Prize)}");
            if (total >= t.Target) prev = t.Target; else if (t == next) prev = t.Target;
        }
        var contributors = rows.Count(r => r.Score >= Math.Max(1, _cfg.CommunityGoals.MinContribution));
        return $"**{total:N0}** {Units(c, total)} so far from {contributors} player{(contributors == 1 ? "" : "s")}. Everyone who contributes shares every tier we reach.\n{string.Join("\n", lines)}";
    }

    /// <summary>Turns a prize into the concrete items to give: the fixed ones plus fresh random draws.</summary>
    private List<PrizeItem> Resolve(Prize p)
    {
        var res = p.Items.Select(i => new PrizeItem { Tpl = i.Tpl, Count = i.Count, FoundInRaid = i.FoundInRaid }).ToList();
        foreach (var pick in p.Picks)
        {
            if (!_cfg.ItemLists.TryGetValue(pick.List, out var list) || list.Count == 0) continue;
            var chosen = list.Where(t => res.All(r => r.Tpl != t)).OrderBy(_ => Random.Shared.Next()).Take(Math.Max(1, pick.Picks));
            foreach (var t in chosen)
            {
                var n = pick.CountMax > pick.Count ? Random.Shared.Next(pick.Count, pick.CountMax + 1) : pick.Count;
                res.Add(new PrizeItem { Tpl = t, Count = Math.Max(1, n), FoundInRaid = pick.FoundInRaid });
            }
        }
        return res;
    }

    private PrizePool PoolFor(ContestDef c) =>
        _cfg.PrizePools.TryGetValue(c.PrizePool, out var p) ? p
        : _cfg.PrizePools.TryGetValue("default", out var d) ? d : new PrizePool();

    private static string Units(ContestDef c, long n) =>
        n == 1 && !string.IsNullOrEmpty(c.UnitSingular) ? c.UnitSingular : c.Unit;

    private bool ItemExists(string tpl)
    {
        try { return itemHelper.GetItem(new MongoId(tpl)).Key; }
        catch { return false; }
    }

    // ---------------------------------------------------------------- main tick

    public async Task TickAsync()
    {
        await _gate.WaitAsync();
        try
        {
            var profiles = saveServer.GetProfiles();
            if (profiles == null || profiles.Count == 0) return;

            try { kits.Lockdown(); } catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Kit lockdown failed: {ex.Message}"); }

            var now = DateTime.Now;
            var weekStart = WeekStartFor(now);

            if (string.IsNullOrEmpty(_state.WeekStartLocal) || _state.ContestIds.Count == 0)
            {
                StartNewWeek(weekStart, profiles);
                logger.Info($"[GoobsGauntlet] First week started. Contests: {string.Join(", ", ActiveContests().Select(c => c.Title))}");
                await PublishAllAsync(profiles);
                SaveState();
                return;
            }

            var finishNow = File.Exists(_finishNowPath);
            var stateWeek = DateTime.Parse(_state.WeekStartLocal, null, System.Globalization.DateTimeStyles.RoundtripKind);
            if (finishNow || weekStart > stateWeek)
            {
                if (finishNow) { try { File.Delete(_finishNowPath); } catch { /* ignore */ } logger.Info("[GoobsGauntlet] finish-now.txt found, ending the week early."); }
                await FinishWeekAsync(profiles, stateWeek);
                StartNewWeek(finishNow ? DateTime.Now : weekStart, profiles);
                logger.Info($"[GoobsGauntlet] New week. Contests: {string.Join(", ", ActiveContests().Select(c => c.Title))}");
            }

            if (File.Exists(_grandNowPath))
            {
                try { File.Delete(_grandNowPath); } catch { /* ignore */ }
                logger.Info("[GoobsGauntlet] grandprize-now.txt found, paying out the Grand Prize now.");
                PayGrandPrize(DateTime.Now.ToString("MMMM"));
            }

            EnrolNewProfiles(profiles);
            await PublishAllAsync(profiles);
            SaveState();
        }
        finally { _gate.Release(); }
    }

    private DateTime WeekStartFor(DateTime now)
    {
        var day = Enum.TryParse<DayOfWeek>(_cfg.ResetDay, true, out var d) ? d : DayOfWeek.Monday;
        var hour = Math.Clamp(_cfg.ResetHour, 0, 23);
        var start = now.Date.AddHours(hour).AddDays(-(((int)now.DayOfWeek - (int)day + 7) % 7));
        if (start > now) start = start.AddDays(-7);
        return start;
    }

    private DateTime NextReset => WeekStartFor(DateTime.Now).AddDays(7);

    private List<ContestDef> ActiveContests() =>
        _state.ContestIds.Select(id => _cfg.Contests.FirstOrDefault(c => c.Id == id)).Where(c => c != null).Select(c => c!).ToList();

    // ---------------------------------------------------------------- week start / enrol

    private void StartNewWeek(DateTime weekStart, Dictionary<MongoId, SPTarkov.Server.Core.Models.Eft.Profile.SptProfile> profiles)
    {
        var pool = _cfg.Contests.Where(c => c.Enabled && TagAllowed(c)).ToList();
        if (pool.Count == 0)
        {
            logger.Warning("[GoobsGauntlet] OnlyTags / ExcludeTags leave no contest to pick, ignoring the tag filters this week.");
            pool = _cfg.Contests.Where(c => c.Enabled).ToList();
        }
        var fresh = pool.Where(c => !_state.LastContestIds.Contains(c.Id)).ToList();
        var source = fresh.Count >= _cfg.ContestsPerWeek ? fresh : pool;
        var picked = source.OrderBy(_ => Random.Shared.Next()).Take(Math.Max(1, _cfg.ContestsPerWeek)).Select(c => c.Id).ToList();

        _state.LastContestIds = picked.ToList();
        _state.ContestIds = picked;
        _state.WeekStartLocal = weekStart.ToString("o");
        _state.Baselines = new();
        lock (_valueLock) _state.RaidScores = new();
        _state.Hashes.Remove("current");
        EnrolNewProfiles(profiles);
        SaveState();
    }

    private void EnrolNewProfiles(Dictionary<MongoId, SPTarkov.Server.Core.Models.Eft.Profile.SptProfile> profiles)
    {
        var contests = ActiveContests();
        foreach (var (id, prof) in profiles)
        {
            var key = id.ToString();
            if (!IsEligible(prof, out _)) continue;
            if (!_state.Baselines.TryGetValue(key, out var bl)) { bl = new(); _state.Baselines[key] = bl; }
            foreach (var c in contests)
            {
                var cur = c.Type.Equals("raid", StringComparison.OrdinalIgnoreCase) ? 0 : ReadScore(key, prof, c);
                if (!bl.ContainsKey(c.Id) || cur < bl[c.Id]) bl[c.Id] = cur; // joined late, or profile was reset
            }
        }
    }

    // ---------------------------------------------------------------- raid value tracking ("value" contests)

    /// <summary>
    /// Called by the raid-end patch. If the player survived, adds the flea value of every found-in-raid item they carried out
    /// to their running total. Gear they brought in is not found-in-raid, so it never counts.
    /// </summary>
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, HashSet<string>> _preRaid = new();

    /// <summary>Called just before the server applies the raid result: remembers every item id the profile owned going in.</summary>
    public void SnapshotBeforeRaid(MongoId sessionId, EndLocalRaidRequestData request)
    {
        try
        {
            var key = sessionId.ToString();
            var prof = saveServer.GetProfile(sessionId);
            var scav = string.Equals(request?.Results?.Profile?.Info?.Side?.ToString(), "Savage", StringComparison.OrdinalIgnoreCase);
            var chr = scav ? prof?.CharacterData?.ScavData : prof?.CharacterData?.PmcData;
            var ids = chr?.Inventory?.Items?.Select(i => i.Id.ToString()).ToHashSet();
            if (ids != null && ids.Count > 0) _preRaid[key] = ids; else _preRaid.TryRemove(key, out _);
        }
        catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Could not snapshot the pre-raid inventory: {ex.Message}"); }
    }

    /// <summary>True when the finished raid was played as a scav ("Savage" side).</summary>
    private static bool IsScavRaid(EndLocalRaidRequestData request) =>
        string.Equals(request?.Results?.Profile?.Info?.Side?.ToString(), "Savage", StringComparison.OrdinalIgnoreCase);

    public void RecordRaid(MongoId sessionId, EndLocalRaidRequestData request)
    {
        try
        {
            var res = request?.Results;
            if (res == null) return;
            if (!_cfg.CountScavRaids && IsScavRaid(request))
            {
                _preRaid.TryRemove(sessionId.ToString(), out _);
                logger.Info("[GoobsGauntlet] That was a scav raid, so it does not count (CountScavRaids is off).");
                return;
            }
            RecordRaidMetrics(sessionId, request);
            if (!string.Equals(res.Result?.ToString(), "Survived", StringComparison.OrdinalIgnoreCase)) return;
            var items = res.Profile?.Inventory?.Items;
            if (items == null || items.Count == 0) return;

            _preRaid.TryRemove(sessionId.ToString(), out var pre);
            double total = 0;
            var counted = new List<(string Tpl, double Value)>();
            foreach (var it in items)
            {
                // Rule: anything carried out that was not in the inventory when the raid started counts (body loot, ground loot, containers).
                // If no snapshot exists, fall back to the game's own found-in-raid tag.
                if (it == null) continue;
                if (pre != null ? pre.Contains(it.Id.ToString()) : it.Upd?.SpawnedInSession != true) continue;
                var count = Math.Max(1d, it.Upd?.StackObjectsCount ?? 1d);
                var v = PriceOf(it.Template) * count;
                total += v;
                counted.Add((it.Template.ToString(), v));
            }
            var value = (long)Math.Round(total);
            if (value <= 0) return;

            var key = sessionId.ToString();
            string name = res.Profile?.Info?.Nickname ?? key;
            lock (_valueLock)
                _state.ExtractValueTotals[key] = _state.ExtractValueTotals.GetValueOrDefault(key) + value;
            SaveState();
            logger.Info($"[GoobsGauntlet] {name} extracted {value:N0} roubles of loot (everything carried out that they did not bring in).");
            var top = counted.OrderByDescending(x => x.Value).Take(3)
                .Select(x => { string n; try { n = itemHelper.GetItemName(new MongoId(x.Tpl)); } catch { n = ""; } return $"{(string.IsNullOrEmpty(n) ? x.Tpl : n)} ({x.Value:N0})"; });
            logger.Info($"[GoobsGauntlet] Top counted items ({counted.Count} looted items in total): {string.Join(", ", top)}");
        }
        catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Could not value the raid loot: {ex.Message}"); }
    }

    /// <summary>Feeds the "raid" contests (longest shot, rampage, fastest extract, pacifist) from one finished raid.</summary>
    private void RecordRaidMetrics(MongoId sessionId, EndLocalRaidRequestData request)
    {
        try
        {
            var res = request.Results;
            var contests = ActiveContests().Where(c => c.Type.Equals("raid", StringComparison.OrdinalIgnoreCase)).ToList();
            if (contests.Count == 0) return;
            var key = sessionId.ToString();
            var survived = string.Equals(res.Result?.ToString(), "Survived", StringComparison.OrdinalIgnoreCase);
            var victims = res.Profile?.Stats?.Eft?.Victims?.ToList() ?? new();
            var seconds = (long)Math.Round(res.PlayTime ?? 0);
            var changed = false;
            lock (_valueLock)
            {
                foreach (var c in contests)
                {
                    if (!_state.RaidScores.TryGetValue(c.Id, out var board)) { board = new(); _state.RaidScores[c.Id] = board; }
                    var old = board.GetValueOrDefault(key);
                    long now = old;
                    switch ((c.Metric ?? "").ToLowerInvariant())
                    {
                        case "longestshot":
                            var best = victims.Select(v => (long)Math.Round(v.Distance ?? 0)).DefaultIfEmpty(0).Max();
                            if (best > old) now = best;
                            break;
                        case "rampage":
                            if (victims.Count > old) now = victims.Count;
                            break;
                        case "fastextract":
                            if (survived && seconds >= Math.Max(1, c.MinRaidSeconds) && (old == 0 || seconds < old)) now = seconds;
                            break;
                        case "pacifist":
                            if (survived && victims.Count == 0 && seconds >= Math.Max(1, c.MinRaidSeconds)) now = old + 1;
                            break;
                    }
                    if (now != old) { board[key] = now; changed = true; logger.Info($"[GoobsGauntlet] {c.Title}: {key} is now at {now:N0} {c.Unit}."); }
                }
            }
            if (changed) SaveState();
        }
        catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Could not read the raid metrics: {ex.Message}"); }
    }

    private double PriceOf(MongoId tpl)
    {
        try
        {
            var p = prices.GetFleaPriceForItem(tpl);
            if (p > 0) return p;
        }
        catch { /* fall through */ }
        try { return itemHelper.GetItemPrice(tpl) ?? 0; } catch { return 0; }
    }

    // ---------------------------------------------------------------- reading stats

    private bool IsEligible(SPTarkov.Server.Core.Models.Eft.Profile.SptProfile prof, out string name)
    {
        name = prof?.CharacterData?.PmcData?.Info?.Nickname ?? "";
        if (string.IsNullOrWhiteSpace(name)) return false;
        var n = name;
        return !_cfg.ExcludeNicknames.Any(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase));
    }

    private long ReadScore(string profileId, SPTarkov.Server.Core.Models.Eft.Profile.SptProfile prof, ContestDef c)
    {
        if (c.Type.Equals("value", StringComparison.OrdinalIgnoreCase))
            lock (_valueLock) return _state.ExtractValueTotals.GetValueOrDefault(profileId);
        if (c.Type.Equals("raid", StringComparison.OrdinalIgnoreCase))
            lock (_valueLock) return _state.RaidScores.TryGetValue(c.Id, out var rb) ? rb.GetValueOrDefault(profileId) : 0;
        var pmc = prof?.CharacterData?.PmcData;
        if (pmc == null) return 0;
        if (c.Type.Equals("xp", StringComparison.OrdinalIgnoreCase)) return pmc.Info?.Experience ?? 0;

        var items = pmc.Stats?.Eft?.OverallCounters?.Items;
        if (items == null || c.CounterKeys.Count == 0) return 0;
        var want = c.CounterKeys;
        // among entries holding all wanted tokens, take the one with the fewest tokens (the most specific match)
        var best = items
            .Where(i => i.Key != null && want.All(w => i.Key.Any(k => string.Equals(k, w, StringComparison.OrdinalIgnoreCase))))
            .OrderBy(i => i.Key!.Count)
            .FirstOrDefault();
        var raw = best?.Value ?? 0;
        return c.ScoreDivisor > 1 ? (long)(raw / c.ScoreDivisor) : (long)raw;
    }

    private readonly HashSet<string> _capLogged = new();

    private List<Row> Standings(Dictionary<MongoId, SPTarkov.Server.Core.Models.Eft.Profile.SptProfile> profiles, ContestDef c)
    {
        var rows = new List<Row>();
        foreach (var (id, prof) in profiles)
        {
            var key = id.ToString();
            if (!IsEligible(prof, out var name)) continue;
            if (!_state.Baselines.TryGetValue(key, out var bl) || !bl.TryGetValue(c.Id, out var b)) continue;
            var delta = ReadScore(key, prof, c) - b;
            if (delta <= 0) continue;
            if (c.MaxScore > 0 && !c.LowerIsBetter && delta > c.MaxScore)
            {
                var clamp = _cfg.OverCap.Equals("clamp", StringComparison.OrdinalIgnoreCase);
                if (_capLogged.Add(key + "|" + c.Id + "|" + _state.WeekStartLocal))
                    logger.Warning($"[GoobsGauntlet] Over the cap: {name} has {delta:N0} {Units(c, delta)} in {c.Title} (cap {c.MaxScore:N0}). {(clamp ? "Counted as the cap." : "Ignored in this contest this week.")}");
                if (!clamp) continue;
                delta = c.MaxScore;
            }
            rows.Add(new Row(key, name, delta));
        }
        return (c.LowerIsBetter ? rows.OrderBy(r => r.Score) : rows.OrderByDescending(r => r.Score))
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // ---------------------------------------------------------------- finishing a week

    private async Task FinishWeekAsync(Dictionary<MongoId, SPTarkov.Server.Core.Models.Eft.Profile.SptProfile> profiles, DateTime weekStart)
    {
        var weekLabel = weekStart.ToString("MMM d");
        var fields = new List<FieldDto>();
        foreach (var c in ActiveContests())
        {
            var lines = new List<string>();
            var all = Standings(profiles, c);
            var rows = all.Where(r => r.Score >= c.MinScore).ToList();
            var goal = GoalFor(c);
            var goalOnly = goal != null && !_cfg.CommunityGoals.LeaderboardPrizes;
            string? goalText = null;
            if (goal != null)
            {
                try { goalText = PayGoal(goal, c, all); }
                catch (Exception ex) { logger.Error($"[GoobsGauntlet] Community goal for {c.Title} failed: {ex.Message}"); }
            }
            if (goalOnly)
            {
                // goal-only contest: show the top contributors, roll nothing for them
                lines.Add("**Top contributors**");
                for (var k = 0; k < Math.Min(3, all.Count); k++)
                    lines.Add($"{Medal(k)} {Esc(all[k].Name)} - {all[k].Score:N0} {Units(c, all[k].Score)}");
            }
            else if (rows.Count == 0) lines.Add("_Nobody scored. The prize pool stays in the vault._");
            else
            {
                var winner = rows[0];
                _state.History.Insert(0, new HistoryEntry { Week = weekLabel, Emoji = c.Emoji, Contest = c.Title, Winner = winner.Name, Score = winner.Score, Unit = Units(c, winner.Score) });
                _state.WinCounts[winner.Name] = _state.WinCounts.GetValueOrDefault(winner.Name) + 1;

                var places = 1 + Math.Max(0, _cfg.RunnerUpPlaces);
                for (var i = 0; i < Math.Min(places, rows.Count); i++)
                {
                    var row = rows[i];
                    var place = i + 1;
                    TallyPlace(row, place);
                    var pool = PoolFor(c);
                    var tiers = place == 1 ? pool.Winner : pool.RunnerUp;
                    var rolled = Roll(tiers, out var tier);
                    var medal = place switch { 1 => "🥇", 2 => "🥈", 3 => "🥉", _ => $"#{place}" };
                    if (rolled == null || tier == null) { lines.Add($"{medal} **{Esc(row.Name)}** - {row.Score:N0} {Units(c, row.Score)}"); continue; }

                    var drawn = Resolve(rolled);
                    var prizeText = PrizeText(rolled, drawn);
                    var sent = SendPrize(row, c, place, drawn, prizeText);
                    lines.Add($"{medal} **{Esc(row.Name)}** - {row.Score:N0} {Units(c, row.Score)}");
                    lines.Add($"> 🎁 **{tier.Name}**: {prizeText}{(sent ? "" : _cfg.DryRun ? " _(dry run)_" : " _(mail failed, see server log)_")}");
                    logger.Info($"[GoobsGauntlet] {c.Title} #{place}: {row.Name} ({row.Score}) rolled {tier.Name}: {prizeText}{(sent ? "" : _cfg.DryRun ? " [dry run, not mailed]" : " [MAIL FAILED]")}");
                }
            }
            if (goalText != null) lines.Add("\n" + goalText);
            fields.Add(new FieldDto { Name = $"{c.Emoji} {c.Title}", Value = Trunc($"{c.Description}\n{string.Join("\n", lines)}", 1024) });
        }

        // monthly Grand Prize: pays out when the next week starts in a different month
        if (kits.Config.Enabled && weekStart.AddDays(7).Month != weekStart.Month)
            PayGrandPrize(weekStart.ToString("MMMM"));

        var keep = Math.Max(1, _cfg.HistoryEntries);
        if (_state.History.Count > keep * 4) _state.History = _state.History.Take(keep * 4).ToList();
        _state.ResultsWeek = weekLabel;
        _state.ResultsWereDryRun = _cfg.DryRun;
        _state.ResultsFields = fields;
        await Task.CompletedTask;
    }

    private static Prize? Roll(List<PrizeTier> tiers, out PrizeTier? tier)
    {
        tier = null;
        var usable = tiers.Where(t => t.Weight > 0 && t.Prizes.Count > 0).ToList();
        if (usable.Count == 0) return null;
        var total = usable.Sum(t => t.Weight);
        var r = Random.Shared.Next(total);
        foreach (var t in usable)
        {
            if (r < t.Weight) { tier = t; return t.Prizes[Random.Shared.Next(t.Prizes.Count)]; }
            r -= t.Weight;
        }
        tier = usable[^1];
        return tier.Prizes[Random.Shared.Next(tier.Prizes.Count)];
    }

    private string PrizeText(Prize p, List<PrizeItem> items)
    {
        if (!string.IsNullOrWhiteSpace(p.Name)) return p.Name;
        return string.Join(", ", items.Select(i =>
        {
            string n;
            try { n = itemHelper.GetItemName(new MongoId(i.Tpl)); } catch { n = ""; }
            return $"{i.Count:N0}x {(string.IsNullOrWhiteSpace(n) ? i.Tpl : n)}";
        }));
    }

    private bool SendPrize(Row row, ContestDef c, int place, List<PrizeItem> drawn, string prizeText)
    {
        if (_cfg.DryRun) return false;
        try
        {
            var items = BuildItems(drawn);
            var template = place == 1 ? _cfg.WinnerMessage : _cfg.RunnerUpMessage;
            var text = template.Replace("{name}", row.Name).Replace("{contest}", c.Title).Replace("{place}", place.ToString())
                .Replace("{score}", row.Score.ToString()).Replace("{unit}", Units(c, row.Score)).Replace("{prize}", prizeText);
            text = MailSafe(text);
            mail.SendSystemMessageToPlayer(new MongoId(row.ProfileId), text, items,
                (long)TimeSpan.FromDays(Math.Max(1, _cfg.MailDaysToClaim)).TotalSeconds, new List<ProfileChangeEvent>());
            return true;
        }
        catch (Exception ex)
        {
            logger.Error($"[GoobsGauntlet] Could not mail the prize to {row.Name}: {ex.Message}");
            return false;
        }
    }

    private List<Item> BuildItems(List<PrizeItem> drawn)
    {
        var list = new List<Item>();
        foreach (var pi in drawn)
        {
            var tplId = new MongoId(pi.Tpl);
            var found = itemHelper.GetItem(tplId);
            var stackMax = Math.Max(1, found.Value?.Properties?.StackMaxSize ?? 1);
            var left = pi.Count;
            while (left > 0)
            {
                var chunk = Math.Min(left, stackMax);
                var upd = (found.Key && found.Value != null ? itemHelper.GenerateUpdForItem(found.Value) : null) ?? new Upd();
                if (stackMax > 1) upd.StackObjectsCount = chunk;
                if (pi.FoundInRaid) upd.SpawnedInSession = true;
                list.Add(new Item { Id = NewId(), Template = tplId, Upd = upd });
                left -= chunk;
            }
        }
        return list;
    }

    // ---------------------------------------------------------------- monthly Grand Prize

    /// <summary>Called for every top finisher of a weekly contest: 1st/2nd/3rd earn points toward the monthly kit.</summary>
    private void TallyPlace(Row row, int place)
    {
        var g = kits.Config;
        if (!g.Enabled || place < 1 || place > g.PointsPerPlace.Count) return;
        if (!_state.Month.TryGetValue(row.ProfileId, out var m)) _state.Month[row.ProfileId] = m = new MonthRec();
        m.Name = row.Name;
        m.Points += g.PointsPerPlace[place - 1];
        if (place == 1) m.Firsts++; else if (place == 2) m.Seconds++; else if (place == 3) m.Thirds++;
    }

    /// <summary>Points, then most 1st places, then most 2nd places. A real tie after that is settled by coin flip at payout.</summary>
    private List<KeyValuePair<string, MonthRec>> MonthRanking(bool coinFlip)
    {
        var q = _state.Month.Where(kv => kv.Value.Points >= Math.Max(1, kits.Config.MinPoints))
            .OrderByDescending(kv => kv.Value.Points).ThenByDescending(kv => kv.Value.Firsts).ThenByDescending(kv => kv.Value.Seconds);
        return (coinFlip ? q.ThenBy(_ => Random.Shared.Next()) : q.ThenBy(kv => kv.Value.Name, StringComparer.OrdinalIgnoreCase)).ToList();
    }

    private void PayGrandPrize(string monthLabel)
    {
        var g = kits.Config;
        var ranking = MonthRanking(true);
        var lines = new List<string>();
        var winners = Math.Max(1, g.Winners);

        if (ranking.Count == 0)
            lines.Add("_Nobody earned any points this month. The kits stay in the vault._");
        else if (g.Kits.Count == 0)
            logger.Warning("[GoobsGauntlet] Grand Prize: no valid kits, nothing sent.");
        else
        {
            for (var i = 0; i < Math.Min(winners, ranking.Count); i++)
            {
                var (pid, rec) = (ranking[i].Key, ranking[i].Value);
                var place = i + 1;
                var kit = kits.KitForPlace(place);
                if (kit == null) continue;
                var medal = place switch { 1 => "🥇", 2 => "🥈", 3 => "🥉", _ => $"#{place}" };
                var sent = false;
                try
                {
                    if (!_cfg.DryRun)
                    {
                        var items = kits.Build(kit);
                        var text = g.Message.Replace("{name}", rec.Name).Replace("{month}", monthLabel)
                            .Replace("{place}", place.ToString()).Replace("{points}", rec.Points.ToString());
                        text = MailSafe(text);
                        mail.SendSystemMessageToPlayer(new MongoId(pid), text, items,
                            (long)TimeSpan.FromDays(Math.Max(1, _cfg.MailDaysToClaim)).TotalSeconds, new List<ProfileChangeEvent>());
                        sent = true;
                    }
                }
                catch (Exception ex) { logger.Error($"[GoobsGauntlet] Could not mail the Grand Prize kit to {rec.Name}: {ex.Message}"); }

                lines.Add($"{medal} **{Esc(rec.Name)}** - {rec.Points} pts ({rec.Firsts}x 1st) -> 🎁 **{kit.Name}**{(sent ? "" : _cfg.DryRun ? " _(dry run)_" : " _(mail failed, see server log)_")}");
                logger.Info($"[GoobsGauntlet] Grand Prize {monthLabel} #{place}: {rec.Name} ({rec.Points} pts) -> {kit.Name}{(sent ? "" : _cfg.DryRun ? " [dry run, not mailed]" : " [MAIL FAILED]")}");
            }
        }

        _state.GrandMonth = monthLabel;
        _state.GrandWasDryRun = _cfg.DryRun;
        _state.GrandText = string.Join("\n", lines);
        // a dry run keeps the tally so you can test again; a real payout starts the next month from zero
        if (!_cfg.DryRun) _state.Month.Clear();
    }

    /// <summary>The game turns "#1" in mail into a clickable hashtag and shows raw color tags, so # becomes "No. ".</summary>
    private static string MailSafe(string t) => t.Replace("#", "No. ");

    private static MongoId NewId() => new(Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant());

    // ---------------------------------------------------------------- discord

    private static string Esc(string s) =>
        s.Replace("\\", "\\\\").Replace("*", "\\*").Replace("_", "\\_").Replace("~", "\\~").Replace("|", "\\|").Replace("`", "\\`");

    /// <summary>Keeps three messages up to date in place: hall of fame, last week's results, the live contest.</summary>
    private async Task PublishAllAsync(Dictionary<MongoId, SPTarkov.Server.Core.Models.Eft.Profile.SptProfile> profiles)
    {
        if (Webhook == null) return;

        // migrate the old single-message state
        if (!_state.MessageIds.ContainsKey("current") && !string.IsNullOrEmpty(_state.LeaderboardMessageId))
            _state.MessageIds["current"] = _state.LeaderboardMessageId;

        // posted in this order so a brand new channel reads top to bottom: history, last week, this week
        await UpsertAsync("history", BuildHistory(out var h1), h1);
        await UpsertAsync("results", BuildResults(out var h2), h2);
        await UpsertAsync("current", BuildCurrent(profiles, out var h3), h3);
    }

    private object BuildCurrent(Dictionary<MongoId, SPTarkov.Server.Core.Models.Eft.Profile.SptProfile> profiles, out string hashSource)
    {
        var fields = new List<object>();
        foreach (var c in ActiveContests())
        {
            var rows = Standings(profiles, c).Take(Math.Max(1, _cfg.LeaderboardSize)).ToList();
            var value = rows.Count == 0
                ? "_No scores yet. Go get 'em!_"
                : string.Join("\n", rows.Select((r, i) => $"{Medal(i)} **{Esc(r.Name)}** - {r.Score:N0} {Units(c, r.Score)}"));
            fields.Add(new { name = $"{c.Emoji} {c.Title}", value = Trunc($"{c.Description}\n{value}", 1024), inline = false });
            var goal = GoalFor(c);
            if (goal != null)
                fields.Add(new { name = $"🤝 Server Goal: {c.Title}", value = Trunc(GoalProgress(goal, c, Standings(profiles, c)), 1024), inline = false });
        }
        if (kits.Config.Enabled && kits.Config.Kits.Count > 0)
        {
            var g = kits.Config;
            var race = MonthRanking(false).Take(Math.Max(1, g.Winners) + 2).ToList();
            var raceText = race.Count == 0
                ? "_No points yet this month._"
                : string.Join("\n", race.Select((kv, i) => $"{Medal(i)} **{Esc(kv.Value.Name)}** - {kv.Value.Points} pts ({kv.Value.Firsts}x 1st)"));
            var pts = string.Join("/", g.PointsPerPlace);
            fields.Add(new
            {
                name = $"🎁 Grand Prize Race ({DateTime.Now:MMMM})",
                value = Trunc($"Weekly 1st/2nd/3rd earn {pts} points. The top {g.Winners} at month end each win a prize kit (1st gets the best). Die and it's gone!\n{raceText}", 1024),
                inline = false
            });
        }
        var ts = new DateTimeOffset(NextReset).ToUnixTimeSeconds();
        hashSource = JsonSerializer.Serialize(fields, DiscordOpts) + ts;
        return new
        {
            title = "🏆 This Week's Contests",
            description = $"Climb the board! Winners get a random prize roll, mailed straight to your in-game inbox.\nThis week ends <t:{ts}:R>.",
            color = 0xF1C40F,
            fields,
            timestamp = DateTime.UtcNow.ToString("o"),
        };
    }

    private object BuildResults(out string hashSource)
    {
        var fields = _state.ResultsFields.Select(f => (object)new { name = f.Name, value = f.Value, inline = false }).ToList();
        if (!string.IsNullOrEmpty(_state.GrandText))
            fields.Add(new
            {
                name = $"🎁 Grand Prize - {_state.GrandMonth}{(_state.GrandWasDryRun ? " (test run)" : "")}",
                value = Trunc(_state.GrandText, 1024),
                inline = false
            });
        var desc = string.IsNullOrEmpty(_state.ResultsWeek)
            ? "No finished weeks yet. Results land here when the week ends."
            : _state.ResultsWereDryRun
                ? $"Week of {_state.ResultsWeek}. Test run: prizes were rolled but nothing was mailed."
                : $"Week of {_state.ResultsWeek}. Prizes were rolled and mailed in game!";
        hashSource = desc + JsonSerializer.Serialize(fields, DiscordOpts);
        return new
        {
            title = "🏁 Last Week's Results",
            description = desc,
            color = 0x57F287,
            fields,
            timestamp = DateTime.UtcNow.ToString("o"),
        };
    }

    private object BuildHistory(out string hashSource)
    {
        var recent = _state.History.Take(Math.Max(1, _cfg.HistoryEntries)).ToList();
        var recentText = recent.Count == 0
            ? "_No contests finished yet._"
            : string.Join("\n", recent.Select(h => $"`{h.Week}` {h.Emoji} **{h.Contest}**: 🥇 {Esc(h.Winner)} ({h.Score:N0} {h.Unit})"));
        var board = _state.WinCounts.OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.OrdinalIgnoreCase)
            .Take(Math.Max(1, _cfg.HallOfFameSize)).ToList();
        var boardText = board.Count == 0
            ? "_Nobody has won yet._"
            : string.Join("\n", board.Select((k, i) => $"{Medal(i)} **{Esc(k.Key)}** - {k.Value} win{(k.Value == 1 ? "" : "s")}"));
        var fields = new List<object>
        {
            new { name = "🏅 All-time wins", value = Trunc(boardText, 1024), inline = false },
            new { name = "📜 Recent winners", value = Trunc(recentText, 1024), inline = false },
        };
        hashSource = JsonSerializer.Serialize(fields, DiscordOpts);
        return new
        {
            title = "🏛️ Contest Hall of Fame",
            description = "Everyone who has taken 1st place, and what they won.",
            color = 0x5865F2,
            fields,
            timestamp = DateTime.UtcNow.ToString("o"),
        };
    }

    private static string Medal(int i) => i switch { 0 => "🥇", 1 => "🥈", 2 => "🥉", _ => $"`{i + 1}.`" };

    /// <summary>Edit the message if we have one, otherwise post it and remember its id. Skips the call if nothing changed.</summary>
    private async Task UpsertAsync(string key, object embed, string hashSource)
    {
        var hook = Webhook;
        if (hook == null) return;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hashSource)));
        _state.MessageIds.TryGetValue(key, out var id);
        _state.Hashes.TryGetValue(key, out var oldHash);
        if (!string.IsNullOrEmpty(id) && oldHash == hash) return;

        var body = JsonSerializer.Serialize(new { username = _cfg.DiscordUsername, embeds = new[] { embed } }, DiscordOpts);
        try
        {
            if (!string.IsNullOrEmpty(id))
            {
                using var req = new HttpRequestMessage(HttpMethod.Patch, $"{hook}/messages/{id}")
                { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                using var res = await Http.SendAsync(req);
                if (res.IsSuccessStatusCode) { _state.Hashes[key] = hash; return; }
                logger.Warning($"[GoobsGauntlet] Discord edit of '{key}' failed ({(int)res.StatusCode}), posting it again.");
            }

            using var post = new HttpRequestMessage(HttpMethod.Post, $"{hook}?wait=true")
            { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            using var pres = await Http.SendAsync(post);
            if (!pres.IsSuccessStatusCode) { logger.Warning($"[GoobsGauntlet] Discord post of '{key}' failed ({(int)pres.StatusCode})."); return; }
            using var doc = JsonDocument.Parse(await pres.Content.ReadAsStringAsync());
            if (doc.RootElement.TryGetProperty("id", out var idEl)) _state.MessageIds[key] = idEl.GetString() ?? "";
            _state.Hashes[key] = hash;
        }
        catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Discord update of '{key}' failed: {ex.Message}"); }
    }

    private static string Trunc(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    // ---------------------------------------------------------------- state

    private void SaveState()
    {
        lock (_valueLock)
        try
        {
            var tmp = _statePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_state, WriteOpts));
            File.Move(tmp, _statePath, true);
        }
        catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Could not save state.json: {ex.Message}"); }
    }
}
