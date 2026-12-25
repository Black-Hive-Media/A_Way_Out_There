/// <summary>
/// What a crew keeps from community goals (step 15d): a badge per goal they helped meet and the
/// cosmetics those goals unlock. Granting is safe to repeat: a crew never gets the same badge or
/// cosmetic twice.
/// </summary>
public static class CrewRewards
{
    /// <summary>Gives the crew this goal's badge and cosmetic if they don't have them yet, and says which were new.</summary>
    public static (bool badge, bool cosmetic) Grant(ShipState crew, GoalState goal, string cosmeticId, double nowUtc)
    {
        if (crew == null || goal == null)
            return (false, false);
        bool newBadge = !crew.badges.Exists(b => b.goalId == goal.goalId);
        if (newBadge)
            crew.badges.Add(new Badge { goalId = goal.goalId, templateId = goal.templateId, systemId = goal.systemId, earnedAtUtc = nowUtc });
        bool newCosmetic = !string.IsNullOrEmpty(cosmeticId) && !crew.cosmeticIds.Contains(cosmeticId);
        if (newCosmetic)
            crew.cosmeticIds.Add(cosmeticId);
        return (newBadge, newCosmetic);
    }

    /// <summary>True for the standard flame (empty id) or a cosmetic the crew has unlocked.</summary>
    public static bool Owns(ShipState crew, string cosmeticId) =>
        string.IsNullOrEmpty(cosmeticId) || (crew != null && crew.cosmeticIds.Contains(cosmeticId));
}
