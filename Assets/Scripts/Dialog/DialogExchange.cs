using System;
using System.Collections.Generic;

/// <summary>
/// Two-way exchanges (step 13b): which replies a crew is offered. Plain C#, so tests can check it.
/// Today there is one exchange, Port Control asking a landing crew what brings them in.
/// </summary>
public static class DialogExchange
{
    /// <summary>
    /// The exchange's replies whose action is available, in order, with any reply doing `first`
    /// moved to the front (Repairs for a worn ship).
    /// </summary>
    public static List<DialogReplyDefinition> Replies(IEnumerable<DialogReplyDefinition> all, string exchangeKey,
        Func<DialogAction, bool> available, DialogAction first = DialogAction.None)
    {
        var replies = new List<DialogReplyDefinition>();
        if (all == null)
            return replies;
        foreach (DialogReplyDefinition r in all)
            if (r != null && r.exchangeKey == exchangeKey && available(r.action))
                replies.Add(r);
        replies.Sort((a, b) =>
        {
            bool aFirst = first != DialogAction.None && a.action == first;
            bool bFirst = first != DialogAction.None && b.action == first;
            if (aFirst != bFirst)
                return aFirst ? -1 : 1;
            return a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.Id, b.Id);
        });
        return replies;
    }

    /// <summary>Whether a port's dock menu has the page a reply opens.</summary>
    public static bool PortOffers(DialogAction action, SpacePortDefinition.PortServices services, bool carryingPassengers)
    {
        switch (action)
        {
            case DialogAction.OpenBuy: return (services & SpacePortDefinition.PortServices.Buy) != 0;
            case DialogAction.OpenUpgrades: return (services & SpacePortDefinition.PortServices.Upgrade) != 0;
            case DialogAction.OpenRepairs: return (services & (SpacePortDefinition.PortServices.Repair | SpacePortDefinition.PortServices.Refuel)) != 0;
            case DialogAction.OpenDeliveries:
                return carryingPassengers || (services & SpacePortDefinition.PortServices.Deliveries) != 0;
            default: return true; // Sell and None: every port has a Sell page
        }
    }

    /// <summary>Hull or any part below half Condition: worth offering Repairs first.</summary>
    public static bool LooksWorn(float hullCondition, IEnumerable<InstalledUpgrade> parts)
    {
        if (hullCondition < 0.5f)
            return true;
        if (parts != null)
            foreach (InstalledUpgrade p in parts)
                if (p != null && p.condition < 0.5f)
                    return true;
        return false;
    }
}
