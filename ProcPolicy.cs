using System.Collections.Generic;

namespace PerkKit;

/// <summary>
/// Which damage kinds are allowed to trigger an on-hit reactive perk.
/// </summary>
/// <remarks>
/// This exists as configuration rather than a constant because of a specific failure it
/// prevents. In the source game, damage-over-time (burn, shock, a lava pool ticking at 40
/// damage per second) shares the damage path with ordinary hits. Letting it proc a
/// retaliation perk turned a player standing in lava into a permanent fragmentation turret.
/// <para>
/// The fix is not a cooldown — a cooldown still fires forever, just slower. It is that some
/// damage kinds must never proc at all. Only you know which of yours those are.
/// </para>
/// </remarks>
public sealed class ProcRules
{
    /// <summary>Creates one. The first kit object in a process prints the liveness marker.</summary>
    public ProcRules() => KitLive.Announce();

    private readonly HashSet<int> _procableKinds = new();

    /// <summary>Registers a damage kind that may trigger reactive perks.</summary>
    public ProcRules Allow(int kind)
    {
        _procableKinds.Add(kind);
        return this;
    }

    public ProcRules Allow(params int[] kinds)
    {
        foreach (var kind in kinds) _procableKinds.Add(kind);
        return this;
    }

    /// <summary>
    /// True when this damage kind may trigger an on-hit reactive perk. Unregistered kinds
    /// never proc — the safe default, since an over-triggering perk is far worse than one
    /// that misses a case you can then add.
    /// </summary>
    public bool ProcsOnKind(int kind) => _procableKinds.Contains(kind);

    public int AllowedKindCount => _procableKinds.Count;
}

/// <summary>
/// Pure decision policy for reactive perks: whether a proc fires, and how per-copy tuning
/// scales. No Godot types, no time source, no state.
/// </summary>
/// <remarks>
/// <b>All per-player state — last proc time, accrual remainder — belongs to the caller.</b>
/// Never store it on a perk definition resource: those are shared singletons across every
/// player on a server, so state on them is global and produces bugs that will not reproduce.
/// </remarks>
public static class ProcPolicy
{
    // The first use of any kit type prints the liveness marker.
    static ProcPolicy() => KitLive.Announce();

    /// <summary>
    /// Whether a reactive burst should fire for this hit.
    /// </summary>
    /// <param name="rules">Which damage kinds may proc.</param>
    /// <param name="kind">This event's damage kind.</param>
    /// <param name="ownedCopies">How many copies of the perk the victim owns.</param>
    /// <param name="nowSeconds">Current time in seconds.</param>
    /// <param name="lastProcSeconds">When this player last procced. Negative means never.</param>
    /// <param name="cooldownSeconds">Minimum seconds between procs.</param>
    public static bool ShouldProc(
        ProcRules rules, int kind, int ownedCopies,
        double nowSeconds, double lastProcSeconds, float cooldownSeconds)
    {
        if (rules is null) return false;
        if (ownedCopies <= 0) return false;
        if (!rules.ProcsOnKind(kind)) return false;
        if (lastProcSeconds < 0.0) return true;   // never procced: always allow the first
        return nowSeconds - lastProcSeconds >= cooldownSeconds;
    }

    /// <summary>Scales a per-copy tuning value by owned copies. Never returns negative.</summary>
    public static int ScalePerCopy(int baseValue, int ownedCopies) =>
        ownedCopies <= 0 ? 0 : baseValue * ownedCopies;
}
