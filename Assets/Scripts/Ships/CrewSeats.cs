using System.Collections.Generic;

public enum SeatRole
{
    /// <summary>Flies a ship of their own.</summary>
    Pilot,
    /// <summary>Runs the mining laser and tractor beam on someone else's ship.</summary>
    CoPilot,
}

/// <summary>One choice on the join prompt: a seat on the ship in this slot (0-based).</summary>
public readonly struct SeatChoice
{
    public readonly int ship;
    public readonly SeatRole role;

    public SeatChoice(int ship, SeatRole role)
    {
        this.ship = ship;
        this.role = role;
    }

    public string Label => role == SeatRole.Pilot ? "New ship" : $"Co-pilot on Ship {ship + 1}";
}

/// <summary>Which seats a joining player can take (step 11b).</summary>
public static class CrewSeats
{
    /// <summary>
    /// "New ship" first (the first hidden slot), then the free Co-pilot seat on each flying ship.
    /// Both lists are per ship slot, in join order.
    /// </summary>
    public static List<SeatChoice> Options(IReadOnlyList<bool> shipJoined, IReadOnlyList<bool> coPilotTaken)
    {
        var options = new List<SeatChoice>();
        for (int i = 0; i < shipJoined.Count; i++)
            if (!shipJoined[i])
            {
                options.Add(new SeatChoice(i, SeatRole.Pilot));
                break;
            }
        for (int i = 0; i < shipJoined.Count; i++)
            if (shipJoined[i] && !coPilotTaken[i])
                options.Add(new SeatChoice(i, SeatRole.CoPilot));
        return options;
    }
}
