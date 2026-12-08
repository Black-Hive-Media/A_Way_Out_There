using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Passengers aboard this ship talk on its comms (passenger_lines.csv): a hello when they board and
/// a line now and then during the trip. Boarding at a port happens while comms is hidden, so the
/// hello waits until the ship is back in space. The thank-you shows on the port's Deliveries tab.
/// </summary>
[RequireComponent(typeof(Ship))]
public class PassengerChatter : MonoBehaviour
{
    [SerializeField, Required] private GameSession session;
    [Tooltip("Seconds between passenger lines (a random time in this range).")]
    [SerializeField, Min(1)] private float minInterval = 60f;
    [SerializeField, Min(1)] private float maxInterval = 90f;

    private Ship ship;
    private DeliveryService subscribed;
    private readonly List<DeliveryState> waitingHellos = new List<DeliveryState>();
    private float nextChatter;

    private void Awake()
    {
        ship = GetComponent<Ship>();
        Wiring.Check(this);
    }

    private void Start()
    {
        subscribed = session.Deliveries;
        if (subscribed != null)
            subscribed.Started += OnStarted;
        ScheduleNext();
    }

    private void OnDestroy()
    {
        if (subscribed != null)
            subscribed.Started -= OnStarted;
    }

    private void OnStarted(Ship who, DeliveryState state)
    {
        if (who == ship)
            waitingHellos.Add(state);
    }

    private void ScheduleNext() => nextChatter = Time.time + Random.Range(minInterval, Mathf.Max(minInterval, maxInterval));

    private void Update()
    {
        DeliveryService deliveries = session.Deliveries;
        if (deliveries == null)
            return;

        if (waitingHellos.Count > 0)
        {
            DeliveryState hello = waitingHellos[0];
            string line = hello.status == DeliveryStatus.Carrying ? deliveries.Line(hello, PassengerLineDefinition.Moment.Boarding) : "";
            if (line.Length == 0)
                waitingHellos.RemoveAt(0);
            else if (ship.Post(deliveries.NameOf(hello), line))
            {
                waitingHellos.RemoveAt(0);
                ScheduleNext(); // don't chatter right on top of the hello
            }
            return;
        }

        if (Time.time < nextChatter)
            return;
        List<DeliveryState> aboard = deliveries.Carrying(ship.Id);
        if (aboard.Count > 0)
        {
            DeliveryState speaker = aboard[Random.Range(0, aboard.Count)];
            ship.Post(deliveries.NameOf(speaker), deliveries.Line(speaker, PassengerLineDefinition.Moment.Chatter));
        }
        ScheduleNext();
    }
}
