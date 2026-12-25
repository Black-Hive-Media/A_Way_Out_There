using System;
using System.Collections.Generic;

public enum NpcVerdict
{
    Accept,
    /// <summary>The crew asks too much for their items; the counter price is the most it would pay.</summary>
    PayLess,
    /// <summary>The crew offers too little for its items; the counter price is the least it would take.</summary>
    WantMore,
    /// <summary>It doesn't carry that kind of cargo.</summary>
    CantCarry,
}

/// <summary>
/// An NPC trader's set prices and how it answers a crew's offer (step 12b). Crews trade at these
/// prices; nothing is haggled. It buys only what its kind carries, paying what it could resell for
/// less its profit margin, and sells for what it paid plus that margin (and never for less than it
/// would pay). Gifts it can carry are always welcome. It sells fuel at the port price plus a markup
/// and never takes fuel (it has no tank). Room and credits are checked later by DockingService.
/// </summary>
public static class NpcTradeJudge
{
    /// <summary>What the NPC pays for an item it could resell for this much.</summary>
    public static int Pays(int resale, float margin) => (int)Math.Floor(resale / (1.0 + margin) + 1e-4); // the epsilon keeps 120 / 1.2 at 100

    /// <summary>What the NPC charges for this much fuel.</summary>
    public static int FuelAsks(int fuel, float fuelPrice, float markup) =>
        fuel <= 0 ? 0 : Math.Max(1, (int)Math.Ceiling(fuel * fuelPrice * markup - 1e-4));

    /// <summary>What the NPC charges for an item from its hold.</summary>
    public static int Asks(ItemInstance item, int resale, float margin) =>
        Math.Max((int)Math.Ceiling(item.purchasePrice * (1.0 + margin) - 1e-4), Pays(resale, margin));

    /// <summary>
    /// One price for every unit of the same item and Variant in a hold: the highest of their own
    /// prices (units bought one after another cost the NPC a little more each).
    /// </summary>
    public static int SamePriceForAll(ItemInstance item, IEnumerable<ItemInstance> hold, Func<ItemInstance, int> unitPrice)
    {
        int best = unitPrice(item);
        if (hold != null)
            foreach (ItemInstance other in hold)
                if (other != null && other != item && other.itemId == item.itemId && other.variantId == item.variantId)
                    best = Math.Max(best, unitPrice(other));
        return best;
    }

    /// <param name="price">The NPC's set price for one item in this kind of trade.</param>
    /// <param name="fuelPrice">What the NPC charges for the offer's fuel (FuelAsks).</param>
    public static NpcVerdict Judge(TradeOffer offer, NpcTraderArchetype archetype,
        Func<ItemInstance, int> price, out int counterPrice, out ItemInstance refused, int fuelPrice = 0)
    {
        counterPrice = 0;
        refused = null;
        if (offer.kind != OfferKind.Buy)
        {
            if (offer.fuel > 0)
                return NpcVerdict.CantCarry; // no tank to put it in
            // Items come to the NPC: it must carry their kind
            foreach (string id in offer.instanceIds)
            {
                ItemInstance item = offer.ItemGiver.FindCargo(id);
                if (item != null && archetype != null && !archetype.Allows(item.Definition))
                {
                    refused = item;
                    return NpcVerdict.CantCarry;
                }
            }
        }

        switch (offer.kind)
        {
            case OfferKind.Sell:
                foreach (string id in offer.instanceIds)
                    counterPrice += Math.Max(0, price(offer.ItemGiver.FindCargo(id)));
                return offer.credits <= counterPrice ? NpcVerdict.Accept : NpcVerdict.PayLess;
            case OfferKind.Buy:
                counterPrice = Math.Max(0, fuelPrice);
                foreach (string id in offer.instanceIds)
                {
                    ItemInstance item = offer.ItemGiver.FindCargo(id);
                    if (item != null)
                        counterPrice += Math.Max(0, price(item));
                }
                return offer.credits >= counterPrice ? NpcVerdict.Accept : NpcVerdict.WantMore;
            default:
                return NpcVerdict.Accept;
        }
    }
}
