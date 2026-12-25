using System;
using System.Collections.Generic;
using UnityEngine;

public enum UpgradeOfferState
{
    /// <summary>This exact part is installed.</summary>
    Installed,
    /// <summary>Can be bought now (if the crew can afford it).</summary>
    Available,
    /// <summary>Its prerequisite (or a higher tier in that slot) isn't installed yet.</summary>
    NeedsPrerequisite,
    /// <summary>The installed part in this slot is the same tier or better.</summary>
    AlreadyBetter,
    /// <summary>This port doesn't sell it (no Upgrade service, or not this system's industries).</summary>
    NotSoldHere,
    /// <summary>This port sells upgrades, but this part only at other port types (a Shipyard).</summary>
    SoldElsewhere,
}

/// <summary>One line of the port's Upgrades list.</summary>
public struct UpgradeOffer
{
    public UpgradeDefinition upgrade;
    public UpgradeOfferState state;
    /// <summary>Refund for the part it replaces (0 if the slot is empty).</summary>
    public int tradeIn;
    /// <summary>The part it replaces, or null.</summary>
    public UpgradeDefinition replaces;
    /// <summary>What the part costs here: its list cost, less any perk discount.</summary>
    public int price;

    public int Cost => price;
    /// <summary>What the crew pays: cost − trade-in (negative = the crew is paid).</summary>
    public int NetPrice => Cost - tradeIn;
}

public enum UpgradePurchaseResult
{
    Installed,
    NotEnoughCredits,
    NotSoldHere,
    NeedsPrerequisite,
    AlreadyBetter,
    AlreadyInstalled,
    Invalid,
}

/// <summary>
/// Buying upgrades at a port: what's on offer, the trade-in refund for the old part, and the
/// install. Prerequisites are found by id (a part's prerequisite, or any higher tier in its slot),
/// never by asset name.
/// </summary>
public static class UpgradeShop
{
    /// <summary>The installed part and its record for a slot (Ship.GetInstalled / GetInstalledRecord).</summary>
    public delegate (UpgradeDefinition part, InstalledUpgrade record) InstalledLookup(UpgradeSlot slot);

    public static InstalledLookup LookupFor(Ship ship) => slot => (ship.GetInstalled(slot), ship.GetInstalledRecord(slot));

    /// <summary>True if this port has the Upgrade service, its system's industries sell the part and its type may.</summary>
    public static bool IsSoldAt(UpgradeDefinition upgrade, SpacePortDefinition port) =>
        SellsLikeThis(upgrade, port) && upgrade.IsSoldAtType(port.portType);

    private static bool SellsLikeThis(UpgradeDefinition upgrade, SpacePortDefinition port) =>
        upgrade != null && port != null && upgrade.forSale &&
        (port.services & SpacePortDefinition.PortServices.Upgrade) != 0 &&
        upgrade.IsSoldIn(port.system);

    /// <summary>True if the prerequisite is null, installed, or beaten by a higher tier in its slot.</summary>
    public static bool HasPrerequisite(UpgradeDefinition upgrade, InstalledLookup installed)
    {
        UpgradeDefinition needed = upgrade != null ? upgrade.prerequisite : null;
        if (needed == null)
            return true;
        UpgradeDefinition have = installed(needed.slot).part;
        return have != null && (have == needed || (have.slot == needed.slot && have.tier >= needed.tier));
    }

    /// <summary>The refund for the part in this slot if it's replaced at this port now.</summary>
    public static int TradeInFor(UpgradeSlot slot, InstalledLookup installed, SpacePortDefinition port)
    {
        var (part, record) = installed(slot);
        float multiplier = port != null ? port.tradeInMultiplier : 1f;
        return part != null && record != null ? part.TradeInValue(record.tradeInBasis, record.condition, multiplier) : 0;
    }

    /// <param name="priceFactor">Scales the list cost (a goal perk's discount; 1 = list price).</param>
    public static UpgradeOffer Quote(UpgradeDefinition upgrade, SpacePortDefinition port, InstalledLookup installed, float priceFactor = 1f)
    {
        var offer = new UpgradeOffer { upgrade = upgrade };
        if (upgrade == null)
        {
            offer.state = UpgradeOfferState.NotSoldHere;
            return offer;
        }
        offer.price = Mathf.Max(0, Mathf.RoundToInt(upgrade.cost * Mathf.Max(0f, priceFactor)));

        var (current, _) = installed(upgrade.slot);
        offer.replaces = current;
        offer.tradeIn = TradeInFor(upgrade.slot, installed, port);

        if (current == upgrade)
            offer.state = UpgradeOfferState.Installed;
        else if (current != null && current.tier >= upgrade.tier)
            offer.state = UpgradeOfferState.AlreadyBetter;
        else if (!IsSoldAt(upgrade, port))
            offer.state = SellsLikeThis(upgrade, port) ? UpgradeOfferState.SoldElsewhere : UpgradeOfferState.NotSoldHere;
        else if (!HasPrerequisite(upgrade, installed))
            offer.state = UpgradeOfferState.NeedsPrerequisite;
        else
            offer.state = UpgradeOfferState.Available;
        return offer;
    }

    /// <summary>
    /// The Upgrades list for a port: per slot, the installed part, then every higher tier this port
    /// sells (available or waiting on a prerequisite) or that another port type sells. Sorted by slot, then tier.
    /// </summary>
    public static List<UpgradeOffer> Offers(IEnumerable<UpgradeDefinition> all, SpacePortDefinition port, InstalledLookup installed,
        float priceFactor = 1f)
    {
        var offers = new List<UpgradeOffer>();
        var installedShown = new HashSet<UpgradeSlot>();
        foreach (UpgradeDefinition upgrade in all)
        {
            if (upgrade == null)
                continue;
            UpgradeOffer offer = Quote(upgrade, port, installed, priceFactor);
            switch (offer.state)
            {
                case UpgradeOfferState.Installed:
                    installedShown.Add(upgrade.slot);
                    offers.Add(offer);
                    break;
                case UpgradeOfferState.Available:
                case UpgradeOfferState.NeedsPrerequisite:
                case UpgradeOfferState.SoldElsewhere:
                    offers.Add(offer);
                    break;
            }
        }
        offers.Sort((a, b) =>
        {
            int bySlot = a.upgrade.slot.CompareTo(b.upgrade.slot);
            if (bySlot != 0)
                return bySlot;
            int byTier = a.upgrade.tier.CompareTo(b.upgrade.tier);
            return byTier != 0 ? byTier : string.CompareOrdinal(a.upgrade.Id, b.upgrade.Id);
        });
        return offers;
    }

    // ---------------------------------------------------------------- Salvaged parts

    /// <summary>A salvaged part in the hold that can be installed here.</summary>
    public struct SalvageOffer
    {
        public ItemInstance item;
        public UpgradeDefinition part;
        /// <summary>The part it would replace, or null.</summary>
        public UpgradeDefinition replaces;
        /// <summary>Refund for the replaced part.</summary>
        public int tradeIn;
    }

    /// <summary>The part a cargo item installs as (salvaged ship parts), or null.</summary>
    public static UpgradeDefinition InstallsAs(ItemInstance item) =>
        item != null && item.Definition is ShipPart shipPart ? shipPart.installsAs : null;

    /// <summary>Salvaged parts in the ship's hold that this port (Upgrade service) can install.</summary>
    public static List<SalvageOffer> SalvageOffers(Ship ship, SpacePortDefinition port)
    {
        var offers = new List<SalvageOffer>();
        if (ship == null || port == null || (port.services & SpacePortDefinition.PortServices.Upgrade) == 0)
            return offers;
        InstalledLookup installed = LookupFor(ship);
        foreach (ItemInstance item in ship.State.cargo)
        {
            UpgradeDefinition part = InstallsAs(item);
            if (part == null)
                continue;
            offers.Add(new SalvageOffer
            {
                item = item,
                part = part,
                replaces = installed(part.slot).part,
                tradeIn = TradeInFor(part.slot, installed, port),
            });
        }
        return offers;
    }

    /// <summary>
    /// Installs a salvaged part from the hold for free: the item leaves the cargo, the part keeps the
    /// item's condition, its trade-in basis is list cost × salvage rate, and the old part is traded in.
    /// Returns the removed item (for the ledger), or null if it isn't aboard or doesn't install.
    /// </summary>
    public static ItemInstance InstallSalvage(Ship ship, string instanceId, SpacePortDefinition port, float salvageBasisRate,
        List<ServiceLogRow> serviceLog, double now, out int refund)
    {
        refund = 0;
        if (ship == null || port == null || (port.services & SpacePortDefinition.PortServices.Upgrade) == 0)
            return null;
        ItemInstance aboard = ship.State.FindCargo(instanceId);
        UpgradeDefinition part = InstallsAs(aboard);
        if (part == null)
            return null;

        refund = TradeInFor(part.slot, LookupFor(ship), port);
        ItemInstance item = ship.RemoveCargo(instanceId);
        int basis = Mathf.RoundToInt(part.cost * Mathf.Clamp01(salvageBasisRate));
        InstalledUpgrade old = ship.InstallUpgrade(part, PartSource.Salvaged, basis);
        ship.SetPartCondition(part.slot, item.condition);
        if (refund > 0)
            ship.AddCredits(refund);

        string portId = port.Id;
        if (serviceLog != null)
        {
            if (old != null)
                serviceLog.Add(new ServiceLogRow
                {
                    shipId = ship.Id, eventType = ServiceEvent.TradeIn, upgradeId = old.upgradeId, credits = refund,
                    conditionBefore = old.condition, conditionAfter = old.condition, portId = portId, simTime = now,
                });
            serviceLog.Add(new ServiceLogRow
            {
                shipId = ship.Id, eventType = ServiceEvent.Install, upgradeId = part.Id, credits = 0,
                conditionBefore = item.condition, conditionAfter = item.condition, portId = portId, simTime = now,
            });
        }
        Debug.Log($"[Upgrades] {ship.Id} installed salvaged {part.Id} ({item.condition:P0}) at {portId}" +
                  (old != null ? $", trading in {old.upgradeId} for {refund} CR." : "."));
        return item;
    }

    /// <summary>
    /// Buys and installs a part: the old part is traded in(refund = basis × rate × condition), the
    /// crew pays cost − refund, and both are written to the service log.
    /// </summary>
    public static UpgradePurchaseResult Purchase(Ship ship, UpgradeDefinition upgrade, SpacePortDefinition port,
        List<ServiceLogRow> serviceLog, double now, float priceFactor = 1f)
    {
        if (ship == null || upgrade == null)
            return UpgradePurchaseResult.Invalid;

        UpgradeOffer offer = Quote(upgrade, port, LookupFor(ship), priceFactor);
        switch (offer.state)
        {
            case UpgradeOfferState.Installed: return UpgradePurchaseResult.AlreadyInstalled;
            case UpgradeOfferState.AlreadyBetter: return UpgradePurchaseResult.AlreadyBetter;
            case UpgradeOfferState.NotSoldHere:
            case UpgradeOfferState.SoldElsewhere: return UpgradePurchaseResult.NotSoldHere;
            case UpgradeOfferState.NeedsPrerequisite: return UpgradePurchaseResult.NeedsPrerequisite;
        }

        int net = offer.NetPrice;
        if (net > 0 && !ship.TrySpendCredits(net))
            return UpgradePurchaseResult.NotEnoughCredits;
        if (net < 0)
            ship.AddCredits(-net);

        string portId = port != null ? port.Id : "";
        InstalledUpgrade old = ship.InstallUpgrade(upgrade, PartSource.Bought, offer.Cost);
        if (serviceLog != null)
        {
            if (old != null)
                serviceLog.Add(new ServiceLogRow
                {
                    shipId = ship.Id, eventType = ServiceEvent.TradeIn, upgradeId = old.upgradeId, credits = offer.tradeIn,
                    conditionBefore = old.condition, conditionAfter = old.condition, portId = portId, simTime = now,
                });
            serviceLog.Add(new ServiceLogRow
            {
                shipId = ship.Id, eventType = ServiceEvent.Purchase, upgradeId = upgrade.Id, credits = offer.Cost,
                conditionBefore = 1f, conditionAfter = 1f, portId = portId, simTime = now,
            });
        }
        Debug.Log($"[Upgrades] {ship.Id} bought {upgrade.Id} at {portId} for {offer.Cost} CR" +
                  (old != null ? $", trading in {old.upgradeId} for {offer.tradeIn} CR" : "") + $" (paid {net} CR).");
        return UpgradePurchaseResult.Installed;
    }
}
