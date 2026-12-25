using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// NPC traders in ship-to-ship docking (step 12b). Answers crews' dock requests and offers for the
/// NPCs (NpcTradeJudge decides; the NPC speaks its personality's npc_replies.csv lines on the crew's
/// comms panel), and now and then has an NPC that drifts close to a slow crew ask to dock. An NPC
/// that docks leaves its route: it flies over and parks beside the crew's ship (its trip waits),
/// then flies back to its route after undocking. One in the scene.
/// </summary>
public class NpcDocking : MonoBehaviour
{
    [Header("Wiring")]
    [SerializeField, Required] private GameSession session;
    [SerializeField, Required] private NpcShipManager npcShips;

    [Header("Answers")]
    [Tooltip("Seconds before an NPC answers.")]
    [SerializeField, Min(0f)] private float replyDelay = 1.2f;

    [Header("Flying over")]
    [Tooltip("How fast an NPC flies over to dock and back to its route (units per second).")]
    [SerializeField, Min(0.1f)] private float approachSpeed = 12f;
    [Tooltip("How far beside the crew's ship it parks.")]
    [SerializeField, Min(0.5f)] private float parkGap = 4f;
    [Tooltip("Seconds it tries to reach a crew before giving up.")]
    [SerializeField, Min(1f)] private float approachTimeout = 30f;

    [Header("NPCs asking crews")]
    [Tooltip("Seconds between looks for a nearby crew to ask.")]
    [SerializeField, Min(0.5f)] private float askCheckSeconds = 5f;
    [Tooltip("Chance, at each look, that an NPC close to a slow crew asks to dock.")]
    [SerializeField, Range(0f, 1f)] private float askChance = 0.15f;
    [Tooltip("Seconds before NPCs ask the same crew again.")]
    [SerializeField, Min(0f)] private float askCrewCooldown = 120f;
    [Tooltip("Seconds before the same NPC asks anyone again.")]
    [SerializeField, Min(0f)] private float askNpcCooldown = 600f;
    [Tooltip("Seconds an NPC's request waits for an answer.")]
    [SerializeField, Min(1f)] private float requestTimeout = 20f;

    private readonly Dictionary<string, NpcParty> parties = new Dictionary<string, NpcParty>();
    private readonly Dictionary<string, float> crewAskedAt = new Dictionary<string, float>();
    private readonly Dictionary<string, float> npcAskedAt = new Dictionary<string, float>();
    private readonly Dictionary<DockingSession, float> npcRequestedAt = new Dictionary<DockingSession, float>();
    private readonly HashSet<DockingSession> docked = new HashSet<DockingSession>();

    private enum Leg { Approaching, Parked, Returning }

    /// <summary>An NPC off its route: flying to a crew's ship, parked beside it, or flying back.</summary>
    private class Detour
    {
        public NpcParty npc;
        public Ship ship;
        public DockingSession session;
        public Vector2 at;
        public Leg leg;
        public float startedAt;
    }

    private readonly Dictionary<string, Detour> detours = new Dictionary<string, Detour>();
    private readonly System.Random random = new System.Random();
    private double lastNow;
    private float nextLook;
    private bool subscribed;

    private DockingService Docking => session.Docking;

    private void Awake() => Wiring.Check(this);

    private void Start()
    {
        lastNow = session.Clock.Now;
        Docking.Requested += OnRequested;
        Docking.Changed += OnChanged;
        Docking.OfferMade += OnOfferMade;
        Docking.Chatted += OnChatted;
        subscribed = true;
    }

    private void OnDestroy()
    {
        if (!subscribed || session.Docking == null)
            return;
        Docking.Requested -= OnRequested;
        Docking.Changed -= OnChanged;
        Docking.OfferMade -= OnOfferMade;
        Docking.Chatted -= OnChatted;
    }

    /// <summary>The trading partner for this NPC (the same one every time, so sessions recognise it).</summary>
    public NpcParty PartyFor(NpcTraderState npc)
    {
        if (!parties.TryGetValue(npc.id, out NpcParty party) || party.Npc != npc)
        {
            string id = npc.id;
            party = new NpcParty(npc, session.Economy.FindArchetype(npc.archetypeId),
                () => npcShips.TryGetPosition(id, out Vector2 at) ? at : Vector2.zero);
            parties[npc.id] = party;
        }
        return party;
    }

    // ---------------------------------------------------------------- Answers

    private void OnRequested(DockingSession s)
    {
        if (s.target is NpcParty npc)
            StartCoroutine(AnswerDock(s, npc));
        else if (s.requester is NpcParty)
            npcRequestedAt[s] = Time.time;
    }

    private IEnumerator AnswerDock(DockingSession s, NpcParty npc)
    {
        yield return new WaitForSeconds(replyDelay);
        if (s.status != DockStatus.Requested)
            yield break;
        Say(npc, s.requester, DialogTriggers.DockYes);
        StartDetour(s, npc); // the session goes Active when it arrives
    }

    private void StartDetour(DockingSession s, NpcParty npc)
    {
        if (!(s.Other(npc) is Ship ship))
            return;
        if (!detours.TryGetValue(npc.Id, out Detour d))
        {
            npcShips.TryGetPosition(npc.Id, out Vector2 at);
            d = new Detour { npc = npc, at = at };
            detours[npc.Id] = d;
        }
        d.ship = ship;
        d.session = s;
        d.leg = Leg.Approaching;
        d.startedAt = Time.time;
    }

    private void OnChanged(DockingSession s)
    {
        NpcParty npc = s.Npc;
        if (npc == null)
            return;
        npcRequestedAt.Remove(s);
        if (s.status == DockStatus.Active)
        {
            docked.Add(s);
            if (!detours.ContainsKey(npc.Id))
                StartDetour(s, npc); // it asked and the crew said yes: come alongside
            return;
        }
        if (docked.Remove(s) && s.status == DockStatus.Ended)
            Say(npc, s.Other(npc), DialogTriggers.Bye);
        if (detours.TryGetValue(npc.Id, out Detour d) && d.session == s)
        {
            d.leg = Leg.Returning;
            d.session = null;
        }
    }

    private void OnOfferMade(TradeOffer offer)
    {
        if (offer.to is NpcParty npc)
            StartCoroutine(AnswerOffer(offer, npc));
    }

    private IEnumerator AnswerOffer(TradeOffer offer, NpcParty npc)
    {
        yield return new WaitForSeconds(replyDelay);
        if (offer.status != OfferStatus.Proposed)
            yield break;

        NpcVerdict verdict = NpcTradeJudge.Judge(offer, npc.Archetype,
            item => Quote(npc, item, offer.kind, offer.ItemGiver.Cargo), out int counter, out ItemInstance refused, FuelQuote(offer.fuel));
        if (verdict != NpcVerdict.Accept)
        {
            Docking.Respond(offer, false);
            string trigger = verdict == NpcVerdict.PayLess ? DialogTriggers.PayLess
                : verdict == NpcVerdict.WantMore ? DialogTriggers.WantMore : DialogTriggers.CantCarry;
            Say(npc, offer.from, trigger, refused != null ? session.Items.NameOf(refused) : offer.fuel > 0 ? "fuel" : "", counter);
            yield break;
        }
        if (Docking.Respond(offer, true) == TradeResult.Done)
            Say(npc, offer.from, offer.kind == OfferKind.Gift ? DialogTriggers.GiftThanks : DialogTriggers.Deal);
    }

    /// <summary>
    /// The NPC's set price for one item in a trade of this kind: what it pays (Sell), what it charges
    /// (Buy), or the item's local worth (Gift). -1 if it doesn't carry that kind of cargo. Every unit
    /// of the same item and Variant in the hold it comes from has the same price.
    /// </summary>
    public int Quote(NpcParty npc, ItemInstance item, OfferKind kind, IEnumerable<ItemInstance> hold)
    {
        if (item == null || (kind != OfferKind.Buy && npc.Archetype != null && !npc.Archetype.Allows(item.Definition)))
            return -1;
        if (kind == OfferKind.Gift)
            return session.LocalPrice(item, npc.Position);
        float margin = session.Economy.Margin(npc.Archetype);
        return NpcTradeJudge.SamePriceForAll(item, hold, unit => kind == OfferKind.Sell
            ? NpcTradeJudge.Pays(BestResale(unit), margin)
            : NpcTradeJudge.Asks(unit, BestResale(unit), margin));
    }

    /// <summary>What an NPC trader charges a crew for this much fuel.</summary>
    public int FuelQuote(int fuel) =>
        NpcTradeJudge.FuelAsks(fuel, session.Markets.Settings.fuelPrice, session.Markets.Settings.npcFuelMarkup);

    /// <summary>The most any port pays for this item right now: what an NPC could resell it for.</summary>
    private int BestResale(ItemInstance item)
    {
        int best = 0;
        if (item == null)
            return best;
        foreach (SpacePortDefinition port in session.Economy.Ports)
            best = Mathf.Max(best, session.Markets.QuoteSale(port.Id, item));
        return best;
    }

    private void OnChatted(ITradeParty from, ITradeParty to, QuickChatDefinition line)
    {
        if (to is NpcParty npc)
            StartCoroutine(SayLater(npc, from, DialogTriggers.Chat));
    }

    private IEnumerator SayLater(NpcParty npc, ITradeParty to, string trigger)
    {
        yield return new WaitForSeconds(replyDelay);
        Say(npc, to, trigger);
    }

    /// <summary>The NPC speaks to a crew in its personality's voice ({item} and {price} filled in).</summary>
    private void Say(NpcParty npc, ITradeParty to, string trigger, string item = "", int price = 0)
    {
        if (to is Ship ship)
            ship.Hear(ship.Ask(SpeakerKind.Trader, npc.Archetype != null ? npc.Archetype.personalityKey : ""),
                npc.DisplayName, trigger, ("item", item), ("price", price.ToString("N0")));
    }

    // ---------------------------------------------------------------- Each frame

    private void Update()
    {
        double now = session.Clock.Now;
        double elapsed = now - lastNow;
        lastNow = now;

        foreach (DockingSession s in new List<DockingSession>(Docking.Sessions))
        {
            NpcParty npc = s.Npc;
            if (npc == null)
                continue;
            bool gone = !session.Economy.State.npcs.Contains(npc.Npc) || !npcShips.TryGetPosition(npc.Id, out _);
            bool unanswered = npcRequestedAt.TryGetValue(s, out float askedAt) && Time.time - askedAt > requestTimeout;
            if (gone || unanswered)
            {
                Docking.End(s);
                continue;
            }
        }

        foreach (Detour d in new List<Detour>(detours.Values))
            Fly(d, elapsed);

        if (Time.time >= nextLook)
        {
            nextLook = Time.time + askCheckSeconds;
            MaybeAsk();
        }
    }

    private void Fly(Detour d, double elapsed)
    {
        if (d.leg != Leg.Returning)
        {
            // Off its route: the trip waits
            d.npc.Npc.departedAt += elapsed;
            d.npc.Npc.arriveAt += elapsed;
        }

        Vector2 target;
        if (d.leg == Leg.Returning)
        {
            if (!npcShips.TryGetRoutePosition(d.npc.Id, out target))
                target = d.at;
        }
        else
            target = d.ship.Position + (Vector2)d.ship.transform.right * parkGap;

        d.at = Vector2.MoveTowards(d.at, target, approachSpeed * Time.deltaTime);
        npcShips.SetDetour(d.npc.Id, d.at);
        bool there = Vector2.Distance(d.at, target) < 0.3f;

        switch (d.leg)
        {
            case Leg.Approaching when there:
                d.leg = Leg.Parked;
                if (d.session != null && d.session.status == DockStatus.Requested)
                    Docking.Answer(d.session, true);
                break;
            case Leg.Approaching when Time.time - d.startedAt > approachTimeout:
                d.ship.Say(DialogTriggers.DockCouldntCatchUp, ("other", d.npc.DisplayName));
                Docking.End(d.session);
                break;
            case Leg.Returning when there:
                npcShips.ClearDetour(d.npc.Id);
                detours.Remove(d.npc.Id);
                break;
        }
    }

    /// <summary>An NPC near a slow, free crew sometimes asks to dock.</summary>
    private void MaybeAsk()
    {
        DockingRules rules = session.DockingRules;
        foreach (Ship ship in session.Ships)
        {
            if (ship == null || !ship.isActiveAndEnabled || !ship.IsFlying || Docking.SessionOf(ship) != null
                || ship.Body.linearVelocity.magnitude > rules.maxSpeed || Recently(crewAskedAt, ship.Id, askCrewCooldown))
                continue;
            foreach (NpcShipManager.VisibleShip visible in npcShips.VisibleShips())
            {
                if (Recently(npcAskedAt, visible.npc.id, askNpcCooldown)
                    || Vector2.Distance(ship.Position, visible.position) > rules.range)
                    continue;
                NpcParty npc = PartyFor(visible.npc);
                if (Docking.SessionOf(npc) != null || random.NextDouble() >= askChance)
                    continue;
                crewAskedAt[ship.Id] = Time.time;
                npcAskedAt[npc.Id] = Time.time;
                if (Docking.Request(npc, ship, out _) == DockRefusal.None)
                    Say(npc, ship, DialogTriggers.DockAsk);
                return;
            }
        }
    }

    private static bool Recently(Dictionary<string, float> askedAt, string id, float cooldown) =>
        askedAt.TryGetValue(id, out float at) && Time.time - at < cooldown;
}
