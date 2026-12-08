using System;
using UnityEngine;

/// <summary>How a crew got an item. More sources (Salvaged, Gifted...) come with later steps. Only append.</summary>
public enum AcquisitionSource
{
    Debris,
    Mined,
    /// <summary>Bought at a port market; purchasedPortId and purchasePrice are set.</summary>
    Bought,
    /// <summary>A passenger taken aboard from a port's Deliveries board.</summary>
    Delivery,
}

/// <summary>
/// One physical item: a row in the save's ItemInstance table. Refers to its content only by id
/// (itemId), so content can change without breaking saves. Plain C# so step 5 can serialize it.
/// </summary>
[Serializable]
public class ItemInstance
{
    /// <summary>Value of perishAt when the item doesn't perish.</summary>
    public const double NoPerish = -1;

    public string instanceId;
    public string itemId;
    /// <summary>ItemVariant content id (Glittering, Dented...), or empty for the plain item.</summary>
    public string variantId = "";
    public string shipId = "";
    /// <summary>0..1, 1 = perfect.</summary>
    public float condition = 1f;
    public AcquisitionSource source;
    public string acquiredSystemId = "";
    /// <summary>Empty until split-screen players exist (step 11).</summary>
    public string acquiredByPlayerId = "";
    /// <summary>Sim time (seconds of play) when the item was acquired.</summary>
    public double acquiredAt;
    /// <summary>Port the item was bought at, or empty. With purchasePrice, enforces the buyback rule.</summary>
    public string purchasedPortId = "";
    /// <summary>Price paid at purchasedPortId; 0 if it wasn't bought.</summary>
    public int purchasePrice;
    /// <summary>Sim time the item perishes, or NoPerish.</summary>
    public double perishAt = NoPerish;

    [NonSerialized] private CollectibleItem definition;

    /// <summary>A new instance of a content item, found in systemId at simTime (optionally a variant, at a condition).</summary>
    public static ItemInstance Create(CollectibleItem item, AcquisitionSource source, string systemId, double simTime,
        ItemVariantDefinition variant = null, float condition = 1f)
    {
        if (item == null)
            throw new ArgumentNullException(nameof(item));
        if (string.IsNullOrEmpty(item.Id))
            Debug.LogWarning($"{item.name} has no content id; run Tools > Content > Assign Missing IDs.", item);

        var instance = new ItemInstance
        {
            instanceId = Guid.NewGuid().ToString("N"),
            itemId = item.Id,
            source = source,
            acquiredSystemId = systemId ?? "",
            acquiredAt = simTime,
            variantId = variant != null ? variant.Id : "",
            condition = Mathf.Clamp01(condition),
            definition = item,
        };
        if (item.Perishes)
            instance.perishAt = instance.acquiredAt + item.perishSeconds;
        return instance;
    }

    public bool Perishes => perishAt != NoPerish;

    /// <summary>True once the sim clock has passed perishAt.</summary>
    public bool HasPerished(double now) => Perishes && now >= perishAt;

    /// <summary>
    /// The item goes off: it becomes the perished item, keeping its instance id, history and
    /// purchase fields (so the buyback rule still applies to it). It doesn't perish again.
    /// </summary>
    public void BecomePerished(CollectibleItem perishedItem)
    {
        if (perishedItem == null)
            throw new ArgumentNullException(nameof(perishedItem));
        itemId = perishedItem.Id;
        definition = perishedItem;
        perishAt = NoPerish;
    }

    /// <summary>The content item this instance is, looked up by itemId in the database (cached).</summary>
    public CollectibleItem Resolve(ContentDatabase database)
    {
        if (definition == null && database != null)
            database.TryGet(itemId, out definition);
        return definition;
    }

    /// <summary>
    /// The content item. Set when the instance is made, or by Resolve after loading a save
    /// (SaveRestore and EconomySimulation.ResolveNpcCargo do that); null until then.
    /// </summary>
    public CollectibleItem Definition => definition;

    public int CargoUnits => Definition != null ? Definition.cargoUnitsRequired : 0;

    /// <summary>First 8 characters of the id, for logs and inspectors.</summary>
    public string ShortId => string.IsNullOrEmpty(instanceId) ? "?" : instanceId.Substring(0, Math.Min(8, instanceId.Length));

    public override string ToString() => $"{itemId} [{ShortId}] {source} in {acquiredSystemId} at {acquiredAt:0.0}s";
}
