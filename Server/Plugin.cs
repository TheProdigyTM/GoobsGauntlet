using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Mod;
using Version = SemanticVersioning.Version;
using Range = SemanticVersioning.Range;

namespace WeeklyContests.Server;

public sealed record WeeklyContestsMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.theprodigalgoob.goobsgauntlet";
    public string Name { get; init; } = "Goob's Gauntlet: Weekly Contests";
    public string Author { get; init; } = "TheProdigalGoob";
    public List<string> Contributors { get; init; } = [];
    public Version Version { get; init; } = new("1.2.0");
    public Range SptVersion { get; init; } = new("~5.0.0");
    public bool HasPrepatcher { get; init; }
    public List<string> Incompatibilities { get; init; } = [];
    public Dictionary<string, Range> ModDependencies { get; init; } = [];
    public string? Url { get; init; } = "https://github.com/TheProdigyTM/GoobsGauntlet";
    public string License { get; init; } = "MIT";
}

[Injectable(TypePriority = OnLoadOrder.PostLoad + 1)]
public sealed class Plugin(ISptLogger<Plugin> logger, ContestService contests) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!contests.Initialise())
        {
            logger.Warning("[GoobsGauntlet] Disabled (config Enabled=false or config error).");
            return Task.CompletedTask;
        }

        try
        {
            RaidEndValuePatch.Contests = contests;
            new RaidEndValuePatch().Enable();
            logger.Info("[GoobsGauntlet] Watching raid ends for value contests (Rich Extract).");
        }
        catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Could not hook raid ends, Rich Extract will not score: {ex.Message}"); }

        _ = Task.Run(async () =>
        {
            // give the server a moment to finish loading profiles
            try { await Task.Delay(TimeSpan.FromSeconds(20), cancellationToken); } catch (OperationCanceledException) { return; }
            while (!cancellationToken.IsCancellationRequested)
            {
                try { await contests.TickAsync(); }
                catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Tick failed: {ex.Message}"); }
                try { await Task.Delay(TimeSpan.FromMinutes(contests.PollMinutes), cancellationToken); }
                catch (OperationCanceledException) { break; }
            }
        }, cancellationToken);

        logger.Info("[GoobsGauntlet] Loaded. Weekly contests run in the background.");
        return Task.CompletedTask;
    }
}
