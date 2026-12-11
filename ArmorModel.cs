namespace DamageBusKit;

/// <summary>
/// The armor curve: a stepped threshold model, not a subtraction.
/// </summary>
/// <remarks>
/// Armor penetration is compared against armor value rather than deducted from damage:
/// under-penetrating deals <b>nothing</b>, matching exactly deals half, and over-penetrating
/// deals full. It is a harsh curve, and that is the point — it makes armor a lock that needs
/// a key rather than a slider that makes fights longer. Pair it with
/// <see cref="ChipDurability"/> so a player without the key can still break through by
/// volume rather than being hard-walled.
/// </remarks>
public static class ArmorModel
{
    // The first use of any kit type prints the liveness marker.
    static ArmorModel() => KitLive.Announce();

    /// <summary>
    /// Fraction of incoming damage that survives armor: 0, 0.5 or 1.
    /// </summary>
    /// <param name="armorValue">The target's armor. Zero means unarmoured — always full damage.</param>
    /// <param name="armorPenetration">The attack's penetration.</param>
    public static float Reduction(float armorValue, float armorPenetration)
    {
        if (armorValue <= 0f) return 1f;
        if (armorPenetration < armorValue) return 0f;

        // A hair over the threshold should not double the damage of a hair under it, so the
        // exact match is its own step. Compared with a tolerance because these are floats and
        // authored values land on the same numbers by intent, not by bit pattern.
        const float epsilon = 1e-4f;
        if (armorPenetration <= armorValue + epsilon) return 0.5f;
        return 1f;
    }

    /// <summary>
    /// Wears down armor durability. Returns the new durability and whether the armor broke on
    /// this hit.
    /// </summary>
    /// <remarks>
    /// A hit that <em>pierced</em> (reduction above zero) drains full damage; a hit that was
    /// fully blocked drains half. So an under-penetrating weapon still makes progress — slower,
    /// which is the intended cost of bringing the wrong tool — and armor is never an absolute wall.
    /// </remarks>
    /// <param name="durability">Current durability. Negative means unbreakable; returned unchanged.</param>
    /// <param name="damage">Raw incoming damage, before reduction.</param>
    /// <param name="pierced">True when <see cref="Reduction"/> returned above zero for this hit.</param>
    public static (float Durability, bool Broke) ChipDurability(float durability, float damage, bool pierced)
    {
        if (durability < 0f) return (durability, false);   // unbreakable
        if (damage <= 0f) return (durability, false);
        if (durability <= 0f) return (0f, false);          // already broken; breaks only once

        var drained = durability - (pierced ? damage : damage * 0.5f);
        return drained <= 0f ? (0f, true) : (drained, false);
    }
}
