using System.Collections.Generic;

/// <summary>
/// Market tips NPC ships give when hailed: the item that a port in this system pays best for,
/// compared with the item's base value, among items that come from the asked-about sources.
/// </summary>
public static class CommsTips
{
    public struct Tip
    {
        public CollectibleItem item;
        public SpacePortDefinition port;
        public int price;
    }

    /// <summary>
    /// The best tips (highest price over base value first, then highest price), at most count.
    /// Ports that don't buy the item (price 0) are skipped.
    /// </summary>
    public static List<Tip> Best(IEnumerable<Tip> candidates, int count)
    {
        var list = new List<Tip>();
        foreach (Tip t in candidates)
            if (t.item != null && t.port != null && t.price > 0)
                list.Add(t);
        list.Sort((a, b) =>
        {
            float ra = a.price / (float)System.Math.Max(1, a.item.baseValue);
            float rb = b.price / (float)System.Math.Max(1, b.item.baseValue);
            int byRatio = rb.CompareTo(ra);
            return byRatio != 0 ? byRatio : b.price.CompareTo(a.price);
        });
        if (list.Count > count)
            list.RemoveRange(count, list.Count - count);
        return list;
    }

    /// <summary>Every (item, port, price) pair for items from these sources in this system, at its ports.</summary>
    public static IEnumerable<Tip> Candidates(GameSession session, IEnumerable<ItemSpawnDefinition.Source> sources)
    {
        var items = new HashSet<CollectibleItem>();
        foreach (ItemSpawnDefinition.Source source in sources)
            foreach (CollectibleItem item in session.Items.ItemsFrom(session.CurrentSystemId, source))
                items.Add(item);
        foreach (SpacePortDefinition port in session.Economy.Ports)
        {
            if (port.system == null || port.system.Id != session.CurrentSystemId)
                continue;
            foreach (CollectibleItem item in items)
                if (session.Markets.SellsItem(port.Id, item))
                    yield return new Tip { item = item, port = port, price = session.Markets.PortBuyPrice(port.Id, item) };
        }
    }
}
