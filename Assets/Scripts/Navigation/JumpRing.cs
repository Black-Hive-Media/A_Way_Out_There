using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A Jump Ring in the scene (step 16b). A crew that flies in is held still while the Ship AI offers
/// the ring's links on the comms panel, each with its fuel cost; links the Hyperdrive can't reach or
/// the tank can't pay for say why. Picking one spends the fuel and moves the ship (both crew) to the
/// destination system's ring. Other ships stay where they are.
/// </summary>
public class JumpRing : MonoBehaviour
{
    [SerializeField, Required] private JumpRingDefinition ring;
    [SerializeField, Required] private GameSession session;
    [Tooltip("Where an arriving ship appears, from the ring's centre (outside its trigger).")]
    [SerializeField] private Vector2 exitOffset = new Vector2(0f, -10f);
    [Tooltip("Seconds between picking a link and arriving.")]
    [SerializeField, Min(0f)] private float jumpSeconds = 0.6f;

    private readonly HashSet<Ship> offering = new HashSet<Ship>();

    public JumpRingDefinition Ring => ring;
    public Vector2 ExitPoint => (Vector2)transform.position + exitOffset;

    /// <summary>"Ring to Blue, Star" for map labels.</summary>
    public string Label
    {
        get
        {
            var names = new List<string>();
            foreach (SolarSystemDefinition s in ring.links)
                if (s != null)
                    names.Add(NameOf(s));
            return names.Count > 0 ? "Ring to " + string.Join(", ", names) : ring.displayName;
        }
    }

    private void Awake() => Wiring.Check(this);

    private float FuelPerUnit => session.Markets != null ? session.Markets.Settings.fuelPerJumpUnit : 2f;

    private static string NameOf(SolarSystemDefinition s) => string.IsNullOrWhiteSpace(s.displayName) ? s.name : s.displayName;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // Only a ship's own hull collider (not its tractor beam trigger)
        if (!collision.TryGetComponent(out Ship ship))
            return;
        if (offering.Contains(ship) || !ship.IsFlying || ship.Rig == null || !ship.Rig.Replies.isActiveAndEnabled)
            return;
        if (session.Docking != null && session.Docking.SessionOf(ship) != null)
            return;
        Offer(ship);
    }

    private void Offer(Ship ship)
    {
        List<JumpOption> options = JumpRules.Options(ring, ship.JumpRange, ship.Fuel, FuelPerUnit);
        SolarSystemDefinition nextStop = session.PlannedRoute(ship)?.NextStop;
        var replies = new List<(string label, System.Action pick)>();
        foreach (JumpOption option in options)
        {
            JumpOption o = option;
            string label = o.destination == nextStop ? $"{LabelFor(o)}, on your route" : LabelFor(o);
            if (o.destination == nextStop)
                replies.Insert(0, (label, () => Picked(ship, o)));
            else
                replies.Add((label, () => Picked(ship, o)));
        }
        replies.Add(("Stay here", () => Stay(ship)));

        offering.Add(ship);
        ship.Input.SwitchCurrentActionMap("UI");
        ship.Say(DialogTriggers.JumpRingOffer, ("fuel", Mathf.FloorToInt(ship.Fuel).ToString()));
        ship.Rig.Replies.Show(replies, () => Stay(ship));
        StartCoroutine(Hold(ship));
    }

    private string LabelFor(JumpOption o)
    {
        string name = session.SystemTitle(o.destination);
        return o.block switch
        {
            JumpBlock.OutOfRange => $"{name} (too far for this Hyperdrive)",
            JumpBlock.NeedsFuel => $"{name} ({o.fuelCost} fuel, not enough)",
            _ => $"{name} ({o.fuelCost} fuel)",
        };
    }

    /// <summary>Keeps the ship still while its crew picks.</summary>
    private IEnumerator Hold(Ship ship)
    {
        while (ship != null && offering.Contains(ship))
        {
            ship.Body.linearVelocity = Vector2.zero;
            ship.Body.angularVelocity = 0f;
            yield return null;
        }
    }

    private void Picked(Ship ship, JumpOption option)
    {
        if (option.block == JumpBlock.OutOfRange)
        {
            ship.Say(DialogTriggers.JumpOutOfRange, ("system", NameOf(option.destination)));
            Release(ship);
            return;
        }
        if (option.block == JumpBlock.NeedsFuel || !ship.TrySpendFuel(option.fuelCost))
        {
            ship.Say(DialogTriggers.JumpNeedsFuel, ("cost", option.fuelCost.ToString()), ("fuel", Mathf.FloorToInt(ship.Fuel).ToString()));
            Release(ship);
            return;
        }
        StartCoroutine(Jump(ship, option));
    }

    private void Stay(Ship ship)
    {
        ship.Say(DialogTriggers.JumpStay);
        Release(ship);
    }

    /// <summary>Flight controls back, with a nudge out of the ring so it doesn't ask again at once.</summary>
    private void Release(Ship ship)
    {
        offering.Remove(ship);
        ship.Input.SwitchCurrentActionMap("Player");
        Vector2 away = ship.Position - (Vector2)transform.position;
        ship.Body.linearVelocity = (away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.down) * 4f;
    }

    private IEnumerator Jump(Ship ship, JumpOption option)
    {
        ship.Say(DialogTriggers.JumpStart, ("system", NameOf(option.destination)));
        yield return new WaitForSeconds(jumpSeconds);

        JumpRing arrival = session.Galaxy.ArrivalRing(option.destination);
        Vector2 to = arrival != null ? arrival.ExitPoint : session.Galaxy.ToWorld(option.destination, Vector2.zero);
        Vector3 delta = (Vector3)(to - ship.Position);
        ship.Body.position = to;
        ship.transform.position = new Vector3(to.x, to.y, ship.transform.position.z);
        ship.Body.linearVelocity = Vector2.zero;
        ship.Body.angularVelocity = 0f;
        ship.Rig.FollowCamera.OnTargetObjectWarped(ship.transform, delta);

        offering.Remove(ship);
        ship.Input.SwitchCurrentActionMap("Player");
        ship.Say(DialogTriggers.JumpArrived, ("system", NameOf(option.destination)), ("fuel", Mathf.FloorToInt(ship.Fuel).ToString()));
        session.RequestAutosave("jump");
    }
}
