using System.Collections;
using System.Collections.Generic;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI; // Required for UI elements if you use a Slider

public class TractorBeam : MonoBehaviour
{
    [Header("Input Controls (Set in Unity Input Manager)")]
    public string deployButton = "DeployTractorBeam"; // Map to LB/Shift
    public string pullButton = "PullBeam";   // Map to RB/R

    [Header("Beam Settings")]
    public float pullForce = 50f;
    public float heatPerSecond = 10f;
    public float coolRateNormal = 5f;
    public float coolRateOverheat = 1f;
    public float maxHeat = 100f;
    public float playerMoveHeatMultiplier = 0.1f; // Heat increases with player movement
    public float overheatCooldownTime = 3f; // Time before beam can be used after full overheat
    public float beamWidth = 1f; // For item size check
   
    [Header("Pull Settings")]
    public float pullSpeed = 2f; // Units per second
    public float collectionDistance = 0.5f; // When to "absorb" the item
    [Header("Drift Settings")]
    public float driftBackSpeed = 1f; // Usually slower than pullSpeed
    [Header("Idle Break Settings")]
    public float maxIdleTime = 5f; // Seconds before it breaks free
    private float idleTimer = 0f;
    [Header("Shake Settings")]
    public float shakeThreshold = 0.7f; // Shake starts at 70% of maxIdleTime
    public float shakeIntensity = 0.1f; // How violent the shake is

    [Header("UI Reference")]
    //public Slider heatSlider; // Optional: Link to a UI Slider
    public GameObject visualFX;
    public AudioSource audioFX;
    public GameObject shipSuccessFX;
    public GameObject cargoUI;
   

    private float currentHeat = 0f;
    private bool isOverheated = false;
    private bool isBeaming = false;
    private GameObject attachedItem = null;
    private Rigidbody2D playerRb;
    private PolygonCollider2D beamPoly;
    private float lastOverheatTime = -Mathf.Infinity;
    private bool isDeployed = false;
    private List<GameObject> itemsInRange = new List<GameObject>();
    private Vector2 localBeamTip;
    private ItemWorldDisplay attachedDisplay;

    [Header("Wiring")]
    [Tooltip("The ship this beam is mounted on.")]
    [SerializeField, Required] private Ship ship;

    // Inspector values: the beam's stats with no Tractor part installed
    private float basePullSpeed;
    private float baseHeatPerSecond;
    private float baseCoolRateNormal;
    private bool basesCaptured;

    private void CaptureBases()
    {
        if (basesCaptured)
            return;
        basesCaptured = true;
        basePullSpeed = pullSpeed;
        baseHeatPerSecond = heatPerSecond;
        baseCoolRateNormal = coolRateNormal;
    }

    /// <summary>
    /// Sets pull speed, heat and cooling from the installed Tractor part at its condition (0..1).
    /// Stats the part doesn't set, or no part, use the Inspector values.
    /// </summary>
    public void ApplyPart(UpgradeDefinition part, float condition)
    {
        CaptureBases();
        pullSpeed = part != null ? part.EffectiveStat(StatKeys.TractorPullSpeed, condition, basePullSpeed) : basePullSpeed;
        heatPerSecond = part != null ? part.EffectiveStat(StatKeys.BeamHeatRate, condition, baseHeatPerSecond) : baseHeatPerSecond;
        coolRateNormal = part != null ? part.EffectiveStat(StatKeys.TractorCoolRate, condition, baseCoolRateNormal) : baseCoolRateNormal;
    }

    private void Awake()
    {
        CaptureBases();
        Wiring.Check(this);
    }

    void Start()
    {
        playerRb = ship.Body;
        beamPoly = GetComponent<PolygonCollider2D>();
        /*if (heatSlider != null)
        {
            heatSlider.maxValue = maxHeat;
            heatSlider.value = 0f;
        }*/
        ReleaseBeam();
    }
    /// <summary>
    /// Start the Beam
    /// </summary>
    /// <param name="context"></param>
    public void DeployBeam(bool isStarted)//(InputAction.CallbackContext context)
    {
        //check if laser is deployed first
        // 1. Check if the button was just pressed
        if (isStarted)//context.started)
        {
            if (visualFX.activeInHierarchy == false)
            {
                if (!isOverheated)
                {
                    DeployBeam();
                }
            }
            else 
            {
                ReleaseBeam();
            }
        }
        else
        {
            ReleaseBeam();
        }

        // 2. Check if the button was just released
        /*if (context.canceled)
        {
        }*/
    }
    /// <summary>
    /// Reel in the items with the beam, it has already been deployed
    /// </summary>
    /// <param name="context"></param>
    public void PullBeam(InputAction.CallbackContext context)
    {
        if (ship.HasCoPilot)
            return; // the Co-pilot pulls (CoPilotSeat)
        if (context.started)
            Pull(true);
        if (context.canceled)
            Pull(false);
    }

    /// <summary>Reels in while held; only once the beam is deployed.</summary>
    public void Pull(bool held)
    {
        isBeaming = held && isDeployed;
    }
    void Update()
    {
        ManageHeat(isBeaming);

        // Update UI
        //if (heatSlider != null) heatSlider.value = currentHeat;

        // An overheated beam stays locked for overheatCooldownTime, then can be used again
        if (isOverheated)
        {
            if (Time.time - lastOverheatTime >= overheatCooldownTime)
                isOverheated = false;
            return;
        }
    }

    void BreakFree()
    {
        idleTimer = 0f;
        
        

        ReleaseBeam(); // Use your existing release logic to unparent and reset physics
                       // Optional: Add a small "pop" force so it doesn't just sit there
    }
    void ApplyWarningShake(float intensity)
    {
        if (attachedDisplay != null && attachedDisplay.itemData.movementStyle == CollectibleItem.MovementStyle.ErraticThruster)
        {
            ship.Say(DialogTriggers.PassengerResisting);
        }
        // Apply a random jitter offset to the local position
        Vector3 shakeOffset = (Vector3)Random.insideUnitCircle * shakeIntensity * intensity;
        attachedItem.transform.localPosition = (Vector3)localBeamTip + shakeOffset;
    }
    /// <summary>
    /// Pull item towards the ship if holding down reel
    /// Otherwise it should float back out to tip at a slower pace than reeling in
    /// </summary>
    void FixedUpdate()
    {
        if (isDeployed == false)
        {
            return;
        }
        if (attachedItem == null) { return; }
        
        bool isAtTip = attachedItem.transform.localPosition == (Vector3)localBeamTip;

        if (!isBeaming && isAtTip)
        {
            //Debug.Log(idleTimer + "   not beam and at tip" + maxIdleTime * shakeThreshold);
            // Item is idle at the tip, start the countdown
            idleTimer += Time.deltaTime;
            // Start shaking if we are past the threshold
            if (idleTimer > maxIdleTime * shakeThreshold)
            {
                // Calculate intensity (gets stronger as idleTimer approaches max)
                float currentIntensity = Mathf.InverseLerp(maxIdleTime * shakeThreshold, maxIdleTime, idleTimer);
                ApplyWarningShake(currentIntensity);
            }

            if (idleTimer >= maxIdleTime)
            {
                BreakFree();
            }
           
        }

        if (isBeaming)
        {
            Rigidbody2D itemRb = attachedItem.GetComponent<Rigidbody2D>();

            idleTimer = 0;
            // Set external velocity to zero once 'attached'
            itemRb.linearVelocity = Vector2.zero; // This fulfills the design requirement
            itemRb.angularVelocity = 0f;

            float distance = Vector2.Distance(transform.position, attachedItem.transform.position);

            if (distance < 0.5f) // Success threshold
            {
                CollectItem(attachedItem);
            }
            else
            {
                
                attachedItem.transform.localPosition = Vector2.MoveTowards(
                    attachedItem.transform.localPosition,Vector2.zero, pullSpeed * Time.deltaTime);

                // 2. Check if it's close enough to be "beamed in"
                if (attachedItem.transform.localPosition.magnitude < collectionDistance)
                {
                    CollectItem(attachedItem);
                }
            }
            // Add extra heat based on player movement (friction)
            currentHeat += playerRb.linearVelocity.magnitude * playerMoveHeatMultiplier * Time.deltaTime;

            if (attachedDisplay != null && attachedDisplay.Glow != null)
            {
                attachedDisplay.Glow.UpdateColor(currentHeat, 2.0f);
            }
            
            if (currentHeat >= maxHeat)
            {
                OverheatBeam();
            }
        }
        else
        {
            
            // DRIFTING BACK TO TIP
            attachedItem.transform.localPosition = Vector2.MoveTowards(
                attachedItem.transform.localPosition,
                localBeamTip,
                driftBackSpeed * Time.deltaTime
            );
        }

    }
    void CollectItem(GameObject item)
    {
        // 1. Get the item data (assuming you have an Item component)
        ItemWorldDisplay data = item.GetComponent<ItemWorldDisplay>();

        // 2. Make the item instance (how it was found, where, when) and add it to the ship
        GameSession session = ship.Session;
        ItemInstance instance = ItemInstance.Create(data.itemData, data.Source, session.CurrentSystemId, session.Clock.Now,
            data.Variant, session.Items.PickCondition(data.Variant));
        if (ship.AddCargo(instance))
        {
            session.Record(data.Source == AcquisitionSource.Mined ? LedgerEvent.Mined : LedgerEvent.Collected,
                instance, toShipId: ship.Id);

            string line = data.PickupLine();
            if (line != null)
                ship.Say(line);

            //Return this object to the pool so it can be reused
            data.ReturnToPool();
        }
        // 3. Clean up
        ReleaseBeam();

        // 4. Feedback (Optional)
        
        shipSuccessFX.SetActive(true);
        StartCoroutine(TurnOffSuccessFX(5f));
    }
    IEnumerator TurnOffSuccessFX(float waitTime)
    {
        // Pause execution for the specified duration
        yield return new WaitForSeconds(waitTime);
        shipSuccessFX.SetActive(false);
    }
    void OnTriggerStay2D(Collider2D other)
    {
        OnCheckTrigger(other);
    }
    void OnTriggerEnter2D(Collider2D other)
    {
        OnCheckTrigger(other);
    }
    void OnCheckTrigger(Collider2D other)
    {
        if (isDeployed == false)
        {
            return;
        }

        if (itemsInRange.Count >= 1 ) { return; }

        float maxBeamWidth = beamPoly.bounds.size.x;

        Rigidbody2D otherBody = other.attachedRigidbody;
        if (otherBody != null && otherBody.TryGetComponent(out ItemWorldDisplay display))
        {
            Collider2D itemCol = other.GetComponent<Collider2D>();
            float itemSize = Mathf.Max(itemCol.bounds.size.x, itemCol.bounds.size.y);

            //Debug.Log(itemSize + " <= " + maxBeamWidth);
            if (itemSize <= maxBeamWidth)
            {
                attachedItem = other.gameObject;
                attachedDisplay = display;
                Rigidbody2D itemRb = other.GetComponent<Rigidbody2D>();
                itemRb.linearVelocity = Vector2.zero;
                itemRb.angularVelocity = 0f;

                StartSnap(attachedItem);
                
                //lock ship movement
                playerRb.linearVelocity = Vector2.zero;
                playerRb.angularVelocity = 0f;

                //TURN ON FX
                if (display.Glow != null)
                    display.Glow.SetTractored(true);

            }
            itemsInRange.Add(other.gameObject);

            // If this is the item we just locked onto, freeze it immediately
           /* if (isBeaming && other.gameObject == attachedItem)
            {
                Rigidbody2D itemRb = other.GetComponent<Rigidbody2D>();
                itemRb.linearVelocity = Vector2.zero;
                itemRb.angularVelocity = 0f;
            }*/
        }
    }
    private Coroutine snappingCoroutine;

    void SetRestPosition()
    {
        localBeamTip = attachedItem.transform.localPosition;
    }
    void StartSnap(GameObject item)
    {
        // Stop any existing snap if we switch targets rapidly
        if (snappingCoroutine != null) StopCoroutine(snappingCoroutine);
        snappingCoroutine = StartCoroutine(SnapToBeamTip(item));
    }
    IEnumerator SnapToBeamTip(GameObject item)
    {        
        float elapsed = 0;
        float duration = 0.25f; // How long the "ease in" takes
        Vector3 startPos = item.transform.position;
        Rigidbody2D itemRb = item.GetComponent<Rigidbody2D>();

        // Temporarily disable physics so it doesn't fight the movement
        itemRb.bodyType = RigidbodyType2D.Kinematic;
        itemRb.linearVelocity = Vector2.zero;
        
        while (elapsed < duration)
        {
            if (item == null) yield break; // Safety if item is destroyed

            // Calculate the current "Tip" position (adjust 2f to your beam length)
            Vector3 currentTip = GetBeamTipWorldPosition();

            // Smoothly interpolate position
            item.transform.position = Vector3.Lerp(startPos, currentTip, elapsed / duration);

            elapsed += Time.deltaTime;
            yield return null;
        }

        // Lock it perfectly at the end
        item.transform.position = GetBeamTipWorldPosition();
        item.transform.SetParent(this.transform, true);
        
        SetRestPosition();
    }
    Vector3 GetBeamTipWorldPosition()
    {
        PolygonCollider2D poly = beamPoly; // Reference to your beam collider
        Vector2 localTip = poly.points[0];
        float maxDistance = 0f;

        // Find the point furthest from the ship in the local Y axis
        foreach (Vector2 point in poly.points)
        {
            if (point.y > maxDistance)
            { // Change to .x if your ship faces right
                maxDistance = point.y;
                localTip = point;
            }
        }

        // Convert the local vertex point to a world position
        return poly.transform.TransformPoint(localTip);
    }
    void DeployBeam()
    {
        isDeployed = true;
        visualFX.SetActive(true);
        audioFX.Play();
    }

    void ReleaseBeam()
    {
        isDeployed = false;
        isBeaming = false;

       
        visualFX.SetActive(false);
        audioFX.Stop();

        //release anything in the beam
        ReleaseItemsInBeam();
    }

    void ManageHeat(bool pulling)
    {
       
        if (pulling)
        {
            if (isDeployed) 
            { 
                currentHeat += heatPerSecond * Time.deltaTime;
            }
            
        }
        else
        {
            // Faster cool down if managed (not overheated)
            currentHeat -= coolRateNormal * Time.deltaTime;
        }
        currentHeat = Mathf.Clamp(currentHeat, 0f, maxHeat);

        if (currentHeat >= maxHeat)
        {
            OverheatBeam();
        }
    }

    /// <summary>Beam heat, 0 (cool) to 1 (overheats), for the HUD.</summary>
    public float Heat01 => maxHeat > 0f ? Mathf.Clamp01(currentHeat / maxHeat) : 0f;

    /// <summary>True while the beam is locked after an overheat.</summary>
    public bool IsOverheated => isOverheated;

    /// <summary>True while the beam is out (the HUD shows heat then).</summary>
    public bool IsDeployed => isDeployed;

    /// <summary>True while this beam holds the item (bumping your own catch causes no wear).</summary>
    public bool IsHolding(ItemWorldDisplay item) => item != null && attachedDisplay == item;

    void OverheatBeam()
    {
        if (!isOverheated)
            ship.TakeWear(WearRuleDefinition.Source.TractorOverheat); // once per overheat
        isOverheated = true;
        lastOverheatTime = Time.time;
        // Implosion effect: apply a strong, outward force and torque
        ReleaseItemsInBeam();
        ReleaseBeam(); // Detach the item immediately
    }

    private void ReleaseItemsInBeam()
    {
        if (attachedItem != null)
        {
            if (attachedDisplay != null && attachedDisplay.Glow != null)
            {
                attachedDisplay.Glow.SetTractored(false);
                attachedDisplay.Glow.UpdateColor(0, 2.0f);
            }

            attachedItem.transform.SetParent(null, true);

            attachedItem = null;
            attachedDisplay = null;

        }
        for (int i = 0;  i < itemsInRange.Count; i++)
        {
            itemsInRange[i].transform.SetParent(null, false);

            Rigidbody2D itemRb = itemsInRange[i].GetComponent<Rigidbody2D>();
            Vector2 directionFromPlayer = (itemsInRange[i].transform.position - transform.position).normalized;
            itemRb.bodyType = RigidbodyType2D.Dynamic;
            itemRb.AddForce(directionFromPlayer * 100f); // Send item spiraling into space
            itemRb.AddTorque(100f);

            itemsInRange.RemoveAt(i);
        }
        

    }
}
