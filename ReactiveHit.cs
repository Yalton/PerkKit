namespace PerkKit;

/// <summary>
/// One damage event, as delivered to a reactive perk's on-damage-taken or on-damage-dealt
/// hook.
/// </summary>
/// <remarks>
/// Deliberately carries three fields and no more. In particular there is <b>no hit position</b>:
/// the source system's damage signal had none to give, and a retaliation effect bursts from
/// the owner's own position. A position field here would be permanently zero and would invite
/// a consumer to read that as a real world coordinate.
/// <para>
/// <paramref name="Kind"/> is a caller-defined int rather than an enum so this module never
/// has to know your damage taxonomy. See <see cref="ProcRules"/>.
/// </para>
/// </remarks>
/// <param name="Amount">Damage dealt by this event.</param>
/// <param name="SourceId">
/// Who caused it. Positive is a real player; zero or negative is conventionally a
/// non-player sentinel — see <see cref="KillRewardPolicy"/>.
/// </param>
/// <param name="Kind">Caller-defined damage kind.</param>
public readonly record struct ReactiveHit(int Amount, int SourceId, int Kind);
