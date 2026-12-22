using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;


public class CollectibleItemSpawner : MonoBehaviour
{
    [Tooltip("Old (before step 11a): the one ship to spawn around. Spawning now follows every ship showing in GameSession.Ships; remove once 11a is confirmed.")]
    public GameObject ship;
    [Tooltip("The pool that makes and recycles asteroids and items.")]
    [SerializeField, Required] private ItemPoolManager pool;
    [Header("Spawn Controls")]
    public float distanceBetweenSpawnChecks = 50f;
    public float minDistanceFromPlayer = 20f;
    public float maxDistanceFromPlayer = 40f;
    public float itemSpacingRadius = 15f; // "Poisson" spacing

    [Tooltip("The scene's GameSession: items come from its item spawn rules (item_spawns.csv, source DebrisField).")]
    [SerializeField, Required] private GameSession session;

    public LayerMask layersToIgnore; // Set "MapBoundary" layer here in Inspector
    [Header("Safe Zone Settings")]
    [Tooltip("Old (before step 16b): the one system's edge. Each system's own edge (Galaxy) is used now; remove once 16b is confirmed.")]
    public Collider2D mapBoundary;
    public int maxSpawnAttempts = 10; // Failsafe to prevent infinite loops


    private void Awake() => Wiring.Check(this);

    void Update()
    {
        // Every ship that's showing (step 11a) gets spawns around it once it's this far from the spawner.
        foreach (Ship crew in session.Ships)
        {
            if (crew == null || !crew.isActiveAndEnabled)
                continue;
            if (Vector2.Distance(crew.transform.position, transform.position) >= distanceBetweenSpawnChecks)
                TrySpawnItem(crew.transform.position);
        }
    }

    void TrySpawnItem(Vector2 around)
    {
        Vector2 spawnPos = Vector2.zero;
        bool isValid = false;
        int attempts = 0;

        // 1. Loop until we find a spot inside the boundary
        while (!isValid && attempts < maxSpawnAttempts)
        {
            attempts++;

            // Pick a random spot (using your existing circular/distance logic)
            spawnPos = around + (Random.insideUnitCircle.normalized *
                       Random.Range(minDistanceFromPlayer, maxDistanceFromPlayer));

            // 2. CHECK: Is this specific point inside the map's collider?
            // Note: For CompositeColliders, set "Geometry Type" to "Polygons" for this to work.
            if (session.Galaxy.Inside(spawnPos))
            {
                // 3. SECOND CHECK: Is it clear of other asteroids/items?
                if (!Physics2D.OverlapCircle(spawnPos, itemSpacingRadius, ~layersToIgnore))
                {
                    isValid = true;
                }
            }
        }

        // 4. Success? Spawn it.
        if (isValid)
        {
            string systemId = session.SystemIdAt(spawnPos);
            CollectibleItem selectedData = session.Items.PickSpawn(systemId, ItemSpawnDefinition.Source.DebrisField, 1);
            if (selectedData == null)
            {
                Debug.LogWarning($"[Spawns] No item_spawns.csv row for DebrisField in {systemId}; nothing spawned.", this);
                return;
            }
            SpawnItemWorldObject(selectedData, session.Items.PickVariant(selectedData), spawnPos);
        }
    }
    void SpawnItemWorldObject(CollectibleItem data, ItemVariantDefinition variant, Vector2 position)
    {
        // Use Object Pooling here for performance in 2026
        /* GameObject itemObj = pool.GetFromPool();
         itemObj.transform.position = position;
         itemObj.GetComponent<ItemWorldDisplay>().Setup(data);*/
        // 1. Get the generic GameObject from the pool
        GameObject itemObj = pool.GetItem();
        itemObj.transform.position = position;

        
        // 2. Access the ItemWorldDisplay component to inject the ScriptableObject data
        ItemWorldDisplay display = itemObj.GetComponent<ItemWorldDisplay>();
        //Debug.Log(itemObj.name + "  " + data.visualPrefab.ToString());

        if (display != null)
        {
            display.Setup(data, itemObj, AcquisitionSource.Debris, variant);
        }
    }
}

