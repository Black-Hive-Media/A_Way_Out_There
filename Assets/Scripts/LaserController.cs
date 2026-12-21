using UnityEngine;
using MaxAsteriodSizeCapable = AsteroidHandler.AsteriodSize;

public enum MineResult
{
    /// <summary>Still cutting (or nothing to say).</summary>
    Cutting,
    /// <summary>Mined out this frame.</summary>
    Depleted,
    /// <summary>Too big for this laser (reported once per rock).</summary>
    TooBig,
}

public interface IMineable
{
    MineResult OnMined(float damage, float yieldBonus, MaxAsteriodSizeCapable canHandleSize, int laserTier);
}

public class LaserController : MonoBehaviour
{
    [Tooltip("The ship this laser is mounted on (it speaks the AI lines about mining).")]
    [SerializeField, Required] private Ship ship;

    [Tooltip("Layers the beam can hit (asteroids).")]
    [SerializeField] private LayerMask targetLayers;

    [Header("Stats with no part installed (the installed Mining Laser part overrides these)")]
    [SerializeField] private float baseMiningSpeed = 1f;
    [SerializeField] private float baseBeamWobble = 0.1f;
    [SerializeField] private float baseBonusYield = 0f;
    [SerializeField] private MaxAsteriodSizeCapable baseMaxAsteroidSize = MaxAsteriodSizeCapable.TinyAsteroids;

    // Live stats, set by ApplyPart
    private float miningSpeed;
    private float beamWobble;
    private float bonusYield;
    private MaxAsteriodSizeCapable maxAsteroidSize;
    private float beamRange;
    private bool statsReady;

    public float MiningSpeed { get { EnsureStats(); return miningSpeed; } }
    public float BeamWobble { get { EnsureStats(); return beamWobble; } }
    public float BonusYield { get { EnsureStats(); return bonusYield; } }
    public MaxAsteriodSizeCapable MaxAsteroidSize { get { EnsureStats(); return maxAsteroidSize; } }
    public float BeamRange { get { EnsureStats(); return beamRange; } }

    private bool isFiring = false;
    [Header("Visuals")]
    [SerializeField] private LineRenderer beamLine;

    [SerializeField] private float maxBeamDistance = 10f;
    [Header("Impact Visuals")]
    [SerializeField] private GameObject impactEffect;
    [Header("Sprite Core Visual")]
    [SerializeField] private GameObject beamParent;
    [SerializeField] private Transform beamSprite; // The Transform of your Core Sprite
    [SerializeField] private float beamThickness = 0.5f;
    private void Awake() => Wiring.Check(this);

    void Update()
    {
        if (isFiring)
        {
            UpdateLaserVisuals();
        }
        else
        {
            beamLine.enabled = false;
            beamParent.SetActive(false);
        }

    }
    private void EnsureStats()
    {
        if (!statsReady)
            ApplyPart(null, 1f);
    }

    /// <summary>
    /// Sets the laser's stats from the installed Mining Laser part at its condition (0..1).
    /// Stats the part doesn't set, or no part at all, use the base values above.
    /// </summary>
    public void ApplyPart(UpgradeDefinition part, float condition)
    {
        statsReady = true;
        float range0 = maxBeamDistance;
        if (part == null)
        {
            miningSpeed = baseMiningSpeed;
            beamWobble = baseBeamWobble;
            bonusYield = baseBonusYield;
            maxAsteroidSize = baseMaxAsteroidSize;
            beamRange = range0;
            return;
        }
        miningSpeed = part.EffectiveStat(StatKeys.MiningSpeed, condition, baseMiningSpeed);
        beamWobble = part.EffectiveStat(StatKeys.BeamWobble, condition, baseBeamWobble);
        bonusYield = part.EffectiveStat(StatKeys.BonusYield, condition, baseBonusYield);
        beamRange = part.EffectiveStat(StatKeys.BeamRange, condition, range0);
        // Rock size is a hard limit, so wear doesn't lower it.
        maxAsteroidSize = part.TryGetStat(StatKeys.MaxAsteroidSize, out float size)
            ? (MaxAsteriodSizeCapable)Mathf.Clamp(Mathf.RoundToInt(size), 0, 3)
            : baseMaxAsteroidSize;
    }
    void UpdateLaserVisuals()
    {
        beamParent.SetActive(true);
        beamLine.enabled = true;

        // 1. Get our "Wobbly" direction from the method we wrote earlier
        Vector2 direction = ApplyWobble(transform.up, BeamWobble);

        // 2. Perform a Raycast to see where the beam should stop
        RaycastHit2D hit = Physics2D.Raycast(transform.position, direction, BeamRange, targetLayers);

        // 3. Set the start of the line (The ship's gun)
        beamLine.SetPosition(0, transform.position);
        

        // 4. Set the end of the line
        if (hit.collider != null)
        {
            beamLine.SetPosition(1, hit.point);
            // Stop at the object we hit
            impactEffect.transform.position = hit.point;

            // 2. Rotate it to face away from the surface (using the Normal)
            // This makes sparks fly OUT of the asteroid
            impactEffect.transform.up = hit.normal;

            impactEffect.SetActive(true);

            UpdateBeamSprite(transform.position, hit.point);
            // Tier 1 Logic: Actually mine the target
            if (hit.collider.gameObject != null) 
            {
                MineTarget(hit.collider.gameObject);
            }
        }
        else
        {
            // If we hit nothing, draw the beam to its maximum range
            Vector3 maxPos = (Vector3)((Vector2)transform.position + (direction * BeamRange));
            beamLine.SetPosition(1, maxPos);
            UpdateBeamSprite(transform.position, maxPos); 
            impactEffect.SetActive(false);
        }
    } 
    void UpdateBeamSprite(Vector3 start, Vector3 end)
    {
        //float distance = Vector2.Distance(start, end);
        float distance = Vector2.Distance(start, end) * 1.25f;

        // 1. Get the sprite's actual width in world units at scale 1
        float spriteWidth = beamSprite.GetComponent<SpriteRenderer>().sprite.bounds.size.x;

        // 2. Calculate the normalized scale: Distance divided by Width
        float targetScaleX = distance / (spriteWidth);

        // 3. Apply the normalized scale
        beamSprite.localScale = new Vector3(targetScaleX, beamThickness, 1f);

        // Position and rotation remain at start/pivot
        beamSprite.position = start;

        Vector3 dir = end - start;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        beamSprite.rotation = Quaternion.Euler(0, 0, angle);

    }
    private Vector2 ApplyWobble(Vector2 originalDirection, float wobbleIntensity)
    {
        // 1. Exit early if there is no wobble (Tier 1 Stabilized Upgrade)
        if (wobbleIntensity <= 0) return originalDirection;

        // 2. Use Time and PerlinNoise to get a smooth "wavering" value between -1 and 1
        // We use different 'seeds' (10.5 and 20.5) to ensure X and Y wobble differently
        float noiseX = (Mathf.PerlinNoise(Time.time * 5f, 10.5f) * 2f) - 1f;
        float noiseY = (Mathf.PerlinNoise(Time.time * 5f, 20.5f) * 2f) - 1f;

        // 3. Scale the noise by the Intensity from your ScriptableObject
        Vector2 offset = new Vector2(noiseX, noiseY) * wobbleIntensity;

        // 4. Return the new direction (original + the wobble)
        return (originalDirection + offset).normalized;
    }

    void MineTarget(GameObject target)
    {
        // 1. Try to get the IMineable component
        IMineable mineable = target.GetComponent<IMineable>();

        if (mineable != null)
        {
            // 2. Calculate damage based on frame time so mining is "per second"
            float damageThisFrame = MiningSpeed * Time.deltaTime;

            // 3. Pass stats to the object
            UpgradeDefinition part = ship.GetInstalled(UpgradeSlot.MiningLaser);
            MineResult result = mineable.OnMined(damageThisFrame, BonusYield, MaxAsteroidSize, part != null ? part.tier : 1);

            // 4. AI feedback through this laser's ship
            if (result == MineResult.Depleted)
                ship.Say(DialogTriggers.AsteroidDestroyed);
            else if (result == MineResult.TooBig)
                ship.Say(DialogTriggers.GetBetterLaser);
        }
    }
    public void Fire(bool doFire)//(InputAction.CallbackContext context)
    {
        isFiring = doFire;
        // 1. Check if the button was just pressed
        /*if (context.started)
        {
            isFiring = true;
        }

        // 2. Check if the button was just released
        if (context.canceled)
        {
            isFiring = false;
        }*/
    }

}

