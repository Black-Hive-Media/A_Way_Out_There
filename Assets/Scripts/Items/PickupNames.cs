using System.Collections.Generic;
using System.Text;

/// <summary>
/// Names a batch of items that went into the hold together, for the Ship AI's pickup line:
/// "Gold", "3 Gold", "2 Glittering Gold and Tritanium", "Gold, Tritanium and Bandages".
/// Names keep the order they first came aboard.
/// </summary>
public static class PickupNames
{
    public static string Describe(IEnumerable<string> names)
    {
        var order = new List<string>();
        var counts = new Dictionary<string, int>();
        foreach (string name in names)
        {
            if (string.IsNullOrEmpty(name))
                continue;
            if (counts.TryGetValue(name, out int n))
                counts[name] = n + 1;
            else
            {
                counts[name] = 1;
                order.Add(name);
            }
        }

        var text = new StringBuilder();
        for (int i = 0; i < order.Count; i++)
        {
            if (i > 0)
                text.Append(i == order.Count - 1 ? " and " : ", ");
            int count = counts[order[i]];
            if (count > 1)
                text.Append(count).Append(' ');
            text.Append(order[i]);
        }
        return text.ToString();
    }
}
