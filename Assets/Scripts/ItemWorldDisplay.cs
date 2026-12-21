using UnityEngine;
using static CollectibleItem;

public class ItemWorldDisplay : MonoBehaviour
{

    // The actual data reference for this specific instance
    public CollectibleItem itemData { get; private set; }

    /// <summary>Which version of the item this is (Glittering, Dented...), or null for plain.</summary>
    public ItemVariantDefinition Variant { get; private set; }

    /// <summary>How this item came to be floating here (debris field or a mined asteroid).</summary>
    public AcquisitionSource Source { get; private set; } = AcquisitionSource.Debris;
    private Rigidbody2D rb;
    private float seed;
    private ItemPoolManager pool;

    /// <summary>The glow and beam effect on this item's visual (null if the visual has none).</summary>
    public AlphaBeam Glow { get; private set; }

    /// <summary>Called once by the pool that created this item.</summary>
    public void Init(ItemPoolManager owner) => pool = owner;

    /// <summary>Back to the pool (collected, or drifted off the map).</summary>
    public void ReturnToPool()
    {
        if (pool != null)
            pool.ReleaseItem(gameObject);
        else
            gameObject.SetActive(false);
    }

   
    /// <summary>
    /// This is called by the Spawner immediately after getting the object from the pool.
    /// </summary>
    ///
    public void Setup(CollectibleItem data, GameObject parent, AcquisitionSource source = AcquisitionSource.Debris, ItemVariantDefinition variant = null)
    {
        foreach (Transform child in transform)
        {
            Destroy(child.gameObject);
        }

        //Debug.Log(parent.name + "  " + data.name);
        itemData = data;
        Source = source;
        Variant = variant;
        Glow = null;
        rb = GetComponent<Rigidbody2D>();
        seed = Random.value * 100f; // Unique seed for Perlin noise

        // Initial "nudge" into space
        rb.linearVelocity = Random.insideUnitCircle * itemData.driftSpeed;
        rb.angularVelocity = Random.Range(-itemData.rotationSpeed, itemData.rotationSpeed);
       
        GameObject visualPrefab = variant != null && variant.prefabOverride != null ? variant.prefabOverride : data.visualPrefab;
        if (visualPrefab != null)
        {
            GameObject visual = Instantiate(visualPrefab, transform);

            // 3. Reset local position/rotation to align with the parent
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            Glow = visual.GetComponent<AlphaBeam>(); // on the root of the visual it just made
            if (Glow != null)
            {
                Sprite art = variant != null && variant.worldSprite != null ? variant.worldSprite : data.worldSprite;
                Glow.SetBodySprite(art);
                bool variantHasArt = variant != null && variant.worldSprite != null;
                Glow.SetTint(variant != null && !variantHasArt ? variant.tint : Color.white);
            }
        }
        // Update the visuals based on the ScriptableObject
        /*if (spriteRenderer != null && data.visualPrefab != null)
        {
            spriteRenderer.sprite = data.visualPrefab;
        }*/


        // Optional: Update the name of the object for easier debugging
        gameObject.name = $"Item_{data.itemName}";
    }

    /// <summary>The ship AI's line for picking this item up, or null for none.</summary>
    public string PickupLine()
    {
        if (itemData is LivingCargo cargo && cargo.isHostile)
            return DialogTriggers.PickedUpOutlaw;
        if (itemData != null && itemData.targetSpacePort != null && itemData.targetSpacePort.portType == SpacePortDefinition.PortType.Refinery)
            return DialogTriggers.PickedUpDirt;
        return null;
    }
    void FixedUpdate()
    {
        if (itemData == null) return;
        //if there is a parent, then we don't need movement
        if (gameObject.transform.parent != null) { return; }

        switch (itemData.movementStyle)
        {
            case MovementStyle.HeavyDrift: // Raw Minerals
                                           // High linear drag in Inspector, minimal torque
                rb.AddForce(Vector2.down * 0.1f); // Subtle "gravity" pull
                break;

            case MovementStyle.UnstableTumble: // Ship Parts
                                               // Sharp rotation changes using Perlin Noise
                if (Mathf.PerlinNoise(Time.time, seed) > 0.7f)
                    rb.AddTorque(Random.Range(-5f, 5f), ForceMode2D.Impulse);
                break;

            case MovementStyle.OrganicBob: // Medical
                                           // Soft sine wave bobbing
                float bob = Mathf.Sin(Time.time + seed) * 0.5f;
                rb.AddForce(Vector2.up * bob);
                rb.angularVelocity = Mathf.Lerp(rb.angularVelocity, 0, Time.fixedDeltaTime);
                break;

            case MovementStyle.ErraticThruster: // Living Cargo
                                                // Sudden micro-bursts
                if (Random.value < 0.01f) // 1% chance per physics step
                {
                    Vector2 burst = Random.insideUnitCircle * 5f;
                    rb.AddForce(burst, ForceMode2D.Impulse);
                    
                }
                break;

            case MovementStyle.Anomalous: // Rare Items
                                          // Orbiting a point or "Phase Shifting" (teleporting slightly)
                Vector2 orbit = new Vector2(Mathf.Cos(Time.time), Mathf.Sin(Time.time)) * 2f;
                rb.MovePosition(rb.position + orbit * Time.fixedDeltaTime);
                break;
        }
    }
}