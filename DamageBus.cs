#nullable enable
namespace DamageBusKit;

/// <summary>
/// One funnel for every damage attempt: applies invincibility, armor and attribution policy,
/// and returns a decision. The caller applies it.
/// </summary>
/// <remarks>
/// The point of a damage bus is that damage logic exists in exactly one place. The source
/// system's own doc comment put it best — <i>"handles ALL damage dealing in the game. No more
/// copy-pasted damage logic across 6 different files."</i>
/// <para>
/// What this module <b>cannot</b> give you is the routing: finding a hurtbox on a node,
/// deciding whether a target is the player, walking a bone hierarchy. That is host-shaped by
/// nature. Do the routing yourself, then funnel every path through <see cref="Resolve"/> so
/// the <em>rules</em> stay in one place even though the lookup cannot.
/// </para>
/// <para>
/// Returns a decision rather than mutating or emitting, so it stays pure and testable. Write
/// the durability back, emit your own signals, and apply <see cref="DamageDecision.FinalDamage"/>.
/// </para>
/// </remarks>
public sealed class DamageBus
{
    public IFramePolicy IFrames { get; }
    public DamageSourceTags Sources { get; }

    public DamageBus(IFramePolicy? iFrames = null, DamageSourceTags? sources = null)
    {
        IFrames = iFrames ?? new IFramePolicy();
        Sources = sources ?? new DamageSourceTags();
    }

    /// <summary>
    /// Resolves one damage attempt against a target's defensive state.
    /// </summary>
    /// <param name="request">The incoming attack.</param>
    /// <param name="armor">The target's defensive state right now.</param>
    /// <param name="ignoreArmorEntirely">
    /// For instant-kill effects: skips reduction so the hit always reaches the target. Armor
    /// durability is still chipped, because an instakill that shatters armor on the way through
    /// reads correctly and costs nothing.
    /// </param>
    public DamageDecision Resolve(DamageRequest request, TargetArmor armor, bool ignoreArmorEntirely = false)
    {
        var isPlayerDamage = Sources.IsPlayerDamage(request.Source);

        if (armor.HasIFrames && !IFrames.Bypasses(request.Id))
            return new DamageDecision(DamageResult.IFrames, 0f,
                armor.ArmorDurability, false, armor.ArmorValue, isPlayerDamage);

        var reduction = ignoreArmorEntirely ? 1f : ArmorModel.Reduction(armor.ArmorValue, request.ArmorPenetration);
        var pierced = reduction > 0f;

        var (durability, broke) = armor.ArmorValue > 0f
            ? ArmorModel.ChipDurability(armor.ArmorDurability, request.Damage, pierced)
            : (armor.ArmorDurability, false);

        var finalDamage = request.Damage * reduction * armor.DamageMultiplier;
        var blocked = finalDamage <= 0f;

        return new DamageDecision(
            blocked ? DamageResult.ArmorBlocked : DamageResult.Hit,
            blocked ? 0f : finalDamage,
            durability,
            broke,
            broke ? 0f : armor.ArmorValue,
            isPlayerDamage);
    }
}