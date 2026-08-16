namespace DamageBusKit;

/// <summary>What happened to one damage attempt.</summary>
public enum DamageResult
{
    /// <summary>Nothing was hit, or the target could not receive damage.</summary>
    Miss = 0,

    /// <summary>Damage landed.</summary>
    Hit = 1,

    /// <summary>The target was hit, but armor reduced the damage to nothing. Distinct from
    /// <see cref="Miss"/> on purpose: the shot connected, so it should still play a ricochet
    /// and show a zero, or the player thinks their aim was off rather than their gun too weak.</summary>
    ArmorBlocked = 2,

    /// <summary>Refused by invincibility frames.</summary>
    IFrames = 3,
}

/// <summary>
/// One damage attempt, before any policy is applied.
/// </summary>
/// <param name="Damage">Raw damage before armor and multipliers.</param>
/// <param name="ArmorPenetration">
/// Compared against the target's armor value. See <see cref="ArmorModel"/> — this is a
/// stepped threshold model, not a subtraction.
/// </param>
/// <param name="Source">
/// Free-form origin tag, matched against <see cref="DamageSourceTags"/> to decide whether
/// this counts as the player's doing for hit markers and statistics.
/// </param>
/// <param name="Id">
/// Specific damage identity — a weapon id, an effect id. Matched against
/// <see cref="IFramePolicy"/> to decide whether it bypasses invincibility frames.
/// </param>
public readonly record struct DamageRequest(
    float Damage,
    float ArmorPenetration,
    string Source,
    string Id);

/// <summary>
/// The target's defensive state at the moment of the hit.
/// </summary>
/// <param name="HasIFrames">True if the target is currently invincible.</param>
/// <param name="ArmorValue">
/// Effective armor. Where a target has both a body-wide value and a per-part one, pass the
/// higher — the source system took <c>Max(boneArmor, hurtboxArmor)</c> so a well-armoured
/// limb is never a soft spot.
/// </param>
/// <param name="ArmorDurability">Remaining armor durability, or a negative value if this
/// target's armor cannot be broken.</param>
/// <param name="DamageMultiplier">Per-part multiplier — headshots and weak points.</param>
public readonly record struct TargetArmor(
    bool HasIFrames,
    float ArmorValue,
    float ArmorDurability,
    float DamageMultiplier = 1f);

/// <summary>
/// Everything the caller needs to act on one resolved damage attempt. The module decides;
/// the caller mutates.
/// </summary>
/// <param name="Result">What happened.</param>
/// <param name="FinalDamage">Damage to apply, after armor reduction and part multiplier.</param>
/// <param name="NewArmorDurability">Durability to write back to the target.</param>
/// <param name="ArmorBroke">
/// True on the hit that took durability to zero — the moment to play a break effect and
/// stagger. Fires once, because the caller writes back an armor value of zero with it.
/// </param>
/// <param name="NewArmorValue">Armor value to write back — zero once it has broken.</param>
/// <param name="CountsAsPlayerDamage">Whether to attribute this to the player for hit
/// markers and statistics.</param>
public readonly record struct DamageDecision(
    DamageResult Result,
    float FinalDamage,
    float NewArmorDurability,
    bool ArmorBroke,
    float NewArmorValue,
    bool CountsAsPlayerDamage);
