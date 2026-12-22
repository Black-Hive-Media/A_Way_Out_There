using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AsteroidSpawner : MonoBehaviour
{
    [Tooltip("Old (before step 11a): the one ship to spawn around. Spawning now follows every ship showing in GameSession.Ships; remove once 11a is confirmed.")]
    public GameObject ship;
    [Tooltip("The pool that makes and recycles asteroids and items.")]
    [SerializeField, Required] private ItemPoolManager pool;
    [Tooltip("The scene's GameSession: asteroids spawn around each of its ships that's showing.")]
    [SerializeField, Required] private GameSession session;
    public GameObject[] asteroidPrefabs;
    public float spawnRadius = 50f;
    public int maxAsteroids = 10;

    [Header("Spawn Controls")]
    public float distanceBetweenSpawnChecks = 50f;
    public float minDistanceFromPlayer = 20f;
    public float maxDistanceFromPlayer = 40f;
    public float itemSpacingRadius = 15f; // "Poisson" spacing
    public LayerMask layersToIgnore;

    private List<GameObject> activeAsteroids = new List<GameObject>();

    [Header("Safe Zone Settings")]
    [Tooltip("Old (before step 16b): the one system's edge. Each system's own edge (Galaxy) is used now; remove once 16b is confirmed.")]
    public Collider2D mapBoundary;
    public int maxSpawnAttempts = 10; // Failsafe to prevent infinite loops

    private void Awake() => Wiring.Check(this);

    void Start()
    {
        //StartCoroutine(MaintainPopulation());
    }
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
    /*IEnumerator MaintainPopulation()
    {
        while (true)
        {
            // Remove any asteroids that were mined/returned to pool
            activeAsteroids.RemoveAll(a => a == null || !a.activeInHierarchy);

            if (activeAsteroids.Count < maxAsteroids)
            {
                TrySpawnItem();
            }

            yield return new WaitForSeconds(2f); // Check every 2 seconds
        }
    }*/

   /* void SpawnAsteroid()
    {
        // 1. Get from your ItemPoolManager (ensure asteroids are in the pool array)
        GameObject asteroid = pool.GetAsteroid();

        // 2. Position it off-screen
        Vector2 randomPos = (Vector2)transform.position + Random.insideUnitCircle.normalized * spawnRadius;
        asteroid.transform.position = randomPos;

        activeAsteroids.Add(asteroid);
    }*/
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
            GameObject asteroid = pool.GetAsteroid();

            asteroid.transform.position = spawnPos;

            activeAsteroids.Add(asteroid);
        }
        else
        {
            // AI Snark: "Sector density too high. Deployment failed."
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        // Draws the inner "No-Spawn" zone
        if (ship == null) return;
        Gizmos.DrawWireSphere(ship.transform.position, minDistanceFromPlayer);

        Gizmos.color = Color.red;
        // Draws the outer "Spawn Limit" zone
        Gizmos.DrawWireSphere(ship.transform.position, maxDistanceFromPlayer);
    }
}
