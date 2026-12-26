using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// How a focused crew plays, for the balance estimate. Times are seconds, distances world units.
/// The defaults lean fast on purpose: the estimate should be about the quickest a crew could manage.
/// </summary>
[Serializable]
public class BalanceAssumptions
{
    [Tooltip("Flying to the next floating item or rock. Gaps refill 60-100 units from the ship, so steady play flies about this far.")]
    public float flightPerPickup = 60f;
    [Tooltip("How far the tractor beam pulls an item in.")]
    public float tractorDistance = 5f;
    [Tooltip("Turning, lining up and other time lost per item.")]
    public float pickupOverhead = 2f;
    [Tooltip("Flying to the port and back once the hold is full.")]
    public float portRoundTrip = 60f;
    [Tooltip("Docking, selling and undocking.")]
    public float dockSeconds = 15f;
    [Tooltip("Flying a found passenger to their port in another system and back.")]
    public float passengerTripSeconds = 150f;
    [Tooltip("Ship speed = thrust_speed / this (the ship's linear damping).")]
    public float linearDamping = 2f;
    [Tooltip("Floating items a system refills per hour, and rocks too (3600 / the spawners' refill seconds).")]
    public float refillsPerHour = 240f;
    [Tooltip("Simulation step.")]
    public float stepSeconds = 30f;
    [Tooltip("Give up after this long (something can't be afforded).")]
    public float maxHours = 50f;
}

/// <summary>One upgrade on the way to owning everything, and when the crew could afford it.</summary>
public struct BalanceStep
{
    public UpgradeDefinition upgrade;
    public int netCost;
    public float creditsPerHour;
    public float totalHours;
}

/// <summary>Everything the estimate reads, so tests can hand in small made-up content.</summary>
public class BalanceContent
{
    public List<UpgradeDefinition> upgrades = new List<UpgradeDefinition>();
    public ShipHullDefinition hull;
    public int startingCredits;
    public List<ItemSpawnDefinition> spawns = new List<ItemSpawnDefinition>();
    public List<ItemVariantDefinition> variants = new List<ItemVariantDefinition>();
    public List<DeliveryDefinition> deliveries = new List<DeliveryDefinition>();
    public List<SpacePortDefinition> ports = new List<SpacePortDefinition>();
    public List<PortDemandDefinition> demand = new List<PortDemandDefinition>();
    public EconomySettings settings;
    /// <summary>Rock kinds the spawner picks from evenly.</summary>
    public List<BalanceRock> rocks = new List<BalanceRock>();
}

public struct BalanceRock
{
    public AsteroidHandler.AsteriodSize size;
    public float health;
    public int minDrops, maxDrops;
}

/// <summary>
/// Estimates how long a focused crew takes to buy every upgrade (step: upgrade balance). It plays
/// in 30 s steps. Each step the crew spends its time on whatever pays most per second right now
/// (a kind of floating item, a found passenger's fare, or a kind of rock), up to what the system
/// refills. It sells each item at whichever port pays most, moving that port's stock and price as
/// the game does, and buys the cheapest next upgrade it can afford, trading in the old part. It
/// runs once per home system and keeps the quickest. Fuel, repairs, goals, NPC traders and travel
/// between ports are left out, which keeps it on the fast side.
/// </summary>
public static class UpgradeBalance
{
    public const float FloorHours = 2f;
    public const float TargetHours = 4f;
    public const int StartingCredits = 40; // Ship.startingCredits

    public static List<BalanceStep> Plan(BalanceContent c, string homeSystemId, BalanceAssumptions a) =>
        new Sim(c, homeSystemId, a).Run();

    /// <summary>The quickest plan over every system with spawns, and that system's id.</summary>
    public static List<BalanceStep> Fastest(BalanceContent c, BalanceAssumptions a, out string homeSystemId)
    {
        homeSystemId = "";
        List<BalanceStep> best = null;
        foreach (string system in c.spawns.Where(s => s != null && s.system != null).Select(s => s.system.Id).Distinct().OrderBy(id => id, StringComparer.Ordinal))
        {
            List<BalanceStep> plan = Plan(c, system, a);
            if (best == null || Hours(plan) < Hours(best))
            {
                best = plan;
                homeSystemId = system;
            }
        }
        return best ?? new List<BalanceStep>();
    }

    public static float Hours(List<BalanceStep> plan) => plan.Count > 0 ? plan[plan.Count - 1].totalHours : 0f;

    /// <summary>One kind of work: seconds for one, credits for one (selling this many units of it; 0 only looks), and how many are left this step.</summary>
    private sealed class Work
    {
        public float seconds;
        public Func<float, float> payOne;
        public float available;
    }

    private sealed class Sim
    {
        private readonly BalanceContent c;
        private readonly BalanceAssumptions a;
        private readonly string home;
        private readonly List<UpgradeDefinition> forSale;
        private readonly List<ItemSpawnDefinition> debris;
        private readonly Dictionary<ItemSpawnDefinition.Source, List<ItemSpawnDefinition>> rockDrops;
        private readonly List<SpacePortDefinition> ports;
        private readonly Dictionary<(SpacePortDefinition, CollectibleItem), float> stock = new Dictionary<(SpacePortDefinition, CollectibleItem), float>();
        private readonly Dictionary<UpgradeSlot, (UpgradeDefinition part, int basis)> fitted = new Dictionary<UpgradeSlot, (UpgradeDefinition, int)>();

        public Sim(BalanceContent content, string homeSystemId, BalanceAssumptions assumptions)
        {
            c = content;
            a = assumptions;
            home = homeSystemId;
            forSale = c.upgrades.Where(u => u != null && u.forSale).ToList();
            List<ItemSpawnDefinition> here = c.spawns.Where(s => s != null && s.item != null && s.goal == null && s.system != null && s.system.Id == home).ToList();
            debris = here.Where(s => s.source == ItemSpawnDefinition.Source.DebrisField).ToList();
            rockDrops = here.Where(s => s.source != ItemSpawnDefinition.Source.DebrisField).GroupBy(s => s.source).ToDictionary(g => g.Key, g => g.ToList());
            ports = c.ports.Where(p => p != null && !p.Retired).ToList();
            if (c.hull != null)
                foreach (UpgradeDefinition part in c.hull.startingParts)
                    if (part != null)
                        fitted[part.slot] = (part, part.cost);
        }

        public List<BalanceStep> Run()
        {
            var steps = new List<BalanceStep>();
            float credits = c.startingCredits, hours = 0f, earnedThisPart = 0f, hoursThisPart = 0f;
            float dtHours = a.stepSeconds / 3600f;
            UpgradeDefinition next;
            while ((next = NextUpgrade()) != null)
            {
                int net = NetCost(next);
                if (credits >= net)
                {
                    credits -= net;
                    fitted[next.slot] = (next, next.cost);
                    steps.Add(new BalanceStep { upgrade = next, netCost = net, totalHours = hours,
                        creditsPerHour = hoursThisPart > 0 ? earnedThisPart / hoursThisPart : 0f });
                    earnedThisPart = hoursThisPart = 0f;
                    continue;
                }
                if (hours >= a.maxHours)
                {
                    steps.Add(new BalanceStep { upgrade = next, netCost = net, totalHours = float.PositiveInfinity });
                    break;
                }
                float earned = PlayStep(a.stepSeconds);
                credits += earned;
                earnedThisPart += earned;
                hoursThisPart += dtHours;
                hours += dtHours;
                TickPorts(dtHours);
            }
            return steps;
        }

        /// <summary>Spends this many seconds on the best-paying work and returns the credits made.</summary>
        private float PlayStep(float seconds)
        {
            int hold = Mathf.Max(1, (c.hull != null ? c.hull.baseCargoUnits : 3) + Mathf.RoundToInt(Stat(UpgradeSlot.Cargo, StatKeys.CargoUnits, 0f)));
            float speed = Stat(UpgradeSlot.Thrusters, StatKeys.ThrustSpeed, 10f) / Mathf.Max(0.1f, a.linearDamping);
            float pull = Stat(UpgradeSlot.Tractor, StatKeys.TractorPullSpeed, 2f);
            float mining = Stat(UpgradeSlot.MiningLaser, StatKeys.MiningSpeed, 1f);
            float bonus = Stat(UpgradeSlot.MiningLaser, StatKeys.BonusYield, 0f);
            int maxSize = Mathf.RoundToInt(Stat(UpgradeSlot.MiningLaser, StatKeys.MaxAsteroidSize, 0f));
            int laserTier = fitted.TryGetValue(UpgradeSlot.MiningLaser, out var laser) && laser.part != null ? laser.part.tier : 1;
            float perItem = a.tractorDistance / pull + a.pickupOverhead + (a.portRoundTrip / speed + a.dockSeconds) / hold;
            float flight = a.flightPerPickup / speed;
            float refills = a.refillsPerHour * seconds / 3600f;

            var work = new List<Work>();
            float debrisWeight = debris.Sum(s => s.weight);
            foreach (ItemSpawnDefinition s in debris)
            {
                float share = s.weight / Mathf.Max(1f, debrisWeight);
                CollectibleItem item = s.item;
                if (item is LivingCargo)
                {
                    DeliveryDefinition fare = FareFor(item);
                    if (fare != null) // passengers with no contract here are left floating
                        work.Add(new Work { seconds = flight + perItem + a.passengerTripSeconds, payOne = _ => fare.baseReward + fare.bonusReward, available = refills * share });
                }
                else
                    work.Add(new Work { seconds = flight + perItem, payOne = units => Sell(item, units), available = refills * share });
            }
            List<BalanceRock> rocks = c.rocks;
            foreach (BalanceRock rock in rocks.Where(r => (int)r.size <= maxSize))
            {
                if (!rockDrops.TryGetValue(ItemSpawnDefinition.ForAsteroid(rock.size), out List<ItemSpawnDefinition> drops))
                    continue;
                List<ItemSpawnDefinition> allowed = drops.Where(d => d.minLaserTier <= laserTier).ToList();
                if (allowed.Count == 0)
                    continue;
                float count = Mathf.Floor((rock.minDrops + rock.maxDrops) / 2f * (1f + bonus));
                float weight = allowed.Sum(d => d.weight);
                work.Add(new Work
                {
                    seconds = flight + rock.health / Mathf.Max(0.01f, mining) + count * perItem,
                    payOne = units => allowed.Sum(d => count * d.weight / weight * Sell(d.item, units * count * d.weight / weight)),
                    available = refills / rocks.Count,
                });
            }

            // Take whole units of the best-paying work one at a time, so prices fall as the crew sells.
            float earned = 0f, left = seconds;
            while (left > 0.01f)
            {
                Work best = null;
                float bestRate = 0f;
                foreach (Work w in work)
                {
                    if (w.available <= 1e-4f)
                        continue;
                    float rate = w.payOne(0f) / w.seconds;
                    if (rate > bestRate)
                    {
                        bestRate = rate;
                        best = w;
                    }
                }
                if (best == null)
                    break;
                float amount = Mathf.Min(best.available, left / best.seconds, 1f);
                earned += amount * best.payOne(amount);
                best.available -= amount;
                left -= amount * best.seconds;
            }
            return earned;
        }

        /// <summary>What the best-paying port gives for one unit; `units` of it are sold there (0 to only look).</summary>
        private float Sell(CollectibleItem item, float units)
        {
            SpacePortDefinition bestPort = null;
            int bestPrice = 0;
            foreach (SpacePortDefinition port in ports)
            {
                int price = BuyPrice(port, item);
                if (price > bestPrice)
                {
                    bestPrice = price;
                    bestPort = port;
                }
            }
            if (bestPort != null && units > 0f)
            {
                float now = Stock(bestPort, item);
                stock[(bestPort, item)] = Mathf.Min(now + units, Mathf.Max(now, MaxStock(Demand(bestPort, item))));
            }
            return bestPrice;
        }

        private int BuyPrice(SpacePortDefinition port, CollectibleItem item)
        {
            PortDemandDefinition d = Demand(port, item);
            int min = MarketMath.MinPrice(item, c.settings), max = MarketMath.MaxPrice(item, c.settings);
            float mid = MarketMath.Mid(item.baseValue, VariantFactor(item), d != null ? d.priceMultiplier : 1f,
                Stock(port, item), Target(d), c.settings.elasticity, min, max);
            return MarketMath.PortBuyPrice(mid, c.settings.spread, min);
        }

        private void TickPorts(float hours)
        {
            foreach (var key in stock.Keys.ToList())
            {
                PortDemandDefinition d = Demand(key.Item1, key.Item2);
                if (d != null)
                    stock[key] = Mathf.Clamp(stock[key] + (d.productionPerHour - d.consumptionPerHour) * hours, 0f, MaxStock(d));
            }
        }

        private float Stock(SpacePortDefinition port, CollectibleItem item) =>
            stock.TryGetValue((port, item), out float s) ? s : Target(Demand(port, item));

        private int Target(PortDemandDefinition d) => d != null ? d.targetStock : c.settings.defaultTargetStock;

        private int MaxStock(PortDemandDefinition d) =>
            d != null && d.maxStock > 0 ? d.maxStock : Mathf.CeilToInt(Target(d) * c.settings.maxStockMultiplier);

        private PortDemandDefinition Demand(SpacePortDefinition port, CollectibleItem item) =>
            c.demand.Find(d => d != null && d.port == port && d.item == item)
            ?? c.demand.Find(d => d != null && d.port == port && d.item == null && !string.IsNullOrEmpty(d.categoryId) && d.categoryId == item.CategoryId);

        private DeliveryDefinition FareFor(CollectibleItem item) =>
            c.deliveries.Find(d => d != null && d.source == DeliveryDefinition.Source.Found && d.item == item && d.originSystem != null && d.originSystem.Id == home)
            ?? c.deliveries.Find(d => d != null && d.source == DeliveryDefinition.Source.Found && d.item == item && d.originSystem == null);

        private float VariantFactor(CollectibleItem item)
        {
            float rest = 100f, sum = 0f;
            foreach (ItemVariantDefinition v in c.variants)
                if (v != null && v.item == item)
                {
                    sum += v.valueMultiplier * v.spawnPercent;
                    rest -= v.spawnPercent;
                }
            return (sum + Mathf.Max(0f, rest)) / 100f;
        }

        private UpgradeDefinition NextUpgrade() =>
            forSale.Where(u => !Owns(u) && Unlocked(u))
                .OrderBy(NetCost).ThenBy(u => u.Id, StringComparer.Ordinal)
                .FirstOrDefault();

        private float Stat(UpgradeSlot slot, string key, float fallback) =>
            fitted.TryGetValue(slot, out var p) && p.part != null && p.part.TryGetStat(key, out float v) ? v : fallback;

        private bool Owns(UpgradeDefinition u) => fitted.TryGetValue(u.slot, out var p) && p.part != null && p.part.tier >= u.tier;

        private bool Unlocked(UpgradeDefinition u) =>
            u.prerequisite == null || (fitted.TryGetValue(u.slot, out var p) && p.part != null && p.part.tier >= u.prerequisite.tier);

        private int NetCost(UpgradeDefinition u) =>
            u.cost - (fitted.TryGetValue(u.slot, out var p) && p.part != null ? p.part.TradeInValue(p.basis, 1f) : 0);
    }

    // ---------------------------------------------------------------- The real content

    /// <summary>The game's content: the starter hull, the default economy and the asteroid prefabs.</summary>
    public static BalanceContent RealContent()
    {
        List<ShipHullDefinition> hulls = ContentEditorUtility.FindAll<ShipHullDefinition>();
        List<EconomySettings> settings = ContentEditorUtility.FindAll<EconomySettings>();
        var c = new BalanceContent
        {
            upgrades = ContentEditorUtility.FindAll<UpgradeDefinition>(),
            hull = hulls.FirstOrDefault(h => h != null && h.Id == "hull_starter") ?? hulls.FirstOrDefault(),
            startingCredits = StartingCredits,
            spawns = ContentEditorUtility.FindAll<ItemSpawnDefinition>(),
            variants = ContentEditorUtility.FindAll<ItemVariantDefinition>(),
            deliveries = ContentEditorUtility.FindAll<DeliveryDefinition>(),
            ports = ContentEditorUtility.FindAll<SpacePortDefinition>(),
            demand = ContentEditorUtility.FindAll<PortDemandDefinition>(),
            settings = settings.FirstOrDefault(s => s != null && s.Id == EconomySettings.DefaultId) ?? settings.FirstOrDefault() ?? EconomySettings.CreateDefaults(),
        };
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab == null || !prefab.TryGetComponent(out AsteroidHandler handler))
                continue;
            var so = new SerializedObject(handler);
            c.rocks.Add(new BalanceRock
            {
                size = (AsteroidHandler.AsteriodSize)so.FindProperty("asteriodSize").intValue,
                health = so.FindProperty("health").floatValue,
                minDrops = so.FindProperty("minDropCount").intValue,
                maxDrops = so.FindProperty("maxDropCount").intValue,
            });
        }
        return c;
    }

    [MenuItem(ContentEditorUtility.MenuRoot + "Upgrade Balance Report", priority = 95)]
    private static void Report()
    {
        BalanceContent c = RealContent();
        List<BalanceStep> steps = Fastest(c, new BalanceAssumptions(), out string system);
        float hours = Hours(steps);
        var text = new StringBuilder();
        text.AppendLine($"[Balance] A focused crew buys every upgrade after {hours:0.0} h (target {TargetHours:0} h, floor {FloorHours:0} h), working {system}. Net cost {steps.Sum(s => s.netCost):N0} CR.");
        foreach (BalanceStep s in steps)
            text.AppendLine($"  {s.upgrade.Id,-28} net {s.netCost,7:N0} CR  saved at {s.creditsPerHour,7:N0} CR/h  bought at {s.totalHours,5:0.00} h");
        if (hours < FloorHours)
            Debug.LogWarning(text.ToString());
        else
            Debug.Log(text.ToString());
    }
}
