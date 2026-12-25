using System;
using System.Collections.Generic;
using UnityEngine;

public enum DockStatus { Requested, Active, Declined, Ended }

/// <summary>Why a dock request can't be sent.</summary>
public enum DockRefusal { None, SameShip, TooFar, TooFast, Busy, AlreadyDocked }

/// <summary>
/// Sell: the proposer's items and fuel for the receiver's credits. Buy: the receiver's items and fuel
/// for the proposer's credits. Gift: the proposer's items, fuel and credits, nothing back.
/// </summary>
public enum OfferKind { Sell, Buy, Gift }

public enum OfferStatus { Proposed, Accepted, Declined, Cancelled }

public enum TradeResult { Done, Declined, NoRoom, NotEnoughCredits, ItemGone, NotDocked, NotEnoughFuel, TankFull }

/// <summary>How close and slow two ships must be to dock (step 12).</summary>
[Serializable]
public class DockingRules
{
    [Tooltip("Ships must be this close (world units) to ask to dock.")]
    [Min(0.1f)] public float range = 12f;
    [Tooltip("Both ships must be slower than this (units per second) to ask to dock.")]
    [Min(0f)] public float maxSpeed = 4f;
    [Tooltip("Docked ships that end up further apart than this undock.")]
    [Min(0.1f)] public float breakRange = 20f;
}

/// <summary>Two ships docked in space (runtime only; it isn't saved).</summary>
public class DockingSession
{
    public string id;
    public ITradeParty requester;
    public ITradeParty target;
    public DockStatus status;
    public double startedAt;
    /// <summary>The offer waiting for an answer, or null. One at a time.</summary>
    public TradeOffer pending;

    public bool Has(ITradeParty party) => TradeParties.Same(party, requester) || TradeParties.Same(party, target);
    public ITradeParty Other(ITradeParty party) => TradeParties.Same(party, requester) ? target : requester;
    /// <summary>The NPC side, or null for two crews.</summary>
    public NpcParty Npc => requester as NpcParty ?? target as NpcParty;
}

public class TradeOffer
{
    public string id;
    public DockingSession session;
    public ITradeParty from;
    public ITradeParty to;
    public OfferKind kind;
    public List<string> instanceIds = new List<string>();
    /// <summary>Fuel that goes with the items (whole units).</summary>
    public int fuel;
    public int credits;
    public OfferStatus status;

    /// <summary>The ship the items and fuel leave.</summary>
    public ITradeParty ItemGiver => kind == OfferKind.Buy ? to : from;
    public ITradeParty ItemTaker => kind == OfferKind.Buy ? from : to;
    /// <summary>The ship the credits leave.</summary>
    public ITradeParty Payer => kind == OfferKind.Sell ? to : from;
    public ITradeParty Payee => kind == OfferKind.Sell ? from : to;
}

/// <summary>
/// Ship-to-ship docking and trading (step 12): dock requests, offers and the transfers they make.
/// Fuel can go with an offer; a ship never gives or sells away its reserve, and NPC traders only sell fuel.
/// Passengers can't be traded (they're delivered). Trades don't touch port markets; each item moved
/// writes a Traded or Gifted ledger row. The receiving Pilot (or NPC) accepts or declines; there are
/// no counter-offers (a declined offer can be changed and sent again). Crews and NPC traders
/// (step 12b) take part the same way, through ITradeParty.
/// </summary>
public class DockingService
{
    private readonly Func<double> now;
    private readonly Action<LedgerEvent, ItemInstance, ITradeParty, ITradeParty, int> record;
    private readonly Func<float> fuelReserve;
    private readonly List<DockingSession> sessions = new List<DockingSession>();
    private int nextId = 1;

    /// <summary>Someone asked to dock (status Requested).</summary>
    public event Action<DockingSession> Requested;
    /// <summary>A session became Active, Declined or Ended.</summary>
    public event Action<DockingSession> Changed;
    public event Action<TradeOffer> OfferMade;
    /// <summary>An offer was accepted, declined (or failed: the result says why) or cancelled.</summary>
    public event Action<TradeOffer, TradeResult> OfferAnswered;
    /// <summary>A quick-chat line sent between docked ships: from, to, line.</summary>
    public event Action<ITradeParty, ITradeParty, QuickChatDefinition> Chatted;

    /// <param name="record">Writes a ledger row: event, item, from ship, to ship, price.</param>
    /// <param name="fuelReserve">Share of its tank a ship keeps when giving or selling fuel (none if null).</param>
    public DockingService(Func<double> now, Action<LedgerEvent, ItemInstance, ITradeParty, ITradeParty, int> record,
        Func<float> fuelReserve = null)
    {
        this.now = now;
        this.record = record;
        this.fuelReserve = fuelReserve;
    }

    /// <summary>Fuel this party can give or sell now: what's aboard above its reserve.</summary>
    public float FuelToSpare(ITradeParty party) =>
        party == null ? 0f : Mathf.Max(0f, party.Fuel - (fuelReserve != null ? fuelReserve() : 0f) * party.FuelMax);

    /// <summary>Fuel this party can take before its tank is full (0 for NPC traders).</summary>
    public static float FuelRoom(ITradeParty party) => party == null ? 0f : Mathf.Max(0f, party.FuelMax - party.Fuel);

    /// <summary>The distance and speed rule for asking to dock.</summary>
    public static DockRefusal Check(DockingRules rules, float distance, float speedA, float speedB)
    {
        if (distance > rules.range)
            return DockRefusal.TooFar;
        if (speedA > rules.maxSpeed || speedB > rules.maxSpeed)
            return DockRefusal.TooFast;
        return DockRefusal.None;
    }

    /// <summary>The ship's Requested or Active session, or null.</summary>
    public DockingSession SessionOf(ITradeParty party)
    {
        foreach (DockingSession s in sessions)
            if (s.Has(party))
                return s;
        return null;
    }

    public bool IsDocked(ITradeParty party) => SessionOf(party)?.status == DockStatus.Active;

    /// <summary>Every Requested or Active session.</summary>
    public IReadOnlyList<DockingSession> Sessions => sessions;

    public DockRefusal Request(ITradeParty from, ITradeParty to, out DockingSession session)
    {
        session = null;
        if (from == null || to == null || TradeParties.Same(from, to))
            return DockRefusal.SameShip;
        if (SessionOf(from) != null || SessionOf(to) != null)
            return DockRefusal.AlreadyDocked;
        session = new DockingSession { id = $"dock_{nextId++}", requester = from, target = to, status = DockStatus.Requested, startedAt = now() };
        sessions.Add(session);
        Requested?.Invoke(session);
        return DockRefusal.None;
    }

    public void Answer(DockingSession session, bool approve)
    {
        if (session == null || session.status != DockStatus.Requested)
            return;
        if (approve)
        {
            session.status = DockStatus.Active;
            session.startedAt = now();
        }
        else
        {
            session.status = DockStatus.Declined;
            sessions.Remove(session);
        }
        Changed?.Invoke(session);
    }

    /// <summary>Undocks (or withdraws a request). A pending offer is cancelled.</summary>
    public void End(DockingSession session)
    {
        if (session == null || !sessions.Remove(session))
            return;
        if (session.pending != null)
            Cancel(session.pending);
        session.status = DockStatus.Ended;
        Changed?.Invoke(session);
    }

    /// <summary>
    /// Sends an offer to the other ship. Null if the ships aren't docked, an offer is already waiting,
    /// or the offer is empty (Sell and Buy need items or fuel; a Gift needs items, fuel or credits).
    /// </summary>
    public TradeOffer Propose(DockingSession session, ITradeParty from, OfferKind kind, IEnumerable<string> instanceIds, int credits, int fuel = 0)
    {
        if (session == null || session.status != DockStatus.Active || !session.Has(from) || session.pending != null || credits < 0 || fuel < 0)
            return null;
        var offer = new TradeOffer
        {
            id = $"offer_{nextId++}",
            session = session,
            from = from,
            to = session.Other(from),
            kind = kind,
            credits = credits,
            fuel = fuel,
            status = OfferStatus.Proposed,
        };
        if (instanceIds != null)
            offer.instanceIds.AddRange(instanceIds);
        bool empty = offer.instanceIds.Count == 0 && fuel == 0 && (kind != OfferKind.Gift || credits == 0);
        if (empty)
            return null;
        session.pending = offer;
        OfferMade?.Invoke(offer);
        return offer;
    }

    /// <summary>Sends a quick-chat line to the other docked ship.</summary>
    public void Chat(DockingSession session, ITradeParty from, QuickChatDefinition line)
    {
        if (session != null && session.status == DockStatus.Active && session.Has(from) && line != null)
            Chatted?.Invoke(from, session.Other(from), line);
    }

    /// <summary>The proposer takes the offer back.</summary>
    public void Cancel(TradeOffer offer)
    {
        if (offer == null || offer.status != OfferStatus.Proposed)
            return;
        offer.status = OfferStatus.Cancelled;
        offer.session.pending = null;
        OfferAnswered?.Invoke(offer, TradeResult.Declined);
    }

    /// <summary>
    /// The receiving Pilot's answer. Accepting moves the items and credits if everything still holds;
    /// otherwise nothing moves and the result says why (the offer counts as declined).
    /// </summary>
    public TradeResult Respond(TradeOffer offer, bool accept)
    {
        if (offer == null || offer.status != OfferStatus.Proposed)
            return TradeResult.Declined;
        TradeResult result = accept ? Validate(offer) : TradeResult.Declined;
        if (result == TradeResult.Done)
            Execute(offer);
        offer.status = result == TradeResult.Done ? OfferStatus.Accepted : OfferStatus.Declined;
        offer.session.pending = null;
        OfferAnswered?.Invoke(offer, result);
        return result;
    }

    /// <summary>True if this cargo can be traded (passengers can't).</summary>
    public static bool IsTradeable(ItemInstance item) => item != null && !DeliveryService.IsPassenger(item);

    private TradeResult Validate(TradeOffer offer)
    {
        if (offer.session.status != DockStatus.Active)
            return TradeResult.NotDocked;
        int units = 0;
        foreach (string id in offer.instanceIds)
        {
            ItemInstance item = offer.ItemGiver.FindCargo(id);
            if (!IsTradeable(item))
                return TradeResult.ItemGone;
            units += item.CargoUnits;
        }
        if (units > offer.ItemTaker.CargoUnitsFree)
            return TradeResult.NoRoom;
        if (offer.fuel > 0 && offer.fuel > FuelToSpare(offer.ItemGiver) + 0.001f)
            return TradeResult.NotEnoughFuel;
        if (offer.fuel > 0 && offer.fuel > FuelRoom(offer.ItemTaker) + 0.001f)
            return TradeResult.TankFull;
        if (offer.Payer.Credits < offer.credits)
            return TradeResult.NotEnoughCredits;
        return TradeResult.Done;
    }

    private void Execute(TradeOffer offer)
    {
        ITradeParty giver = offer.ItemGiver, taker = offer.ItemTaker;
        int count = offer.instanceIds.Count;
        bool gift = offer.kind == OfferKind.Gift;
        for (int i = 0; i < count; i++)
        {
            ItemInstance item = giver.RemoveCargo(offer.instanceIds[i]);
            taker.AddCargo(item);
            // The ledger price is this item's share of the credits (the first items take the remainder)
            int share = gift ? 0 : offer.credits / count + (i < offer.credits % count ? 1 : 0);
            record?.Invoke(gift ? LedgerEvent.Gifted : LedgerEvent.Traded, item, giver, taker, share);
        }
        if (offer.fuel > 0 && giver.TrySpendFuel(offer.fuel))
            taker.AddFuel(offer.fuel);
        if (offer.credits > 0 && offer.Payer.TrySpendCredits(offer.credits))
            offer.Payee.AddCredits(offer.credits);
    }
}
