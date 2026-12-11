# DamageBusKit (Godot C# addon)

One funnel for every damage attempt in Godot 4 / C#: a stepped armor-penetration
model with breakable durability, invincibility-frame bypass rules, player-damage
attribution, and a per-target cooldown table for hit feedback.

Dependency-free, and Godot-free in fact — nothing here has `using Godot`.

**Read the scope note before installing.** This is the *policy* half of a damage
bus, not the routing half. See below.

## Files

| File | Role |
|------|------|
| `DamageTypes.cs` | `DamageResult`, `DamageRequest`, `TargetArmor`, `DamageDecision`. |
| `ArmorModel.cs` | The reduction curve and durability chipping. |
| `IFramePolicy.cs` | `IFramePolicy` (what ignores i-frames) and `DamageSourceTags` (what counts as the player's doing). |
| `TargetCooldowns.cs` | `TargetCooldowns<T>` — per-target cooldown with dead-target eviction. |
| `DamageBus.cs` | Composes the policies; `Resolve()` returns a decision. |
| `KitLive.cs` | Prints the `[DamageBusKit] live` marker once per process. |

No `Log.cs`: the only output is the one-time liveness marker.

## Scope — what this can and cannot do

A damage bus is valuable because damage logic lives in exactly one place. The
source system's own comment says it best: *"handles ALL damage dealing in the
game. No more copy-pasted damage logic across 6 different files."*

The **rules** are portable. The **routing** is not — finding a hurtbox node,
walking a bone hierarchy, deciding whether a target is the player, gating damage
during a level transition. All of that names your types by nature.

So: do the routing yourself, then funnel every path through `Resolve` so the
rules stay in one place even though the lookup cannot. If you also want part-graph
HP, dismemberment and poise, that is `DamageKit` — a separate module, no
dependency between them.

## Install

```bash
git submodule add git@repo.billbert.co:artifactory/DamageBusKit.git addons/DamageBusKit
```

Submodule only: do not copy or edit the kit's files. If you already committed the
folder inline, `git rm -r --cached addons/DamageBusKit` first; `git submodule add`
refuses a path that is already in the index.

## Wiring

No autoload and no setup step. Create one `DamageBus` for the game and send every
hit through it once your own code has found the target:

```csharp
using Godot;
using DamageBusKit;

public partial class Combat : Node
{
    // Creating the bus prints "[DamageBusKit] live" once.
    private readonly DamageBus _bus = new(new IFramePolicy().Bypass("instakill"));

    private float _health = 100f, _armor = 10f, _durability = 50f;

    public void OnHit(float damage, float armorPen, string weaponId)
    {
        var d = _bus.Resolve(new DamageRequest(damage, armorPen, Source: "player_weapon", Id: weaponId),
                             new TargetArmor(HasIFrames: false, _armor, _durability));
        _armor = d.NewArmorValue;
        _durability = d.NewArmorDurability;
        if (d.Result == DamageResult.Hit) _health -= d.FinalDamage;
        GD.Print($"{d.Result}: health {_health}");
    }
}
```

Running the game prints `[DamageBusKit] live` once, when the first kit object
is created or `ArmorModel` is first used. The kit has no Godot dependency, so it
writes the marker with `System.Console.WriteLine`, which lands on the same stdout
as `GD.Print`.

## API

```csharp
using DamageBusKit;

// Once.
var bus = new DamageBus(
    new IFramePolicy()
        .Bypass("shotgun", "autocannon", "instakill")
        .BypassPrefix("dot_"),
    new DamageSourceTags().AttributeToPlayer("player", "weapon"));

// Per hit, after your own routing has found the target.
var decision = bus.Resolve(
    new DamageRequest(damage, armorPen, source: "player_weapon_rifle", id: "rifle"),
    new TargetArmor(target.HasIFrames, target.Armor, target.ArmorDurability,
                    DamageMultiplier: hitPart.Multiplier));

target.ArmorDurability = decision.NewArmorDurability;
target.Armor = decision.NewArmorValue;
if (decision.ArmorBroke) { PlayArmorBreak(); target.Stagger(); }

switch (decision.Result)
{
    case DamageResult.Hit:          target.TakeDamage(decision.FinalDamage); break;
    case DamageResult.ArmorBlocked: ShowZeroDamageNumber(); PlayRicochet(); break;
    case DamageResult.IFrames:      break;
}

if (decision.CountsAsPlayerDamage) Stats.RecordDamageDealt(decision.FinalDamage);
```

Hit-feedback cooldown, so a shotgun spray does not produce a wall of ricochets:

```csharp
if (ricochets.TryFire(enemy, nowSeconds, GodotObject.IsInstanceValid))
    PlayRicochetSfx(hitPoint);
```

## Design notes

**Armor is a lock, not a slider.** Penetration is compared against armor, not
subtracted from damage: under-penetrating deals **nothing**, matching exactly
deals half, over-penetrating deals full. That makes armor a problem you solve with
the right tool rather than one that just makes fights longer.

**But it is never an absolute wall.** Durability chips on every hit — full damage
when the hit pierced, half when it was blocked entirely. A player with the wrong
weapon still gets through, slower. That is the intended cost of the wrong tool,
and it is why the harsh curve is playable.

**`ArmorBlocked` is not `Miss`.** The shot connected; the player needs to know
their aim was fine and their gun too weak. Show a zero, play a ricochet.

**The exact-penetration step has a float tolerance.** Authored values land on the
same numbers by intent, not by bit pattern, and a hair over the threshold should
not deal double what a hair under it does.

**I-frame bypass has prefixes as well as exact ids**, so a generated family —
every `dot_*` tick — inherits the rule rather than silently landing once. Anything
unregistered respects i-frames: an attack that wrongly respects them is a balance
problem, one that wrongly ignores them makes a defensive mechanic useless.

**`Resolve` mutates nothing and emits nothing.** It hands back a decision. You
write the durability, emit your own signals, apply the damage.

**The cooldown table evicts.** Keyed on a live object it would otherwise hold a
reference to every enemy ever hit; it prunes on an interval given a liveness
predicate.

## Porting caveats

Coupling-cut of `Astracide/Autoload/DamageBus.cs`. Heavily reduced — the original
is a 358-line autoload that names thirteen host types.

- **All routing was left behind.** `ProcessPhysicalBoneHit`, `ProcessHurtboxHit`,
  `FindHurtbox` and `IsPlayerTarget` between them reference `BaseEnemy`, `Player`,
  `Hurtbox`, `IBoneHitbox`, `Health`, `GameManager`, `DamageNumberManager`,
  `StatTracker`, `AchievementManager`, `CamShake`, `GameConstants`, `CrashHandler`
  and `DebugLogger`. What survived is the policy each of them consulted.
- **`CalculateDamageReduction` → `ArmorModel.Reduction`,** with a float tolerance
  on the exact-match step. The original used `Mathf.IsEqualApprox`; this keeps the
  same behaviour without the Godot dependency.
- **Armor durability chipping → `ArmorModel.ChipDurability`.** In the source it was
  inline in `ProcessPhysicalBoneHit`, mutating the bone and firing VFX and a stagger
  in the same breath. It now returns a value and a `Broke` flag.
- **`ShouldBypassIFrames` → `IFramePolicy`.** The original was a hardcoded
  six-way `||` over `GameConstants.DamageIds` including one `StartsWith`. The
  prefix rule is preserved as a first-class feature.
- **`damageSource.Contains(PLAYER) || Contains(WEAPON)` → `DamageSourceTags`.**
  Substring matching is kept deliberately — see the type's remarks.
- **The ricochet cooldown → `TargetCooldowns<T>`.** Generalised off `BaseEnemy`
  and off sound. The original's periodic `IsInstanceValid` sweep is preserved as
  the `isAlive` predicate, and `Forget`/`TrackedTargets`/`Reset` were added.
- **`PlayerHitDealt` / `PlayerHitReceived` events were dropped.** They fired hit
  markers, a damage-direction indicator and a camera shake. `DamageDecision`
  carries `CountsAsPlayerDamage` so you can raise your own; a module that is not a
  `Node` cannot offer Godot signals, and inventing C# events here would have put
  the library's two event conventions back in conflict.
- **The map-transition damage gate was dropped.** `GameManager.Instance
  ?.mapManager?.IsTransitioning()` gating damage to the player during a level
  change is real and worth knowing about — an enemy on the outgoing map keeps
  ticking AI for several seconds while the player cannot react. But it is a host
  lifecycle concern. Gate before you call `Resolve`.
- **Instant-kill handling → the `ignoreArmorEntirely` parameter.** The source
  compared `damageId == GameConstants.DamageIds.INSTAKILL` inline.

## Provenance

Extracted from `Astracide/Autoload/DamageBus.cs`. The catalog rated this B1 —
"needs a seam designed" — and estimated `BaseEnemy×8` as the blocker. The real
answer turned out to be that the routing cannot be extracted at all, and does not
need to be: separating the decision from the lookup leaves a policy layer that is
smaller, fully testable, and the part worth reusing.
