using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;
using System.Security.Cryptography;

namespace WeeklyContests.Server;

/// <summary>One item in a kit. Parent/Slot are empty for loose items; children name their parent's Ref and the slot they sit in.</summary>
public sealed class KitPiece
{
    public string Ref { get; set; } = "";
    public string Tpl { get; set; } = "";
    public string Parent { get; set; } = "";
    public string Slot { get; set; } = "";
    public int Count { get; set; } = 1;
}

public sealed class KitDef
{
    public string Name { get; set; } = "";
    public List<KitPiece> Pieces { get; set; } = new();
}

/// <summary>Monthly Grand Prize settings. Lives in config/grandprize.json so the main config (and its webhook) is never touched.</summary>
public sealed class GrandPrizeConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>How many players get a kit each month (top N by points).</summary>
    public int Winners { get; set; } = 3;

    /// <summary>Players need at least this many points to qualify.</summary>
    public int MinPoints { get; set; } = 1;

    /// <summary>Points a player earns each time they finish 1st, 2nd, 3rd in a weekly contest.</summary>
    public List<int> PointsPerPlace { get; set; } = new() { 3, 2, 1 };

    /// <summary>Marks the LockTpls items as uninsurable (done at startup, in memory only; the mod files are never touched).</summary>
    public bool LockInsurance { get; set; } = true;

    /// <summary>Removes every trader offer for the LockTpls items so the kit can only be won.</summary>
    public bool RemoveTraderOffers { get; set; } = true;

    /// <summary>Traders checked for offers to remove (Peacekeeper, Ragman).</summary>
    public List<string> TraderIds { get; set; } = new() { "5935c25fb3acc3127c3d8cd9", "5ac3b934156ae10c4430e83c" };

    /// <summary>Items that belong to the Grizzly and Fatman mods only. Never put vanilla items here, it would change them for everybody.</summary>
    public List<string> LockTpls { get; set; } = DefaultLock();

    public string Message { get; set; } =
        "Grand Prize time, {name}! You finished #{place} for {month} with {points} points. Here is your prize set, check the mail attachments. " +
        "Die with it and it is gone for good, so keep it alive and look after it. Congrats!";

    /// <summary>Kit for 1st place is Kits[0], 2nd is Kits[1] and so on. The last kit repeats if there are fewer kits than winners.</summary>
    public List<KitDef> Kits { get; set; } = DefaultKits();

    // ---- defaults

    private static List<string> DefaultLock() => new()
    {
        // Grizzly guns: black, stainless, gold
        "677c9a47baecf3c4b2453365", "677ca334da2787e0538c882d", "677ca3e62e9e964a11a55d8e",
        // magazines
        "677ca700833bedda3926e5c4", "677c9e00a9432b8c3a019a15",
        // barrels
        "677c9c0cb4a2eed292d7cada", "677c9c38e92069ca8c68b6e1", "677c9c1b5841775a87375607", "677c9c3105cb23362086eee2",
        // receivers
        "677c9c6fe5cf70ff4c9e1338", "677c9fd38e377bba81c0760f", "677c9ff40e9b640153417d1a",
        // grips
        "677ca12f7599509c79311ade", "67868f356f3797e70074d898", "67868f05ddcab8166d4e7a31", "677ca165c546ba3e77379706",
        // sights, trigger, hammer, catch, mount and the rest of the shop parts
        "677c9d4ee9edb9191668af01", "677c9d30ca0b19fe954b4ed2", "677c9d5ecdee47b41baa92ac", "677c9e554dde113597355fad",
        "677ca78263bc534f0b830a42", "677c9e4595c08963e941a146", "677c9eccdfcac18ddc7c6b5b", "677c9e9d8949d89b64a3baa5",
        "677c9e6dc4018154af5b0599", "677ca5064c772ce35dfdbc80", "677ca2211cbf2a608adfc741", "677ca04bc5fcd4555728b18c",
        // Fatman suits: black, digital green, FDE, olive drab, white
        "6775e7048cf9bdcac82b5b39", "6775fe7192d0a7b7b0b88026", "6775fe865b809be61cb989ec", "6775feaa2d25489f3a0fc467", "6775ff864a0c09f9590e65b7",
        // Fatman normal parts: liner, shoulder, forearm, thigh, calf
        "1b1499c2423f9f291d159482", "5c5fd3dbbd702e19b5037d9d", "dbd35df61dec360ce269e17e", "63fcc41c8095e09ddb920563", "8c61ab8772a3aadc208692af",
    };

    // Grizzly parts per finish: barrel, receiver, grip, mount (gold only)
    private const string Mag = "677ca700833bedda3926e5c4";
    private const string AmmoBull = "6a60f36fb3d057447a095aee";   // FMJ Bull, 113 dmg / 57 pen
    private const string AmmoHawk = "66a0d1f88486c69fce00fdf6";   // Hawk JSP, 122 dmg / 26 pen

    // Ammo tiers (.50 AE): best, mid, basic
    private const string AmmoMid = "66a0d1e0ed648d72fe064d06";    // Copper Solid, 94 dmg / 33 pen
    private const string AmmoBasic = "668fe62ac62660a5d8071446";  // FMJ, 85 dmg / 40 pen

    private static List<KitDef> DefaultKits() => new()
    {
        // 1st: the full set. Gold gun with suppressor, best plates, best ammo, 4 spare mags, suit.
        MakeKit("1st: Gold Grizzly, suppressor, Br5 plates, Fatman", gun: "677ca3e62e9e964a11a55d8e",
            barrel: "677c9c3105cb23362086eee2", muzzle: "677ca04bc5fcd4555728b18c", compensator: null,
            receiver: "677c9ff40e9b640153417d1a", grip: "677ca165c546ba3e77379706", mount: "677ca5064c772ce35dfdbc80",
            spareMags: 4, ammo: new() { (AmmoBull, 150), (AmmoHawk, 50) }, loadedAmmo: AmmoBull,
            suit: "6775e7048cf9bdcac82b5b39", frontBackPlate: "64afc71497cf3a403c01ff38"),

        // 2nd: stainless gun, long barrel and compensator, mid ammo, no armor.
        MakeKit("2nd: Stainless Grizzly, extended barrel, compensator", gun: "677ca334da2787e0538c882d",
            barrel: "677c9c1b5841775a87375607", muzzle: null, compensator: "677ca2211cbf2a608adfc741",
            receiver: "677c9fd38e377bba81c0760f", grip: "67868f356f3797e70074d898", mount: null,
            spareMags: 3, ammo: new() { (AmmoMid, 100) }, loadedAmmo: AmmoMid,
            suit: null, frontBackPlate: null),

        // 3rd: the gun, a couple of mags, basic ammo.
        MakeKit("3rd: Black Grizzly, mags, basic ammo", gun: "677c9a47baecf3c4b2453365",
            barrel: "677c9c0cb4a2eed292d7cada", muzzle: null, compensator: null,
            receiver: "677c9c6fe5cf70ff4c9e1338", grip: "677ca12f7599509c79311ade", mount: null,
            spareMags: 2, ammo: new() { (AmmoBasic, 50) }, loadedAmmo: AmmoBasic,
            suit: null, frontBackPlate: null),
    };

    private static KitDef MakeKit(string name, string gun, string barrel, string? muzzle, string? compensator, string receiver, string grip,
        string? mount, int spareMags, List<(string Tpl, int Count)> ammo, string loadedAmmo, string? suit, string? frontBackPlate)
    {
        var p = new List<KitPiece>
        {
            new() { Ref = "gun", Tpl = gun },
            new() { Ref = "barrel", Tpl = barrel, Parent = "gun", Slot = "mod_barrel" },
            new() { Ref = "recv", Tpl = receiver, Parent = "gun", Slot = "mod_reciever" },
            new() { Ref = "grip", Tpl = grip, Parent = "gun", Slot = "mod_pistol_grip" },
            new() { Ref = "mag0", Tpl = Mag, Parent = "gun", Slot = "mod_magazine" },
            new() { Ref = "mag0a", Tpl = loadedAmmo, Parent = "mag0", Slot = "cartridges", Count = 6 },
            new() { Ref = "trig", Tpl = "677c9eccdfcac18ddc7c6b5b", Parent = "gun", Slot = "mod_trigger" },
            new() { Ref = "hamr", Tpl = "677c9e9d8949d89b64a3baa5", Parent = "gun", Slot = "mod_hammer" },
            new() { Ref = "catc", Tpl = "677c9e6dc4018154af5b0599", Parent = "gun", Slot = "mod_catch" },
            new() { Ref = "sf", Tpl = "677c9d4ee9edb9191668af01", Parent = "recv", Slot = "mod_sight_front" },
            new() { Ref = "sr", Tpl = "677c9e554dde113597355fad", Parent = "recv", Slot = "mod_sight_rear" },
        };
        if (mount != null) p.Add(new() { Ref = "mount", Tpl = mount, Parent = "gun", Slot = "mod_mount_000" });
        if (muzzle != null) p.Add(new() { Ref = "muzzle", Tpl = muzzle, Parent = "barrel", Slot = "mod_muzzle" });
        if (compensator != null) p.Add(new() { Ref = "comp", Tpl = compensator, Parent = "recv", Slot = "mod_muzzle" });

        for (var i = 1; i <= spareMags; i++)
        {
            p.Add(new() { Ref = $"mag{i}", Tpl = Mag });
            p.Add(new() { Ref = $"mag{i}a", Tpl = loadedAmmo, Parent = $"mag{i}", Slot = "cartridges", Count = 6 });
        }
        var n = 0;
        foreach (var (tpl, count) in ammo) p.Add(new() { Ref = $"ammo{++n}", Tpl = tpl, Count = count });

        if (suit != null && frontBackPlate != null)
        {
            p.Add(new() { Ref = "suit", Tpl = suit });
            void Part(string r, string tpl, string slot) => p.Add(new() { Ref = r, Tpl = tpl, Parent = "suit", Slot = slot });
            Part("fp", frontBackPlate, "Front_plate");
            Part("bp", frontBackPlate, "Back_plate");
            Part("lsp", "64afd81707e2cf40e903a316", "Left_side_plate");
            Part("rsp", "64afd81707e2cf40e903a316", "Right_side_plate");
            Part("liner", "1b1499c2423f9f291d159482", "Soft_armor_front");
            Part("shl", "5c5fd3dbbd702e19b5037d9d", "Shoulder_l");
            Part("shr", "5c5fd3dbbd702e19b5037d9d", "Shoulder_r");
            Part("fal", "dbd35df61dec360ce269e17e", "Forearm_l");
            Part("far", "dbd35df61dec360ce269e17e", "Forearm_r");
            Part("thl", "63fcc41c8095e09ddb920563", "Thigh_l");
            Part("thr", "63fcc41c8095e09ddb920563", "Thigh_r");
            Part("cal", "8c61ab8772a3aadc208692af", "Calf_l");
            Part("car", "8c61ab8772a3aadc208692af", "Calf_r");
        }
        return new KitDef { Name = name, Pieces = p };
    }
}

/// <summary>Builds the Grand Prize kits as mail items and keeps the kit items prize-only (no insurance, no trader offers).</summary>
[Injectable(InjectionType.Singleton)]
public sealed class KitService(ISptLogger<KitService> logger, ItemHelper itemHelper, TradersTable tradersTable)
{
    private static readonly JsonSerializerOptions ReadOpts = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, PropertyNameCaseInsensitive = true
    };
    private static readonly JsonSerializerOptions WriteOpts = new() { WriteIndented = true };

    public GrandPrizeConfig Config { get; private set; } = new();
    private bool _lastLockLogged;

    public void Load(string modPath)
    {
        var dir = System.IO.Path.Combine(modPath, "config");
        Directory.CreateDirectory(dir);
        var path = System.IO.Path.Combine(dir, "grandprize.json");
        if (!File.Exists(path))
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new GrandPrizeConfig(), WriteOpts));
            logger.Info("[GoobsGauntlet] Wrote a default config/grandprize.json (monthly Grand Prize kit).");
        }
        try { Config = JsonSerializer.Deserialize<GrandPrizeConfig>(File.ReadAllText(path), ReadOpts) ?? new GrandPrizeConfig(); }
        catch (Exception ex)
        {
            logger.Error($"[GoobsGauntlet] grandprize.json is broken, Grand Prize disabled: {ex.Message}");
            Config = new GrandPrizeConfig { Enabled = false };
            return;
        }

        if (!Config.Enabled) { logger.Info("[GoobsGauntlet] Grand Prize is off in grandprize.json."); return; }

        var before = Config.LockTpls.Count;
        Config.LockTpls.RemoveAll(t => !Exists(t));
        if (Config.LockTpls.Count != before)
            logger.Warning($"[GoobsGauntlet] Grand Prize lock list: {before - Config.LockTpls.Count} unknown item id(s) skipped (Grizzly/Fatman mods not installed?).");

        Config.Kits.RemoveAll(k =>
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in k.Pieces)
            {
                var bad = string.IsNullOrEmpty(p.Ref) || !seen.Add(p.Ref) || !Exists(p.Tpl) || p.Count < 1
                          || (!string.IsNullOrEmpty(p.Parent) && !seen.Contains(p.Parent));
                if (bad)
                {
                    logger.Warning($"[GoobsGauntlet] Kit '{k.Name}' dropped: piece '{p.Ref}' ({p.Tpl}) has an unknown item, duplicate ref, bad count or a parent that is not listed above it.");
                    return true;
                }
            }
            return k.Pieces.Count == 0;
        });

        logger.Info($"[GoobsGauntlet] Grand Prize ready: {Config.Kits.Count} kit(s), top {Config.Winners} each month; {Config.LockTpls.Count} prize-only item ids.");
        if (Config.Kits.Count == 0) logger.Warning("[GoobsGauntlet] Grand Prize has no valid kits, nobody will be paid.");
    }

    private bool Exists(string tpl)
    {
        try { return itemHelper.GetItem(new MongoId(tpl)).Key; }
        catch { return false; }
    }

    public KitDef? KitForPlace(int place)
    {
        if (Config.Kits.Count == 0) return null;
        return Config.Kits[Math.Min(Math.Max(1, place), Config.Kits.Count) - 1];
    }

    // ---------------------------------------------------------------- lockdown

    /// <summary>Safe to call over and over. Mods that add trader offers late get cleaned on the next call.</summary>
    public void Lockdown()
    {
        if (!Config.Enabled) return;
        var locked = 0;
        if (Config.LockInsurance)
        {
            foreach (var tpl in Config.LockTpls)
            {
                try
                {
                    var f = itemHelper.GetItem(new MongoId(tpl));
                    var props = f.Key ? f.Value?.Properties : null;
                    if (props == null) continue;
                    if (!props.InsuranceDisabled) locked++;
                    props.InsuranceDisabled = true;
                    props.IsAlwaysAvailableForInsurance = false;
                }
                catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Could not flag {tpl} as uninsurable: {ex.Message}"); }
            }
        }

        var removed = 0;
        if (Config.RemoveTraderOffers)
        {
            var set = new HashSet<string>(Config.LockTpls, StringComparer.OrdinalIgnoreCase);
            foreach (var traderId in Config.TraderIds)
            {
                try
                {
                    var assort = tradersTable.GetTrader(new MongoId(traderId))?.Assort;
                    if (assort?.Items == null) continue;

                    var allIds = new HashSet<string>(assort.Items.Select(i => i.Id.ToString()));
                    var gone = new HashSet<string>();
                    var roots = new List<string>();
                    foreach (var it in assort.Items)
                    {
                        if (!set.Contains(it.Template.ToString())) continue;
                        if (it.ParentId == null || !allIds.Contains(it.ParentId)) { gone.Add(it.Id.ToString()); roots.Add(it.Id.ToString()); }
                    }
                    if (roots.Count == 0) continue;

                    // pull in everything attached to the removed offers
                    bool grew;
                    do
                    {
                        grew = false;
                        foreach (var it in assort.Items)
                            if (it.ParentId != null && gone.Contains(it.ParentId) && gone.Add(it.Id.ToString())) grew = true;
                    } while (grew);

                    assort.Items.RemoveAll(i => gone.Contains(i.Id.ToString()));
                    foreach (var r in roots)
                    {
                        var key = new MongoId(r);
                        assort.BarterScheme?.Remove(key);
                        assort.LoyalLevelItems?.Remove(key);
                    }
                    removed += roots.Count;
                }
                catch (Exception ex) { logger.Warning($"[GoobsGauntlet] Could not clean trader {traderId}: {ex.Message}"); }
            }
        }

        if (locked > 0 || removed > 0 || !_lastLockLogged)
        {
            logger.Info($"[GoobsGauntlet] Kit lockdown: {locked} item(s) flagged uninsurable, {removed} trader offer(s) removed.");
            _lastLockLogged = true;
        }
    }

    // ---------------------------------------------------------------- building

    private static MongoId NewId() => new(Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant());

    /// <summary>Turns a kit into the flat item list the mail system wants: roots have no parent, children point at their parent.</summary>
    public List<Item> Build(KitDef kit)
    {
        var list = new List<Item>();
        var ids = new Dictionary<string, MongoId>();
        foreach (var p in kit.Pieces)
        {
            var tpl = new MongoId(p.Tpl);
            var found = itemHelper.GetItem(tpl);
            var hasParent = !string.IsNullOrEmpty(p.Parent);

            if (hasParent)
            {
                if (!ids.TryGetValue(p.Parent, out var parentId)) continue;

                if (p.Slot.Equals("cartridges", StringComparison.OrdinalIgnoreCase))
                {
                    var c = itemHelper.CreateCartridges(parentId, tpl, Math.Max(1, p.Count), 0);
                    ids[p.Ref] = c.Id;
                    list.Add(c);
                    continue;
                }

                var childUpd = (found.Key && found.Value != null ? itemHelper.GenerateUpdForItem(found.Value) : null) ?? new Upd();
                var child = new Item { Id = NewId(), Template = tpl, ParentId = parentId.ToString(), SlotId = p.Slot, Upd = childUpd };
                ids[p.Ref] = child.Id;
                list.Add(child);
                continue;
            }

            // loose item, split into stacks if it is stackable
            var stackMax = Math.Max(1, found.Value?.Properties?.StackMaxSize ?? 1);
            var left = Math.Max(1, p.Count);
            var first = true;
            while (left > 0)
            {
                var chunk = Math.Min(left, stackMax);
                var upd = (found.Key && found.Value != null ? itemHelper.GenerateUpdForItem(found.Value) : null) ?? new Upd();
                if (stackMax > 1) upd.StackObjectsCount = chunk;
                var it = new Item { Id = NewId(), Template = tpl, Upd = upd };
                if (first) { ids[p.Ref] = it.Id; first = false; }
                list.Add(it);
                left -= chunk;
            }
        }
        return list;
    }
}
