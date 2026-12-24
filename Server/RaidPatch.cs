using System.Reflection;
using HarmonyLib;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Match;

namespace WeeklyContests.Server;

/// <summary>
/// Watches the end of every raid so "value" contests (Rich Extract) can count what you carried out alive.
/// Only reads the raid result, never changes it.
/// </summary>
public sealed class RaidEndValuePatch : AbstractPatch
{
    internal static ContestService? Contests;

    protected override MethodBase? GetTargetMethod() =>
        AccessTools.Method(typeof(MatchController), nameof(MatchController.EndLocalRaidAsync));

    /// <summary>Runs before the server merges the raid into the profile: remembers which items the player started the raid with.</summary>
    [PatchPrefix]
    public static void Prefix(MongoId sessionId, EndLocalRaidRequestData request) =>
        Contests?.SnapshotBeforeRaid(sessionId, request);

    [PatchPostfix]
    public static void Postfix(MongoId sessionId, EndLocalRaidRequestData request) =>
        Contests?.RecordRaid(sessionId, request);
}
