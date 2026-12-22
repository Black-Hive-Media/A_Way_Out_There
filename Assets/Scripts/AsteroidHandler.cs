using System.Collections.Generic;
using UnityEngine;

public class AsteroidHandler : MonoBehaviour, IMineable
{
    [Header("Drop Settings")]
    [Tooltip("What drops comes from item_spawns.csv (source Asteroid<Size>, for this rock's size).")]
[SerializeField] private int minDropCount = 1;
    [SerializeField] private int maxDropCount = 3;
    [SerializeField] private float scatterForce = 20f;

    [SerializeField] private float health = 5f;
    [SerializeField] private AsteriodSize asteriodSize;
/// <summary>True once this rock has told a too-weak laser so (once per life, so the AI doesn't repeat itself).</summary>
    private bool saidTooBig;
    private ItemPoolManager pool;
    private GameSession session;
    /// <summary>Mining Laser tier of whoever is cutting this rock (gates rare drops).</summary>
    private int minerLaserTier = 1;

    private float currentHealth;
    private bool isDead = false;
    
    [Header("Movement Settings")]
    public float maxDriftSpeed = 2f;
    public float maxTumbleSpeed = 15f;
    [Header("visualFX")]
    public GameObject explosionFX;

    private Rigidbody2D rb;
    private float noiseOffset;
    public enum AsteriodSize
    {
        TinyAsteroids = 0,
        SmallAsteroids = 1,
        MediumAsteroids = 2,
        LargeAsteroids = 3
    }
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }
    /// <summary>Called once by the pool that created this asteroid.</summary>
    public void Init(ItemPoolManager owner, GameSession gameSession)
    {
        pool = owner;
        session = gameSession;
    }

    /// <summary>Back to the pool (mined out, or drifted off the map).</summary>
    public void ReturnToPool()
    {
        if (pool != null)
            pool.ReleaseAsteroid(gameObject);
        else
            gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        currentHealth = health;
        isDead = false;
        saidTooBig = false;

        // 2. Generate a unique seed for this specific "life" of the asteroid
        noiseOffset = Random.Range(0f, 1000f);

        // 3. Give it an initial unique nudge
        // We use a small random vector so they don't all drift the same way
        Vector2 randomNudge = Random.insideUnitCircle * maxDriftSpeed;
        rb.linearVelocity = randomNudge;

        // 4. Give it a random starting rotation speed (Tumble)
        rb.angularVelocity = Random.Range(-maxTumbleSpeed, maxTumbleSpeed);

    }
    void FixedUpdate()
    {
        // 5. Add a "Deep Space Drift"
        // This uses Perlin noise to make the asteroid's path curve slightly over time
        // so it isn't just a boring straight line.
        float noiseX = Mathf.PerlinNoise(Time.time * 0.1f, noiseOffset) - 0.5f;
        float noiseY = Mathf.PerlinNoise(noiseOffset, Time.time * 0.1f) - 0.5f;

        rb.AddForce(new Vector2(noiseX, noiseY) * 0.2f);
    }
    public MineResult OnMined(float damage, float yieldBonus, AsteriodSize maxAsteriodSize, int laserTier)
    {
        if (isDead) return MineResult.Cutting;
        minerLaserTier = Mathf.Max(1, laserTier);

        // Can this laser cut a rock this big? (Checked every time: a better laser may come along.)
        if ((int)maxAsteriodSize < (int)asteriodSize)
        {
            if (saidTooBig)
                return MineResult.Cutting;
            saidTooBig = true;
            return MineResult.TooBig; // the laser's ship says GetBetterLaser
        }

        currentHealth -= damage;

        if (currentHealth <= 0)
        {
            GameObject explosion = Instantiate(explosionFX);
            explosion.transform.position = transform.position;

            isDead = true;
            DropItems(yieldBonus);
            ReturnToPool();
            return MineResult.Depleted;
        }
        return MineResult.Cutting;
    }

    private void DropItems(float yieldBonus)
    {
        // 1. Determine how many items to drop
        // Larger asteroids could have higher base min/max values
        int baseCount = Random.Range(minDropCount, maxDropCount + 1);

        // Apply yield bonus (e.g., Tier 1 Soft Cut Laser)
        int finalCount = Mathf.FloorToInt(baseCount * (1f + yieldBonus));

        if (session == null || session.Items == null)
        {
            Debug.LogError($"{name}: no GameSession (it wasn't made by an ItemPoolManager), so it can't pick drops.", this);
            return;
        }
        ItemSpawnDefinition.Source source = ItemSpawnDefinition.ForAsteroid(asteriodSize);
        string systemId = session.SystemIdAt(transform.position);
        for (int i = 0; i < finalCount; i++)
        {
            CollectibleItem selectedItem = session.Items.PickSpawn(systemId, source, minerLaserTier);
            if (selectedItem == null)
            {
                Debug.LogWarning($"[Spawns] No item_spawns.csv row for {source} in {systemId} (laser tier {minerLaserTier}); {name} dropped nothing.", this);
                return;
            }
            SpawnDroppedItem(selectedItem, session.Items.PickVariant(selectedItem));
        }

    }

    private void SpawnDroppedItem(CollectibleItem itemData, ItemVariantDefinition variant)
    {
        // Use your existing Pool Manager
        if (pool == null)
        {
            Debug.LogError($"{name}: no pool (it wasn't made by an ItemPoolManager), so it can't drop items.", this);
            return;
        }
        GameObject itemObj = pool.GetItem();
       
        if (itemObj == null)
        {
            Debug.LogError("SpawnDroppedItem: Pool returned null!");
            return;
        }

        itemObj.transform.position = transform.position;
        // Setup visuals and data
        //if (itemObj.GetComponent<ItemWorldDisplay>() != null) 
        //{//error on mining here
        itemObj.GetComponent<ItemWorldDisplay>().Setup(itemData, itemObj, AcquisitionSource.Mined, variant);
        //}

        // Add a "scatter" effect so they don't just stack in one spot
        Rigidbody2D rb = itemObj.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            Vector2 randomDir = Random.insideUnitCircle.normalized;
            rb.AddForce(randomDir * scatterForce, ForceMode2D.Impulse);
        }
    }

}
