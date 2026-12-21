using System;
using System.Collections.Generic;
using UnityEngine;

public enum DockStatus { Requested, Active, Declined, Ended }

/// <summary>Why a dock request can't be sent.</summary>
public enum DockRefusal { None, SameShip, TooFar, TooFast, Busy, AlreadyDocked }

/// <summary>
/// Sell: the proposer's items for the receiver's credits. Buy: the receiver's items for the
/// proposer's credits. Gift: the proposer's items and credits, nothing back.
/// </summary>
public enum OfferKind { Sell, Buy, Gift }

public enum OfferStatus { Proposed, Accepted, Declined, Cancelled }

public enum TradeResult { Done, Declined, NoRoom, NotEnoughCredits, ItemGone, NotDocked }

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
    public Ship requester;
    public Ship target;
    public DockStatus status;
    public double startedAt;
    /// <summary>The offer waiting for an answer, or null. One at a time.</summary>
    public TradeOffer pending;

    public bool Has(Ship ship) => ship != null && (ship == requester || ship == target);
    public Ship Other(Ship ship) => ship == requester ? target : requester;
}

public class TradeOffer
{
    public string id;
    public DockingSession session;
    public Ship from;
    public Ship to;
    public OfferKind kind;
    public List<string> instanceIds = new List<string>();
    public int credits;
    public OfferStatus status;

    /// <summary>The ship the items leave.</summary>
    public Ship ItemGiver => kind == OfferKind.Buy ? to : from;
    public Ship ItemTaker => kind == OfferKind.Buy ? from : to;
    /// <summary>The ship the credits leave.</summary>
    public Ship Payer => kind == OfferKind.Sell ? to : from;
    public Ship Payee => kind == OfferKind.Sell ? from : to;
}

/// <summary>
/// Ship-to-ship docking and trading (step 12): dock requests, offers and the transfers they make.
/// Passengers can't be traded (they're delivered). Trades don't touch port markets; each item moved
/// writes a Traded or Gifted ledger row. The receiving Pilot accepts or declines; there are no
/// counter-offers (a declined offer can be changed and sent again).
/// </summary>
public class DockingService
{
    private readonly Func<double> now;
    private readonly Action<LedgerEvent, ItemInstance, Ship, Ship, int> record;
    private readonly List<DockingSession> sessions = new List<DockingSession>();
    private int nextId = 1;

    /// <summary>Someone asked to dock (status Requested).</summary>
    public event Action<DockingSession> Requested;
    /// <summary>A session became Active, Declined or Ended.</summary>
    public event Action<DockingSession> Changed;
    public event Action<TradeOffer> OfferMade;
    /// <summary>An offer was accepted, declined (or failed: the result says why) or cancelled.</summary>
    public event Action<TradeOffer, TradeResult> OfferAnswered;

    /// <param name="record">Writes a ledger row: event, item, from ship, to ship, price.</param>
    public DockingService(Func<double> now, Action<LedgerEvent, ItemInstance, Ship, Ship, int> record)
    {
        this.now = now;
        this.record = record;
    }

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
    public DockingSession SessionOf(Ship ship)
    {
        foreach (DockingSession s in sessions)
            if (s.Has(ship))
                return s;
        return null;
    }

    public bool IsDocked(Ship ship) => SessionOf(ship)?.status == DockStatus.Active;

    public DockRefusal Request(Ship from, Ship to, out DockingSession session)
    {
        session = null;
        if (from == null || to == null || from == to)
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
    /// or the offer is empty (Sell and Buy need items; a Gift needs items or credits).
    /// </summary>
    public TradeOffer Propose(DockingSession session, Ship from, OfferKind kind, IEnumerable<string> instanceIds, int credits)
    {
        if (session == null || session.status != DockStatus.Active || !session.Has(from) || session.pending != null || credits < 0)
            return null;
        var offer = new TradeOffer
        {
            id = $"offer_{nextId++}",
            session = session,
            from = from,
            to = session.Other(from),
            kind = kind,
            credits = credits,
            status = OfferStatus.Proposed,
        };
        if (instanceIds != null)
            offer.instanceIds.AddRange(instanceIds);
        bool empty = offer.instanceIds.Count == 0 && (kind != OfferKind.Gift || credits == 0);
        if (empty)
            return null;
        session.pending = offer;
        OfferMade?.Invoke(offer);
        return offer;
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

    private static TradeResult Validate(TradeOffer offer)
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
        if (units > offer.ItemTaker.State.CargoUnitsFree)
            return TradeResult.NoRoom;
        if (offer.Payer.Credits < offer.credits)
            return TradeResult.NotEnoughCredits;
        return TradeResult.Done;
    }

    private void Execute(TradeOffer offer)
    {
        Ship giver = offer.ItemGiver, taker = offer.ItemTaker;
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
        if (offer.credits > 0 && offer.Payer.TrySpendCredits(offer.credits))
            offer.Payee.AddCredits(offer.credits);
    }
}
