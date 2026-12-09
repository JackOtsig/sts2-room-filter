using Sts2RoomFilter.Generated;

namespace Sts2RoomFilter;

/// <summary>
/// Minimum-pool guard — refuse configs that would crash generation.
///
/// Verified against decompiled v0.107.1; see research/decompiled-answers.md.
/// The earlier assumption in this file was wrong in both directions:
///
///   - Small pools are SAFE. ActModel.GenerateRooms fills its lists from a GrabBag that
///     REFILLS when empty, and AddWithoutRepeatingTags falls back to an unconstrained grab,
///     so a pool of 1 neither throws nor loops. Vanilla already bakes 15 elite slots from
///     3 distinct elites — repetition is the engine's normal behaviour, not an error.
///   - EMPTY pools crash later, not at generation. RoomSet indexes with
///     `events[eventsVisited % events.Count]` (and the same for normal/elite encounters),
///     so Count == 0 is a DivideByZeroException when that room type is entered. Boss and
///     Ancient instead use rng.NextItem over a live sequence and need >= 1 at generation.
///
/// So every hard floor is 1, and anything above 1 is taste. The amber Warn* thresholds
/// exist to tell the player "this will feel repetitive" without blocking them.
/// </summary>
public static class PoolGuard
{
    /// Hard floors, VERIFIED against decompiled v0.107.1 (see research/decompiled-answers.md).
    /// The crash is NOT WeightedList.GetRandom -- the grab bags refill and the tag constraint has an
    /// unconstrained fallback, so a pool of 1 is completely safe. The real crash is RoomSet's
    /// modulo-by-zero: events[eventsVisited % events.Count] etc. So the floor is 1 everywhere,
    /// plus 1 boss / 1 Ancient because those use rng.NextItem on a live sequence.
    /// Anything above 1 is taste, not safety -- the engine repeats content by design
    /// (15 elite slots are baked from 3 distinct elites in vanilla).
    public const int MinWeakEncounters = 1;    // see note below
    public const int MinNormalEncounters = 1;
    public const int MinElites = 1;
    public const int MinBosses = 1;            // was 3 -- that made all 12 boss checkboxes dead UI
    public const int MinEvents = 1;
    public const int MinAncients = 1;

    /// Soft thresholds: legal, but the run will feel repetitive. Surface as an amber warning.
    public const int WarnNormalEncounters = 4;
    public const int WarnElites = 2;
    public const int WarnEvents = 3;

    public readonly record struct Violation(string ActId, string Category, int Enabled, int Required)
    {
        public override string ToString() =>
            $"{ActId}: only {Enabled} {Category} enabled, need at least {Required}.";
    }

    /// <summary>
    /// Validate an exclusion set. Empty result means the config is safe to run.
    /// </summary>
    /// <param name="isExcluded">Predicate over content ids (Model.Id.Entry strings).</param>
    /// <summary>
    /// Would disabling <paramref name="contentId"/> break the "one of every type per act" rule?
    /// Used by the menu to refuse a toggle before it is applied.
    /// </summary>
    public static IReadOnlyList<Violation> ViolationsIfDisabled(
        string contentId, Func<string, bool> isCurrentlyDisabled)
    {
        return NewViolations(isCurrentlyDisabled,
            id => string.Equals(id, contentId, StringComparison.Ordinal) || isCurrentlyDisabled(id));
    }

    /// <summary>
    /// Only the violations a change would NEWLY cause, so an already-broken config (hand-edited
    /// JSON) does not make every other toggle un-clickable.
    /// </summary>
    public static IReadOnlyList<Violation> NewViolations(Func<string, bool> before, Func<string, bool> after)
    {
        var existing = Validate(before).Select(v => (v.ActId, v.Category)).ToHashSet();
        return Validate(after).Where(v => !existing.Contains((v.ActId, v.Category))).ToList();
    }

    public static IReadOnlyList<Violation> Validate(Func<string, bool> isExcluded)
    {
        var violations = new List<Violation>();

        void Check(string actId, string category, IEnumerable<string> ids, int required)
        {
            var enabled = ids.Count(id => !isExcluded(id));
            if (enabled < required)
                violations.Add(new Violation(actId, category, enabled, required));
        }

        // Act-by-act, because the budgets and guarantees are per act.
        CheckAct(SpireContentIds.Overgrowth.ActId,
            SpireContentIds.Overgrowth.WeakEncounters, SpireContentIds.Overgrowth.NormalEncounters,
            SpireContentIds.Overgrowth.Elites, SpireContentIds.Overgrowth.Bosses,
            SpireContentIds.Overgrowth.Events, SpireContentIds.Overgrowth.Ancients);

        CheckAct(SpireContentIds.Underdocks.ActId,
            SpireContentIds.Underdocks.WeakEncounters, SpireContentIds.Underdocks.NormalEncounters,
            SpireContentIds.Underdocks.Elites, SpireContentIds.Underdocks.Bosses,
            SpireContentIds.Underdocks.Events, SpireContentIds.Underdocks.Ancients);

        CheckAct(SpireContentIds.Hive.ActId,
            SpireContentIds.Hive.WeakEncounters, SpireContentIds.Hive.NormalEncounters,
            SpireContentIds.Hive.Elites, SpireContentIds.Hive.Bosses,
            SpireContentIds.Hive.Events, SpireContentIds.Hive.Ancients);

        CheckAct(SpireContentIds.Glory.ActId,
            SpireContentIds.Glory.WeakEncounters, SpireContentIds.Glory.NormalEncounters,
            SpireContentIds.Glory.Elites, SpireContentIds.Glory.Bosses,
            SpireContentIds.Glory.Events, SpireContentIds.Glory.Ancients);

        return violations;

        void CheckAct(string actId, string[] weak, string[] normal, string[] elites,
                      string[] bosses, string[] actEvents, string[] ancients)
        {
            // The ENGINE only needs the combined list non-empty, because weak and normal are
            // baked into the same _rooms.normalEncounters. We enforce each separately anyway:
            // the menu presents them as distinct categories, and "at least one of every room
            // type" is the rule we promise the player.
            Check(actId, "opening fights", weak, MinWeakEncounters);
            Check(actId, "normal monster rooms", normal, MinNormalEncounters);
            Check(actId, "elites", elites, MinElites);
            Check(actId, "bosses", bosses, MinBosses);
            Check(actId, "Ancients", ancients, MinAncients);

            // Events: act-exclusive PLUS shared events are both eligible here, so the floor
            // applies to the union. Note IsAllowed preconditions prune this further at
            // runtime (gold/HP/floor/player-count), so the effective pool is smaller than
            // this count suggests — see spec invariant 6.
            Check(actId, "events", actEvents.Concat(SpireContentIds.SharedEvents), MinEvents);
        }
    }
}
