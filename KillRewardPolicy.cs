namespace PerkKit;

/// <summary>
/// Pure decision policy for on-kill reward perks — heal-on-kill, gold-on-kill, ammo-on-kill.
/// No Godot types, no state.
/// </summary>
public static class KillRewardPolicy
{
    // The first use of any kit type prints the liveness marker.
    static KillRewardPolicy() => KitLive.Announce();

    /// <summary>
    /// The reward to grant the killer, or 0 if this kill grants nothing.
    /// </summary>
    /// <param name="killerId">
    /// Peer id credited with the kill. Greater than zero is a real player; zero or below is a
    /// non-player sentinel (an enemy, the environment) and never rewards.
    /// </param>
    /// <param name="victimId">
    /// The killed player's peer id for player-versus-player. Pass 0 when the victim is not a
    /// player, which is the normal case in player-versus-environment.
    /// </param>
    /// <param name="areAllies">True if killer and victim are on the same team.</param>
    /// <param name="ownedCopies">How many copies of the perk the killer owns.</param>
    /// <param name="rewardPerCopy">Reward granted per copy.</param>
    public static int ResolveReward(
        int killerId, int victimId, bool areAllies, int ownedCopies, int rewardPerCopy)
    {
        if (killerId <= 0) return 0;                          // no valid player killer
        if (killerId == victimId) return 0;                   // a self-kill never rewards
        if (areAllies) return 0;                              // a team kill never rewards
        if (ownedCopies <= 0 || rewardPerCopy <= 0) return 0;  // no perk, or nothing configured
        return ownedCopies * rewardPerCopy;
    }
}
