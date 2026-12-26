using System;
using System.Collections.Generic;

public enum DeliveryStatus
{
    Carrying,
    Delivered,
}

/// <summary>
/// One passenger aboard a ship under a delivery contract (design table DeliveryState). The reward,
/// bonus and deadline are fixed when the contract starts, so content changes never alter a trip
/// already under way.
/// </summary>
[Serializable]
public class DeliveryState
{
    /// <summary>The passenger's ItemInstance.</summary>
    public string instanceId = "";
    public string itemId = "";
    /// <summary>The DeliveryDefinition, or empty for a passenger with no contract row (paid from its item).</summary>
    public string deliveryId = "";
    public string shipId = "";
    public string destinationPortId = "";
    public string dialogKey = "";
    /// <summary>Name from the contract, or empty to use the item's passenger name.</summary>
    public string passengerName = "";
    public double acceptedAt;
    /// <summary>Sim time the bonus window closes.</summary>
    public double bonusUntil;
    public int baseReward;
    public int bonusReward;
    public DeliveryStatus status;
    public double deliveredAt;
    /// <summary>Credits paid on arrival (base plus any bonus).</summary>
    public int paid;
}

/// <summary>What happened when a passenger reached their port.</summary>
public class DeliveryResult
{
    public DeliveryState state;
    public ItemInstance passenger;
    public string name;
    public int reward;
    public int bonus;
    public string thanks;
}

/// <summary>A Board contract a port is offering, with the port it goes to.</summary>
public struct DeliveryOffer
{
    public DeliveryDefinition delivery;
    public SpacePortDefinition destination;
}

public enum DeliveryAcceptResult
{
    Accepted,
    NoRoom,
    NoShip,
}

/// <summary>
/// Delivery contracts for Living Cargo: starts them (pickups in space, port boards), tracks who is
/// aboard, and pays out on arrival. State lives in UniverseState.deliveries. Deliveries never fail.
/// </summary>
public class DeliveryService
{
    private readonly Func<UniverseState> universe;
    private readonly ContentDatabase content;
    private readonly DialogService dialog;

    /// <summary>A passenger came aboard (picked up, or accepted on a board).</summary>
    public event Action<Ship, DeliveryState> Started;

    /// <param name="dialog">Passenger lines; without it passengers stay quiet (tests).</param>
    public DeliveryService(Func<UniverseState> universe, ContentDatabase content, DialogService dialog = null)
    {
        this.universe = universe;
        this.content = content;
        this.dialog = dialog;
    }

    private List<DeliveryState> States => universe().deliveries;

    private IReadOnlyList<T> All<T>() where T : ContentDefinition =>
        content != null ? content.All<T>() : (IReadOnlyList<T>)Array.Empty<T>();

    public static bool IsPassenger(ItemInstance item) => item != null && item.Definition is LivingCargo;

    /// <summary>What arriving at `now` pays: the base always, the bonus inside the window.</summary>
    public static int RewardAt(DeliveryState s, double now, out int bonus)
    {
        bonus = s.bonusReward > 0 && now <= s.bonusUntil ? s.bonusReward : 0;
        return s.baseReward + bonus;
    }

    // ---------------------------------------------------------------- Lookups

    public DeliveryState Find(string instanceId)
    {
        foreach (DeliveryState s in States)
            if (s.instanceId == instanceId)
                return s;
        return null;
    }

    public bool IsCarrying(string shipId)
    {
        foreach (DeliveryState s in States)
            if (s.status == DeliveryStatus.Carrying && s.shipId == shipId)
                return true;
        return false;
    }

    /// <summary>This ship's passengers still aboard, earliest deadline first.</summary>
    public List<DeliveryState> Carrying(string shipId)
    {
        var list = new List<DeliveryState>();
        foreach (DeliveryState s in States)
            if (s.status == DeliveryStatus.Carrying && s.shipId == shipId)
                list.Add(s);
        list.Sort((a, b) => a.bonusUntil.CompareTo(b.bonusUntil));
        return list;
    }

    public SpacePortDefinition Port(string portId) =>
        content != null && content.TryGet(portId, out SpacePortDefinition port) ? port : null;

    public string PortName(string portId)
    {
        SpacePortDefinition port = Port(portId);
        return port == null ? portId : string.IsNullOrWhiteSpace(port.displayName) ? port.name : port.displayName;
    }

    /// <summary>What a contract's passenger is called: its passenger_name, else the Living Cargo's name, else the item's.</summary>
    public static string PassengerName(DeliveryDefinition d)
    {
        if (d == null)
            return "";
        if (!string.IsNullOrWhiteSpace(d.passengerName))
            return d.passengerName;
        if (d.item is LivingCargo living && !string.IsNullOrWhiteSpace(living.passengerName))
            return living.passengerName;
        return d.item == null ? "" : string.IsNullOrWhiteSpace(d.item.itemName) ? d.item.name : d.item.itemName;
    }

    /// <summary>True while a crew carries a passenger from this contract.</summary>
    public bool IsCarried(string deliveryId)
    {
        foreach (DeliveryState s in States)
            if (s.status == DeliveryStatus.Carrying && s.deliveryId == deliveryId)
                return true;
        return false;
    }

    /// <summary>The passenger's name (Fuego), else the item's name.</summary>
    public string NameOf(DeliveryState s)
    {
        if (!string.IsNullOrWhiteSpace(s.passengerName))
            return s.passengerName;
        if (content != null && content.TryGet(s.itemId, out CollectibleItem item))
        {
            if (item is LivingCargo living && !string.IsNullOrWhiteSpace(living.passengerName))
                return living.passengerName;
            return string.IsNullOrWhiteSpace(item.itemName) ? item.name : item.itemName;
        }
        return s.itemId;
    }

    /// <summary>What this passenger says (DialogTriggers.PassengerBoarding, Chatter, Thanks), or empty.</summary>
    public string Line(DeliveryState s, string trigger)
    {
        if (dialog == null)
            return "";
        var ask = new DialogAsk { speaker = SpeakerKind.Passenger, speakerKey = s.dialogKey, listenerId = s.shipId };
        return dialog.Line(trigger, ask, ("name", NameOf(s)), ("port", PortName(s.destinationPortId))).text ?? "";
    }

    // ---------------------------------------------------------------- Destinations and offers

    /// <summary>Where a contract goes when it starts at `from` (never `from` itself), or null.</summary>
    public SpacePortDefinition Destination(DeliveryDefinition d, SpacePortDefinition from)
    {
        if (d.destinationPort != null)
            return d.destinationPort == from ? null : d.destinationPort;
        if (!d.anyPortOfType)
            return null;
        foreach (SpacePortDefinition port in All<SpacePortDefinition>())
            if (port != from && !port.Retired && port.portType == d.destinationPortType && (d.originSystem == null || port.system == d.originSystem))
                return port;
        return null;
    }

    /// <summary>The Board contracts this port offers (only at ports with the Deliveries service).</summary>
    public List<DeliveryOffer> BoardOffers(SpacePortDefinition port)
    {
        var offers = new List<DeliveryOffer>();
        if (port == null || (port.services & SpacePortDefinition.PortServices.Deliveries) == 0)
            return offers;
        foreach (DeliveryDefinition d in All<DeliveryDefinition>())
        {
            if (d.source != DeliveryDefinition.Source.Board || d.item == null)
                continue;
            if (d.originSystem != null && d.originSystem != port.system)
                continue;
            SpacePortDefinition destination = Destination(d, port);
            if (destination != null)
                offers.Add(new DeliveryOffer { delivery = d, destination = destination });
        }
        offers.Sort((a, b) => string.CompareOrdinal(a.delivery.Id, b.delivery.Id));
        return offers;
    }

    // ---------------------------------------------------------------- Starting contracts

    /// <summary>Takes a board passenger aboard: makes the passenger, starts the contract, and loads them.</summary>
    public DeliveryAcceptResult Accept(Ship ship, DeliveryOffer offer, string systemId, double now, out DeliveryState state)
    {
        state = null;
        if (ship == null)
            return DeliveryAcceptResult.NoShip;
        if (!ship.CanFit(offer.delivery.item))
            return DeliveryAcceptResult.NoRoom;

        ItemInstance passenger = ItemInstance.Create(offer.delivery.item, AcquisitionSource.Delivery, systemId, now);
        state = Begin(ship, passenger, offer.delivery, offer.destination, now);
        if (!ship.AddCargo(passenger))
        {
            States.Remove(state);
            state = null;
            return DeliveryAcceptResult.NoRoom;
        }
        Started?.Invoke(ship, state);
        return DeliveryAcceptResult.Accepted;
    }

    /// <summary>
    /// Makes sure a passenger aboard has a contract (a pickup in space, or cargo from an older save).
    /// Returns the contract, or null if the item isn't Living Cargo. Safe to call again.
    /// </summary>
    public DeliveryState EnsureContract(Ship ship, ItemInstance item, string systemId, double now)
    {
        if (ship == null || !IsPassenger(item))
            return null;
        DeliveryState existing = Find(item.instanceId);
        if (existing != null)
        {
            if (existing.status == DeliveryStatus.Carrying)
            {
                existing.shipId = ship.Id;
                // Saves from before the found-anywhere rows booked passengers to a retired port.
                SpacePortDefinition booked = Port(existing.destinationPortId);
                if (booked != null && booked.Retired)
                    existing.destinationPortId = booked.retiredInto.Id;
            }
            return existing;
        }

        DeliveryDefinition d = FoundContractFor(item.itemId, systemId);
        SpacePortDefinition destination = d != null ? Destination(d, null) : item.Definition.targetSpacePort;
        if (destination == null)
        {
            UnityEngine.Debug.LogWarning($"[Deliveries] {item.itemId} has no deliveries.csv Found row or target port; it has nowhere to go.");
            return null;
        }
        DeliveryState state = Begin(ship, item, d, destination, now);
        if (d == null)
        {
            state.baseReward = item.Definition.baseValue;
            state.bonusReward = item.Definition.baseValue / 2;
            state.bonusUntil = now + DeliveryDefinition.DefaultBonusWindowSeconds;
        }
        Started?.Invoke(ship, state);
        return state;
    }

    /// <summary>Contracts for every passenger aboard (after a load, or before landing).</summary>
    public void EnsureContracts(Ship ship, string systemId, double now)
    {
        if (ship == null)
            return;
        foreach (ItemInstance item in ship.State.cargo.ToArray())
            EnsureContract(ship, item, systemId, now);
    }

    private DeliveryDefinition FoundContractFor(string itemId, string systemId)
    {
        DeliveryDefinition anywhere = null;
        foreach (DeliveryDefinition d in All<DeliveryDefinition>())
        {
            if (d.source != DeliveryDefinition.Source.Found || d.item == null || d.item.Id != itemId)
                continue;
            if (d.originSystem != null && d.originSystem.Id == systemId)
                return d;
            if (d.originSystem == null && anywhere == null)
                anywhere = d;
        }
        return anywhere;
    }

    private DeliveryState Begin(Ship ship, ItemInstance passenger, DeliveryDefinition d, SpacePortDefinition destination, double now)
    {
        var state = new DeliveryState
        {
            instanceId = passenger.instanceId,
            itemId = passenger.itemId,
            deliveryId = d != null ? d.Id : "",
            shipId = ship.Id,
            destinationPortId = destination.Id,
            dialogKey = d != null ? d.dialogKey : "",
            passengerName = d != null ? d.passengerName : "",
            acceptedAt = now,
            bonusUntil = d != null ? now + d.bonusWindowSeconds : now,
            baseReward = d != null ? d.baseReward : 0,
            bonusReward = d != null ? d.Bonus : 0,
            status = DeliveryStatus.Carrying,
        };
        States.Add(state);
        return state;
    }

    // ---------------------------------------------------------------- Arrival

    /// <summary>
    /// Lands the ship's passengers bound for this port: takes them off, pays base plus any bonus,
    /// and marks each contract Delivered. Passengers bound elsewhere stay aboard, unless
    /// `endsHere` says their trip may end here too (a community goal moving people in).
    /// </summary>
    public List<DeliveryResult> CompleteAt(Ship ship, SpacePortDefinition port, string systemId, double now,
        Func<DeliveryState, bool> endsHere = null)
    {
        var results = new List<DeliveryResult>();
        if (ship == null || port == null)
            return results;
        EnsureContracts(ship, systemId, now);

        foreach (DeliveryState s in Carrying(ship.Id))
        {
            if (s.destinationPortId != port.Id && (endsHere == null || !endsHere(s)))
                continue;
            ItemInstance passenger = ship.RemoveCargo(s.instanceId);
            if (passenger == null)
                continue;
            int total = RewardAt(s, now, out int bonus);
            ship.AddCredits(total);
            s.status = DeliveryStatus.Delivered;
            s.deliveredAt = now;
            s.paid = total;
            results.Add(new DeliveryResult
            {
                state = s,
                passenger = passenger,
                name = NameOf(s),
                reward = total - bonus,
                bonus = bonus,
                thanks = Line(s, DialogTriggers.PassengerThanks),
            });
        }
        return results;
    }
}
