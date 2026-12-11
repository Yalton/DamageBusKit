using System;
using System.Collections.Generic;

namespace DamageBusKit;

/// <summary>
/// Which damage identities ignore invincibility frames.
/// </summary>
/// <remarks>
/// Invincibility frames exist to stop a single event hitting many times. But some attacks
/// are <em>legitimately</em> many events: a shotgun's pellets all land in the same frame, and
/// a damage-over-time tick must keep landing while the target is otherwise invincible. Without
/// a bypass list, a shotgun deals one pellet of damage and a burn stops the moment anything
/// else grants iframes.
/// <para>
/// Prefix matching exists for families whose ids are generated — every
/// <c>dot_*</c> tick, however many effects there are — so a new one inherits the rule
/// instead of silently landing once.
/// </para>
/// </remarks>
public sealed class IFramePolicy
{
    /// <summary>Creates one. The first kit object in a process prints the liveness marker.</summary>
    public IFramePolicy() => KitLive.Announce();

    private readonly HashSet<string> _exactIds = new(StringComparer.Ordinal);
    private readonly List<string> _prefixes = new();

    /// <summary>Registers an exact damage id that bypasses invincibility frames.</summary>
    public IFramePolicy Bypass(params string[] damageIds)
    {
        foreach (var id in damageIds)
            if (!string.IsNullOrEmpty(id)) _exactIds.Add(id);
        return this;
    }

    /// <summary>Registers a prefix; every damage id starting with it bypasses.</summary>
    public IFramePolicy BypassPrefix(string prefix)
    {
        if (!string.IsNullOrEmpty(prefix)) _prefixes.Add(prefix);
        return this;
    }

    /// <summary>
    /// True when this damage id ignores invincibility frames. Unregistered ids do not — an
    /// attack that wrongly respects iframes is a balance problem; one that wrongly ignores
    /// them makes a defensive mechanic silently useless.
    /// </summary>
    public bool Bypasses(string damageId)
    {
        if (string.IsNullOrEmpty(damageId)) return false;
        if (_exactIds.Contains(damageId)) return true;

        for (var i = 0; i < _prefixes.Count; i++)
            if (damageId.StartsWith(_prefixes[i], StringComparison.Ordinal)) return true;

        return false;
    }
}

/// <summary>
/// Which damage sources count as "the player did this", for hit markers and statistics.
/// </summary>
/// <remarks>
/// Substring matching, because source tags in practice are composed strings like
/// <c>"player_weapon_shotgun"</c> rather than a closed enum. That is looser than an exact
/// match and deliberately so: it is a presentation and attribution decision, not an authority
/// one, and a missed hit marker is cheaper than a taxonomy every new weapon must be added to.
/// </remarks>
public sealed class DamageSourceTags
{
    private readonly List<string> _playerTags = new();

    public DamageSourceTags AttributeToPlayer(params string[] tags)
    {
        foreach (var tag in tags)
            if (!string.IsNullOrEmpty(tag)) _playerTags.Add(tag);
        return this;
    }

    public bool IsPlayerDamage(string source)
    {
        if (string.IsNullOrEmpty(source)) return false;

        for (var i = 0; i < _playerTags.Count; i++)
            if (source.Contains(_playerTags[i], StringComparison.Ordinal)) return true;

        return false;
    }
}
