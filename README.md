# PerkKit (Godot C# addon)

Decision policies for reactive perks in Godot 4 / C#: whether an on-hit effect
procs, how per-copy tuning scales, fractional reward accrual that does not
silently pay zero, and on-kill reward eligibility.

Dependency-free, and Godot-free in fact — nothing here has `using Godot`.

**This is the decision layer only.** It holds no state, owns no nodes, and knows
nothing about your perk resources. You feed it resolved inputs and act on what it
returns. That is what makes every rule testable headless.

## Files

| File | Role |
|------|------|
| `ReactiveHit.cs` | `ReactiveHit` — one damage event as delivered to a perk hook. |
| `ProcPolicy.cs` | `ProcRules` (which damage kinds may proc) and `ProcPolicy` (cooldown gating, per-copy scaling). |
| `AccrualPolicy.cs` | `AccrualPolicy.Accrue` (fractional accrual with carry) and `ParticipantPolicy.AppliesBetween`. |
| `KillRewardPolicy.cs` | `ResolveReward` — on-kill reward eligibility and amount. |
| `KitLive.cs` | Prints the `[PerkKit] live` marker once per process. |

No `Log.cs`: the only output is the one-time liveness marker.

## Install

```bash
git submodule add git@repo.billbert.co:artifactory/PerkKit.git addons/PerkKit
```

Submodule only: do not copy or edit the kit's files. If you already committed the
folder inline, `git rm -r --cached addons/PerkKit` first; `git submodule add`
refuses a path that is already in the index.

## Wiring

No autoload and no setup step. Call the policies from your own perk code; you
store the per-player state (last proc time, owned copies):

```csharp
using Godot;
using PerkKit;

public partial class ThornsPerk : Node
{
    private static readonly ProcRules Rules = new ProcRules().Allow(0, 1);   // prints "[PerkKit] live" once
    private double _lastProc = -1.0;
    public int OwnedCopies = 1;

    public void OnHitTaken(int damageKind)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (!ProcPolicy.ShouldProc(Rules, damageKind, OwnedCopies, now, _lastProc, cooldownSeconds: 2f))
            return;
        _lastProc = now;
        GD.Print($"thorns burst for {ProcPolicy.ScalePerCopy(10, OwnedCopies)}");
    }

    public int HealOnKill(int killerId, int victimId, bool allies) =>
        KillRewardPolicy.ResolveReward(killerId, victimId, allies, OwnedCopies, rewardPerCopy: 5);
}
```

Running the game prints `[PerkKit] live` once, when the first `ProcRules` is
created or any policy class is first used. The kit has no Godot dependency, so
it writes the marker with `System.Console.WriteLine`, which lands on the same
stdout as `GD.Print`.

## Setup

No autoload, no scene. Install the submodule (see Install).

Damage kinds are caller-defined `int`s. Register the ones that may proc:

```csharp
public static class DamageKinds { public const int Normal = 0, Explosion = 1, Status = 2; }

// Status deliberately absent — see below.
static readonly ProcRules Rules = new ProcRules().Allow(DamageKinds.Normal, DamageKinds.Explosion);
```

## API

```csharp
using PerkKit;

// On taking a hit:
if (ProcPolicy.ShouldProc(Rules, hit.Kind, ownedCopies,
                          nowSeconds, lastProcSeconds, perk.CooldownSeconds))
{
    lastProcSeconds = nowSeconds;                       // YOU store this, per player
    var damage = ProcPolicy.ScalePerCopy(perk.BurstDamage, ownedCopies);
    FireBurst(damage);
}

// On dealing damage, for a pay-per-damage perk:
if (ParticipantPolicy.AppliesBetween(ownerId, victimId, areAllies))
{
    var (gold, carry) = AccrualPolicy.Accrue(hit.Amount, perk.GoldPerDamage, storedCarry);
    storedCarry = carry;                                // YOU store this, per player
    GrantGold(ownerId, gold);
}

// On a kill:
var heal = KillRewardPolicy.ResolveReward(killerId, victimId, areAllies,
                                          ownedCopies, perk.HealPerKill);
if (heal > 0) Heal(killerId, heal);
```

## Design notes

**All per-player state is yours.** Last proc time, accrual remainder — this module
holds neither. Do not store them on a perk definition resource either: those are
shared singletons across every player on a server, so state on them is global and
produces bugs that will not reproduce. Keep a per-player record.

**Some damage kinds must never proc, and a cooldown is not the fix.** In the
source game, damage-over-time shared the damage path with ordinary hits, so a
player standing in a lava pool ticking at 40 damage per second became a permanent
fragmentation turret. A cooldown still fires forever, just slower. `ProcRules` is
an allow-list, and unregistered kinds never proc — an over-triggering perk is far
worse than one missing a case you can add.

**The accrual carry is the whole point.** Any rate below 1 truncates to zero on
every ordinary event, so a perk that drops its remainder pays *nothing at all*
while appearing correctly implemented. It works fine at rate 1.0, which is how it
survives testing. The demo asserts both halves: 20 events at rate 0.25 pay 0 with
the remainder dropped and 5 with it carried.

**A negative stored remainder is clamped, not trusted.** A stale or corrupted
per-player value can never make a payout go negative.

**Three exclusions, three reasons.** `AppliesBetween` refuses self (rocket-jumping
must not tax the jumper), allies (team damage should not pay), and non-player
sentinel ids at or below zero (an effect that pays out against the environment
pays out constantly).

## Porting caveats

Coupling-cut of `sundering/Scripts/Gameplay/Perks/`.

- **`ReactivePerkQuery` and `ReactivePerkResolver` were left behind.** Both are
  node-bound: they read `PerkManager.active_perks` (a Godot `Array` of mixed-type
  `Dictionary` payloads), cast to `ReactivePerkResource`, and call
  `count_perk_instances`. Discovering which perks a player owns is your
  inventory's job; this module decides what happens once you know.
- **`KillHealPolicy` → `KillRewardPolicy`.** Same logic, generalised off "heal" —
  gold-on-kill and ammo-on-kill are the same decision.
- **`ReactivePerkPolicy` split into `ProcPolicy`, `AccrualPolicy` and
  `ParticipantPolicy`.** The original bundled proc gating, gold accrual and
  participant eligibility into one static class because they served two specific
  perks. They are three unrelated decisions.
- **`ProcsOnKind` hardcoded → `ProcRules`.** The source had
  `kind == 0 || kind == 1` with the two values mirrored as private constants
  specifically to avoid depending on the game's `DamageKind` enum. Making it an
  allow-list keeps that independence and lets you name your own kinds.
- **`AccrueGold` → `Accrue`.** Nothing about it is gold-specific; it is fractional
  accumulation with a carry, which also fits distance, time, or stacks.
- **`ReactiveHit`'s `DamageKind` → `int`.** The struct was the one file in the
  original set that still imported a game enum.
- **`ReactiveHit` became a `record struct`**, so it compares by value.

**Not covered:** the source noted that two of its four reactive perks
(Martyrdom, Deadman's Switch) needed no policy at all, because firing
unconditionally on death is not a decision. That remains true — this module has
nothing for the unconditional cases, and that is correct rather than a gap.

## Provenance

Extracted from `sundering/Scripts/Gameplay/Perks/` — `ReactivePerkPolicy.cs`,
`KillHealPolicy.cs` and `ReactiveHit.cs`. These were the cleanest source files in
the whole gameplay survey: already Godot-free, already documented as
headless-testable, and already mirroring an enum as ints rather than taking the
dependency. Whoever wrote them had extraction in mind, whether or not they knew it.
