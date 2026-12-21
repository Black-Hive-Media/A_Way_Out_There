using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The Co-pilot seat on one ship (step 11b). Hidden until a player takes it from the join prompt.
/// The Co-pilot aims the mining laser and tractor beam with either stick (or the mouse) and fires
/// them with the Pilot's buttons; the Pilot keeps flying. With no Co-pilot, the Pilot runs the tools.
/// Tools only work while the ship flies (not docked, not in the Pilot's hail menu).
/// </summary>
[RequireComponent(typeof(PlayerInput))]
public class CoPilotSeat : MonoBehaviour
{
    [Header("Wiring")]
    [SerializeField, Required] private Ship ship;
    [Tooltip("The crew's view camera, for aiming with the mouse.")]
    [SerializeField, Required] private Camera viewCamera;

    [Header("Actions (Player map)")]
    [SerializeField, Required] private InputActionReference laserAction;
    [SerializeField, Required] private InputActionReference tractorAction;
    [SerializeField, Required] private InputActionReference pullAction;
    [SerializeField, Required] private InputActionReference lookAction;
    [SerializeField, Required] private InputActionReference moveAction;

    [Header("Feel")]
    [Tooltip("How far a stick must be pushed before it aims.")]
    [SerializeField, Range(0.05f, 0.95f)] private float deadZone = 0.35f;
    [Tooltip("How fast the tools swing round, in degrees per second.")]
    [SerializeField, Min(30f)] private float turnSpeed = 540f;
    [Tooltip("Unused since step 13a (dialog_lines.csv CoPilotWelcome); remove once confirmed.")]
    [SerializeField] private string welcomeLine = "Welcome aboard, Co-pilot! You run the laser and the tractor beam.";

    private PlayerInput input;
    private InputAction laser, tractor, pull, look, move;
    private bool started;
    private bool hasAim;
    private Quaternion aim;

    public bool Seated => gameObject.activeSelf;
    public PlayerInput Input => input != null ? input : input = GetComponent<PlayerInput>();

    private bool Flying => ship.IsFlying;

    private void Awake() => Wiring.Check(this);

    private void Start()
    {
        started = true;
        Subscribe(); // after OnEnable, so this seat's PlayerInput has its own copy of the actions
    }

    private void OnEnable()
    {
        if (started)
            Subscribe();
    }

    private void OnDisable() => Unsubscribe();

    /// <summary>Shows the seat and pairs it with the joining player's device.</summary>
    public void Seat(InputDevice device)
    {
        gameObject.SetActive(true);
        if (device is Keyboard)
            Input.SwitchCurrentControlScheme("Keyboard&Mouse", device, Mouse.current);
        else
            Input.SwitchCurrentControlScheme("Gamepad", device);
        ship.Systems.SetSystemActive(false, false);
        ship.Say(DialogTriggers.CoPilotWelcome);
        Debug.Log($"[Crew] {device.displayName} joined as Co-pilot on {ship.Id}.");
    }

    private void Subscribe()
    {
        Unsubscribe();
        laser = PlayerActions.For(Input, laserAction);
        tractor = PlayerActions.For(Input, tractorAction);
        pull = PlayerActions.For(Input, pullAction);
        look = PlayerActions.For(Input, lookAction);
        move = PlayerActions.For(Input, moveAction);
        if (laser != null) { laser.performed += OnLaser; laser.canceled += OnLaser; }
        if (tractor != null) tractor.performed += OnTractor;
        if (pull != null) { pull.started += OnPull; pull.canceled += OnPull; }
    }

    private void Unsubscribe()
    {
        if (laser != null) { laser.performed -= OnLaser; laser.canceled -= OnLaser; }
        if (tractor != null) tractor.performed -= OnTractor;
        if (pull != null) { pull.started -= OnPull; pull.canceled -= OnPull; }
    }

    private void OnLaser(InputAction.CallbackContext context)
    {
        if (Flying)
            ship.Systems.SetSystemActive(context.performed, false);
    }

    private void OnTractor(InputAction.CallbackContext _)
    {
        if (Flying)
            ship.Systems.SetSystemActive(false, true);
    }

    private void OnPull(InputAction.CallbackContext context)
    {
        if (Flying)
            ship.Tractor.Pull(context.started);
    }

    private void Update()
    {
        if (!Flying)
            hasAim = false;
        else if (TryAim(out Vector2 direction))
        {
            hasAim = true;
            aim = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        }
        // Let go of the stick and the tools hold their heading while the ship turns
        Quaternion target = hasAim ? aim : ship.transform.rotation;
        float step = turnSpeed * Time.deltaTime;
        ship.Laser.transform.rotation = Quaternion.RotateTowards(ship.Laser.transform.rotation, target, step);
        ship.Tractor.transform.rotation = Quaternion.RotateTowards(ship.Tractor.transform.rotation, target, step);
    }

    private bool TryAim(out Vector2 direction)
    {
        Vector2 lookValue = look != null ? look.ReadValue<Vector2>() : Vector2.zero;
        Vector2 moveValue = move != null ? move.ReadValue<Vector2>() : Vector2.zero;
        if (Input.currentControlScheme != "Keyboard&Mouse")
            return StickAim(lookValue, moveValue, deadZone, out direction);

        // Keyboard: the movement keys aim; otherwise the tools point at the mouse
        if (StickAim(Vector2.zero, moveValue, deadZone, out direction))
            return true;
        foreach (InputDevice device in Input.devices)
            if (device is Mouse mouse)
            {
                Vector3 screen = mouse.position.ReadValue();
                screen.z = ship.transform.position.z - viewCamera.transform.position.z;
                direction = (Vector2)(viewCamera.ScreenToWorldPoint(screen) - ship.transform.position);
                return direction.sqrMagnitude > 0.01f;
            }
        return false;
    }

    /// <summary>The aim from either stick: the look stick first, then the move stick.</summary>
    public static bool StickAim(Vector2 look, Vector2 move, float deadZone, out Vector2 direction)
    {
        Vector2 stick = look.magnitude >= deadZone ? look : move;
        direction = stick.magnitude >= deadZone ? stick.normalized : Vector2.zero;
        return direction != Vector2.zero;
    }
}
