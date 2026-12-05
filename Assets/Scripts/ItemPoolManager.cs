using UnityEngine;
using UnityEngine.Pool; // 2026 standard API for pooling

/// <summary>
/// Pools asteroids and floating items. It creates them, so it hands each one this pool (Init) and
/// they return themselves with ReturnToPool. Spawners reference it in the Inspector.
/// </summary>
public class ItemPoolManager : MonoBehaviour
{
    private ObjectPool<GameObject> asteroidPool;
    private ObjectPool<GameObject> itemPool; 

    [SerializeField, Required] private GameObject[] asteroidPrefabs;
    [SerializeField, Required] private GameObject itemPrefab;
    [Tooltip("The scene's GameSession: asteroids pick their drops from its item spawn rules.")]
    [SerializeField, Required] private GameSession session;

    private void Awake()
    {
        if (!Wiring.Check(this))
            return;

        asteroidPool = new ObjectPool<GameObject>(
            createFunc: CreateAsteroid,
            actionOnGet: (obj) => obj.SetActive(true),
            actionOnRelease: (obj) => obj.SetActive(false)
        );

      

        // Initialize Item Pool
        itemPool = new ObjectPool<GameObject>(
            createFunc: CreateItem,
            actionOnGet: (obj) => obj.SetActive(true),
            actionOnRelease: (obj) => obj.SetActive(false)
        );
    }
    private GameObject CreateAsteroid()
    {
        GameObject obj = Instantiate(asteroidPrefabs[UnityEngine.Random.Range(0, asteroidPrefabs.Length)]);
        if (obj.TryGetComponent(out AsteroidHandler asteroid))
            asteroid.Init(this, session);
        else
            Debug.LogError($"[Pool] Asteroid prefab {obj.name} has no AsteroidHandler.", this);
        return obj;
    }

    private GameObject CreateItem()
    {
        GameObject obj = Instantiate(itemPrefab);
        if (obj.TryGetComponent(out ItemWorldDisplay item))
            item.Init(this);
        else
            Debug.LogError($"[Pool] Item prefab {obj.name} has no ItemWorldDisplay.", this);
        return obj;
    }

    public GameObject GetAsteroid() => asteroidPool.Get();
    public GameObject GetItem() => itemPool.Get(); 


    // Specific release methods so objects go to the right internal pool
       public void ReleaseAsteroid(GameObject obj)
    {
        // Safety check for 2026: don't release if already in the pool
        if (!obj.activeInHierarchy) return;

        asteroidPool.Release(obj);
    }
    public void ReleaseItem(GameObject obj)
    {
        // Safety check for 2026: don't release if already in the pool
        if (!obj.activeInHierarchy) return;

        itemPool.Release(obj);
    }
}
