namespace PerkKit;

/// <summary>
/// Converts a continuous quantity into whole units at a fractional rate, carrying the
/// sub-unit remainder between calls.
/// </summary>
/// <remarks>
/// The carry is the entire point. Without it, any rate below 1 unit per point truncates to
/// zero on every ordinary event and the perk silently pays nothing at all — which reads as
/// "the perk is broken" rather than "the rate is low", and is very hard to spot in testing
/// because it works fine at rate 1.0.
/// </remarks>
public static class AccrualPolicy
{
    // The first use of any kit type prints the liveness marker.
    static AccrualPolicy() => KitLive.Announce();

    /// <summary>
    /// Whole units earned now, and the remainder to carry into the next event.
    /// </summary>
    /// <param name="amount">The quantity that generated this accrual — damage dealt, distance
    /// travelled, seconds survived. Non-positive pays nothing.</param>
    /// <param name="ratePerUnit">Units earned per point. Non-positive pays nothing.</param>
    /// <param name="remainder">
    /// The sub-unit fraction carried from this owner's previous call; 0 on their first.
    /// <b>Caller obligation:</b> persist the returned remainder per-owner and pass it back on
    /// that owner's next call. Always passing 0 silently pays zero forever whenever
    /// <paramref name="ratePerUnit"/> is below 1. A negative value is clamped to zero, so a
    /// stale or corrupted stored remainder can never produce a negative payout.
    /// </param>
    public static (int Whole, float Remainder) Accrue(int amount, float ratePerUnit, float remainder)
    {
        if (remainder < 0f) remainder = 0f;
        if (amount <= 0 || ratePerUnit <= 0f) return (0, remainder);

        var total = remainder + amount * ratePerUnit;
        var whole = (int)total;
        return (whole, total - whole);
    }
}

/// <summary>
/// Whether a reactive effect between two participants should apply at all.
/// </summary>
public static class ParticipantPolicy
{
    // The first use of any kit type prints the liveness marker.
    static ParticipantPolicy() => KitLive.Announce();

    /// <summary>
    /// True when an effect owned by <paramref name="ownerId"/> should trigger against
    /// <paramref name="otherId"/>.
    /// </summary>
    /// <remarks>
    /// Excludes three cases, each for its own reason:
    /// <list type="bullet">
    /// <item><b>Self.</b> Rocket-jumping must not tax the jumper.</item>
    /// <item><b>Allies.</b> Team damage should not pay out.</item>
    /// <item><b>Non-player sources.</b> Ids at or below zero are conventionally sentinels —
    /// an enemy, the environment, or a damageable that is not a player at all. An effect that
    /// pays out against the environment pays out constantly.</item>
    /// </list>
    /// </remarks>
    public static bool AppliesBetween(int ownerId, int otherId, bool areAllies)
    {
        if (ownerId <= 0 || otherId <= 0) return false;
        if (ownerId == otherId) return false;
        return !areAllies;
    }
}
