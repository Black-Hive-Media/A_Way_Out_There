using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// NPC traders in ship-to-ship docking (step 12b). Answers crews' dock requests and offers for the
/// NPCs (NpcTradeJudge decides; the NPC speaks its personality's npc_replies.csv lines on the crew's
/// comms panel), keeps a docked NPC parked by pausing its trip, and now and then has an NPC that
/// drifts close to a slow crew ask to dock. One in the scene.
/// </summary>
public class NpcDocking : MonoBehaviour
{
    [Header("Wiring")]
    [SerializeField, Required] private GameSession session;
    [SerializeField, Required] private NpcShipManager npcShips;

    [Header("Answers")]
    [Tooltip("Seconds before an NPC answers.")]
    [SerializeField, Min(0f)] private float replyDelay = 1.2f;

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
        Docking.Answer(s, true);
        Say(npc, s.requester, NpcReplyDefinition.Kind.DockYes);
    }

    private void OnChanged(DockingSession s)
    {
        NpcParty npc = s.Npc;
        if (npc == null)
            return;
        npcRequestedAt.Remove(s);
        if (s.status == DockStatus.Active)
            docked.Add(s);
        else if (docked.Remove(s) && s.status == DockStatus.Ended)
            Say(npc, s.Other(npc), NpcReplyDefinition.Kind.Bye);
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

        float margin = session.Economy.Margin(npc.Archetype);
        NpcVerdict verdict = NpcTradeJudge.Judge(offer, npc.Archetype, margin, BestResale, out int counter, out ItemInstance refused);
        if (verdict != NpcVerdict.Accept)
        {
            Docking.Respond(offer, false);
            NpcReplyDefinition.Kind kind = verdict == NpcVerdict.PayLess ? NpcReplyDefinition.Kind.PayLess
                : verdict == NpcVerdict.WantMore ? NpcReplyDefinition.Kind.WantMore : NpcReplyDefinition.Kind.CantCarry;
            Say(npc, offer.from, kind, refused != null ? session.Items.NameOf(refused) : "", counter);
            yield break;
        }
        if (Docking.Respond(offer, true) == TradeResult.Done)
            Say(npc, offer.from, offer.kind == OfferKind.Gift ? NpcReplyDefinition.Kind.GiftThanks : NpcReplyDefinition.Kind.Deal);
    }

    /// <summary>
    /// The NPC's set price for one item in a trade of this kind: what it pays (Sell), what it charges
    /// (Buy), or the item's local worth (Gift). -1 if it doesn't carry that kind of cargo.
    /// </summary>
    public int Quote(NpcParty npc, ItemInstance item, OfferKind kind)
    {
        if (item == null || (kind != OfferKind.Buy && npc.Archetype != null && !npc.Archetype.Allows(item.Definition)))
            return -1;
        float margin = session.Economy.Margin(npc.Archetype);
        return kind switch
        {
            OfferKind.Sell => NpcTradeJudge.Pays(BestResale(item), margin),
            OfferKind.Buy => NpcTradeJudge.Asks(item, BestResale(item), margin),
            _ => session.LocalPrice(item),
        };
    }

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
            StartCoroutine(SayLater(npc, from, NpcReplyDefinition.Kind.Chat));
    }

    private IEnumerator SayLater(NpcParty npc, ITradeParty to, NpcReplyDefinition.Kind kind)
    {
        yield return new WaitForSeconds(replyDelay);
        Say(npc, to, kind);
    }

    private void Say(NpcParty npc, ITradeParty to, NpcReplyDefinition.Kind kind, string item = "", int price = 0)
    {
        if (!(to is Ship ship))
            return;
        string personality = npc.Archetype != null ? npc.Archetype.personalityKey : NpcReplyDefinition.DefaultPersonality;
        NpcReplyDefinition reply = NpcReplyDefinition.Find(session.Content, personality, kind);
        if (reply != null)
            ship.Post(npc.DisplayName, reply.Pick(random, item, "", price));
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
            if (s.status == DockStatus.Active)
            {
                // Parked: the trip waits while the crews trade
                npc.Npc.departedAt += elapsed;
                npc.Npc.arriveAt += elapsed;
            }
        }

        if (Time.time >= nextLook)
        {
            nextLook = Time.time + askCheckSeconds;
            MaybeAsk();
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
                    Say(npc, ship, NpcReplyDefinition.Kind.DockAsk);
                return;
            }
        }
    }

    private static bool Recently(Dictionary<string, float> askedAt, string id, float cooldown) =>
        askedAt.TryGetValue(id, out float at) && Time.time - at < cooldown;
}
