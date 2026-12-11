#nullable enable
using System;
using System.Collections.Generic;

namespace DamageBusKit;

/// <summary>
/// Per-target cooldown table with periodic eviction of dead targets.
/// </summary>
/// <typeparam name="T">Whatever identifies a target — a node reference, an id.</typeparam>
/// <remarks>
/// Built for the case that motivated it: a ricochet sound that should play at most a few
/// times a second <em>per enemy</em>, while a shotgun sprays a dozen blocked pellets across
/// several enemies in one frame. A single global cooldown swallows hits on other targets; no
/// cooldown at all produces a wall of noise.
/// <para>
/// The eviction matters as much as the cooldown. Keyed by a live object, this table would
/// otherwise hold a reference to every enemy ever hit for the process lifetime. Pass an
/// <c>isAlive</c> predicate (<c>GodotObject.IsInstanceValid</c>, or your own liveness check)
/// and it prunes on an interval rather than on every call.
/// </para>
/// </remarks>
public sealed class TargetCooldowns<T> where T : notnull
{
    private readonly Dictionary<T, double> _lastFired = new();
    private readonly double _cooldownSeconds;
    private readonly double _pruneIntervalSeconds;
    private double _lastPrune;

    public TargetCooldowns(double cooldownSeconds, double pruneIntervalSeconds = 5.0)
    {
        KitLive.Announce();
        _cooldownSeconds = cooldownSeconds;
        _pruneIntervalSeconds = pruneIntervalSeconds;
        _lastPrune = double.NegativeInfinity;
    }

    /// <summary>
    /// True — and stamps the target — if the cooldown has elapsed for it. False while cooling,
    /// in which case nothing is stamped, so the cooldown still expires on its original schedule
    /// rather than being pushed back by every suppressed attempt.
    /// </summary>
    /// <param name="target">The target this cooldown is tracked against.</param>
    /// <param name="nowSeconds">Current time.</param>
    /// <param name="isAlive">
    /// Optional liveness predicate. When given, entries failing it are dropped every
    /// <c>pruneIntervalSeconds</c>. Omit it only when <typeparamref name="T"/> is a value type
    /// that cannot leak.
    /// </param>
    public bool TryFire(T target, double nowSeconds, Func<T, bool>? isAlive = null)
    {
        if (isAlive is not null && nowSeconds - _lastPrune > _pruneIntervalSeconds)
        {
            _lastPrune = nowSeconds;
            Prune(isAlive);
        }

        if (_lastFired.TryGetValue(target, out var last) && nowSeconds - last < _cooldownSeconds)
            return false;

        _lastFired[target] = nowSeconds;
        return true;
    }

    /// <summary>Drops every entry whose target is no longer alive. Called automatically by
    /// <see cref="TryFire"/> on its interval; exposed for a deterministic sweep.</summary>
    public void Prune(Func<T, bool> isAlive)
    {
        if (isAlive is null) return;

        List<T>? stale = null;
        foreach (var pair in _lastFired)
        {
            if (isAlive(pair.Key)) continue;
            stale ??= new List<T>();
            stale.Add(pair.Key);
        }

        if (stale is null) return;
        foreach (var key in stale) _lastFired.Remove(key);
    }

    public void Forget(T target) => _lastFired.Remove(target);

    /// <summary>Live entry count, so a consumer can assert the table stays bounded.</summary>
    public int TrackedTargets => _lastFired.Count;

    public void Reset()
    {
        _lastFired.Clear();
        _lastPrune = double.NegativeInfinity;
    }
}