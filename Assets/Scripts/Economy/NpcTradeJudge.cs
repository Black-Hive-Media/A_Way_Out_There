using System;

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
/// would pay). Gifts it can carry are always welcome. Room and credits are checked later by
/// DockingService.
/// </summary>
public static class NpcTradeJudge
{
    /// <summary>What the NPC pays for an item it could resell for this much.</summary>
    public static int Pays(int resale, float margin) => (int)Math.Floor(resale / (1.0 + margin) + 1e-4); // the epsilon keeps 120 / 1.2 at 100

    /// <summary>What the NPC charges for an item from its hold.</summary>
    public static int Asks(ItemInstance item, int resale, float margin) =>
        Math.Max((int)Math.Ceiling(item.purchasePrice * (1.0 + margin) - 1e-4), Pays(resale, margin));

    /// <param name="resale">The best price the NPC could get for an item at a port.</param>
    public static NpcVerdict Judge(TradeOffer offer, NpcTraderArchetype archetype, float margin,
        Func<ItemInstance, int> resale, out int counterPrice, out ItemInstance refused)
    {
        counterPrice = 0;
        refused = null;
        if (offer.kind != OfferKind.Buy)
        {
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
                    counterPrice += Pays(resale(offer.ItemGiver.FindCargo(id)), margin);
                return offer.credits <= counterPrice ? NpcVerdict.Accept : NpcVerdict.PayLess;
            case OfferKind.Buy:
                foreach (string id in offer.instanceIds)
                {
                    ItemInstance item = offer.ItemGiver.FindCargo(id);
                    if (item != null)
                        counterPrice += Asks(item, resale(item), margin);
                }
                return offer.credits >= counterPrice ? NpcVerdict.Accept : NpcVerdict.WantMore;
            default:
                return NpcVerdict.Accept;
        }
    }
}
