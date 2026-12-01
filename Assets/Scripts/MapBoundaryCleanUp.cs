using UnityEngine;

/// <summary>Returns asteroids and items that drift out of the map to their pool.</summary>
public class MapBoundaryCleanUp : MonoBehaviour
{
    private void OnTriggerExit2D(Collider2D other)
    {
        Rigidbody2D body = other.attachedRigidbody;
        if (body == null)
            return;
        if (body.TryGetComponent(out AsteroidHandler asteroid))
            asteroid.ReturnToPool();
        else if (body.TryGetComponent(out ItemWorldDisplay item))
            item.ReturnToPool();
    }
}
