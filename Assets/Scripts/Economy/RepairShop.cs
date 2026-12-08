using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The hull, or the part in one slot: something a port can repair.</summary>
public struct RepairTarget : IEquatable<RepairTarget>
{
    public bool isHull;
    public UpgradeSlot slot;

    public static RepairTarget Hull => new RepairTarget { isHull = true };
    public static RepairTarget Part(UpgradeSlot slot) => new RepairTarget { slot = slot };

    public bool Equals(RepairTarget other) => isHull == other.isHull && (isHull || slot == other.slot);
    public override bool Equals(object obj) => obj is RepairTarget other && Equals(other);
    public override int GetHashCode() => isHull ? -1 : (int)slot;
}

/// <summary>One line of the port's Repairs list.</summary>
public struct RepairQuote
{
    public RepairTarget target;
    /// <summary>The part being repaired (null for the hull).</summary>
    public UpgradeDefinition part;
    /// <summary>0..1.</summary>
    public float condition;
    /// <summary>Credits for one percent of condition here.</summary>
    public float costPerPercent;

    /// <summary>Percent missing from 100% (may have a fraction).</summary>
    public float MissingPercent => Mathf.Max(0f, (1f - condition) * 100f);
    public bool NeedsRepair => MissingPercent >= 0.5f;
    /// <summary>Credits to bring it to 100%.</summary>
    public int FullCost => Mathf.CeilToInt(MissingPercent * costPerPercent - 1e-4f);

    /// <summary>Whole percent that credits pay for (up to what's missing, rounded up at the end).</summary>
    public int AffordablePercent(int credits)
    {
        if (credits >= FullCost)
            return Mathf.CeilToInt(MissingPercent - 1e-4f);
        if (costPerPercent <= 0f)
            return Mathf.CeilToInt(MissingPercent - 1e-4f);
        return Mathf.Max(0, Mathf.FloorToInt(credits / costPerPercent + 1e-4f));
    }

    /// <summary>What repairing that many percent costs (all of it = FullCost).</summary>
    public int CostFor(int percent) =>
        percent >= Mathf.CeilToInt(MissingPercent - 1e-4f) ? FullCost : Mathf.CeilToInt(percent * costPerPercent - 1e-4f);
}

public enum RepairResult
{
    Repaired,
    /// <summary>Repaired as much as the crew could afford, but not to 100%.</summary>
    PartlyRepaired,
    NotEnoughCredits,
    NothingToRepair,
    NoRepairService,
}

/// <summary>
/// Repairs at a port: cost per percent = list value × repair rate ÷ 100 × the port type's multiplier
/// (repair_services.csv). Crews repair as much as they can afford; each repair is a service log row.
/// </summary>
public static class RepairShop
{
    public static bool OffersRepairs(SpacePortDefinition port) =>
        port != null && (port.services & SpacePortDefinition.PortServices.Repair) != 0;

    /// <summary>The port type's price multiplier (1 if repair_services.csv has no row for it).</summary>
    public static float PortMultiplier(SpacePortDefinition port, IEnumerable<RepairServiceDefinition> services)
    {
        if (port != null && services != null)
            foreach (RepairServiceDefinition s in services)
                if (s != null && s.portType == port.portType)
                    return s.multiplier;
        return 1f;
    }

    /// <summary>The hull, then every installed part that can wear, with condition and price here.</summary>
    public static List<RepairQuote> Quotes(Ship ship, SpacePortDefinition port, float repairRate, IEnumerable<RepairServiceDefinition> services)
    {
        var quotes = new List<RepairQuote>();
        if (ship == null || !OffersRepairs(port))
            return quotes;
        float multiplier = PortMultiplier(port, services);
        int hullValue = ship.Hull != null ? ship.Hull.listValue : 0;

        quotes.Add(new RepairQuote
        {
            target = RepairTarget.Hull,
            condition = ship.HullCondition,
            costPerPercent = hullValue * repairRate / 100f * multiplier,
        });
        foreach (UpgradeSlot slot in Ship.WearableSlots)
        {
            UpgradeDefinition part = ship.GetInstalled(slot);
            InstalledUpgrade record = ship.GetInstalledRecord(slot);
            if (part == null || record == null)
                continue;
            quotes.Add(new RepairQuote
            {
                target = RepairTarget.Part(slot),
                part = part,
                condition = record.condition,
                costPerPercent = part.cost * repairRate / 100f * multiplier,
            });
        }
        return quotes;
    }

    /// <summary>Repairs one thing as far as the ship's credits allow, and logs it.</summary>
    public static RepairResult Repair(Ship ship, RepairQuote quote, string portId, List<ServiceLogRow> serviceLog, double now)
    {
        if (ship == null)
            return RepairResult.NothingToRepair;
        if (!quote.NeedsRepair)
            return RepairResult.NothingToRepair;

        int percent = quote.AffordablePercent(ship.Credits);
        if (percent <= 0)
            return RepairResult.NotEnoughCredits;
        int cost = quote.CostFor(percent);
        if (cost > 0 && !ship.TrySpendCredits(cost))
            return RepairResult.NotEnoughCredits;

        float before = quote.condition;
        float after = Mathf.Min(1f, before + percent / 100f);
        if (quote.target.isHull)
            ship.SetHullCondition(after);
        else
            ship.SetPartCondition(quote.target.slot, after);

        serviceLog?.Add(new ServiceLogRow
        {
            shipId = ship.Id,
            eventType = ServiceEvent.Repair,
            upgradeId = quote.part != null ? quote.part.Id : (ship.Hull != null ? ship.Hull.Id : "hull"),
            credits = cost,
            conditionBefore = before,
            conditionAfter = after,
            portId = portId ?? "",
            simTime = now,
        });
        return after >= 0.995f ? RepairResult.Repaired : RepairResult.PartlyRepaired;
    }
}
