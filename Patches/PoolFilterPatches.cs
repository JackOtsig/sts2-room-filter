using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;

namespace Sts2RoomFilter.Patches;

/// <summary>
/// Thrown to refuse a run whose filter leaves a room type with nothing to draw from. Distinct
/// from a bug in this mod: this one is rethrown so run setup actually aborts.
/// </summary>
internal sealed class FilterTooStrictException : Exception
{
    internal FilterTooStrictException(string message) : base(message) { }
}

/// <summary>
/// Removes disabled content from a run, by pruning the baked RoomSet right after the game fills it.
///
/// WHY PRUNE AFTER GENERATION, NOT BEFORE (verified, research/decompiled-answers.md §1 and §3):
///
///   * ActModel.GenerateRooms draws from State.Rng.UpFront -- a SHARED stream that IS hashed by
///     the checksum (NetFullCombatState.FromRun includes runState.Rng.ToSerializable()).
///     Filtering the source pools would change how many draws happen and shift that counter.
///     A postfix that rewrites the already-baked lists consumes no RNG at all, so the stream
///     ends up byte-identical to vanilla.
///   * RoomSet indexes with `list[visited % list.Count]`, so a SHORTER list is completely fine --
///     it just wraps sooner. Only an EMPTY list is fatal (DivideByZeroException), which is why
///     RefuseIfAnyCategoryEmpty aborts run setup instead of letting it proceed.
///   * Filtering events via EventModel.IsAllowed does NOT work: RoomSet.EnsureNextEventIsValid
///     scans events.Count times and then falls through, logging "All unique events exhausted,
///     allowing repetition" and showing a disabled event anyway. Pruning the baked list shrinks
///     the denominator, so the scan only exhausts when genuinely out of options.
///
/// ActModel.GenerateRooms is a non-virtual public method (see TargetMethod for the overload), so one patch covers every act,
/// including acts added by other mods -- no per-subclass enumeration needed.
/// </summary>
[HarmonyPatch]
internal static class GenerateRoomsPatch
{
    private static FieldInfo? _roomsField;

    /// <summary>
    /// The overload that does the work: GenerateRooms(Rng, UnlockState, bool isMultiplayer, ...).
    /// The beta (game 0.113.1) added GenerateRooms(RunState), which only forwards to it, and two
    /// overloads make a by-name [HarmonyPatch] ambiguous. Picking it by its first parameter works
    /// on both branches (production 0.111.1 has only this one).
    /// </summary>
    private static MethodBase? TargetMethod() =>
        AccessTools.GetDeclaredMethods(typeof(ActModel)).FirstOrDefault(m =>
            m.Name == nameof(ActModel.GenerateRooms) &&
            m.GetParameters() is { Length: > 0 } ps && ps[0].ParameterType == typeof(Rng));

    /// <summary>
    /// The filter for the act being pruned: the local config in singleplayer, the host's list in
    /// co-op. Set at the top of every PruneDisabledContent call, before anything reads it.
    /// </summary>
    private static Func<string, bool> _isDisabled = FilterConfig.IsDisabled;

    private static bool AnyDisabled(bool isMultiplayer) =>
        isMultiplayer ? HostFilterSync.RunFilter!.Count > 0 : ModMenuPage.FilterRooms && FilterConfig.DisabledCount > 0;

    internal static bool Resolve(out string? error)
    {
        _roomsField = AccessTools.Field(typeof(ActModel), "_rooms");
        if (_roomsField is null) { error = "ActModel._rooms field not found"; return false; }
        if (TargetMethod() is null) { error = "ActModel.GenerateRooms(Rng, ...) not found"; return false; }
        error = null;
        return true;
    }

    [HarmonyPostfix]
    private static void PruneDisabledContent(ActModel __instance, bool isMultiplayer)
    {
        try
        {
            if (_roomsField is null) return;

            // Co-op: SetUpNewMultiplayer calls GenerateRooms on every peer, so every peer must
            // prune with the SAME list or the maps differ and the run desyncs at the first fight.
            // That list is the host's, sent with the seed (HostFilterSync). Nothing received
            // means the host is not filtering either, so stay unfiltered.
            if (isMultiplayer)
            {
                var hostFilter = HostFilterSync.RunFilter;
                if (hostFilter is null)
                {
                    Main.Logger.Warn($"{__instance.Id.Entry}: no host filter for this co-op run. Running unfiltered.");
                    return;
                }
                _isDisabled = hostFilter.Contains;
            }
            else
            {
                _isDisabled = FilterConfig.IsDisabled;
            }

            if (!AnyDisabled(isMultiplayer)) return;

            if (_roomsField.GetValue(__instance) is not RoomSet rooms) return;

            Prune(__instance, rooms);
        }
        catch (FilterTooStrictException)
        {
            // Deliberate refusal -- must NOT be swallowed, or the run would continue with an
            // empty category and die later in RoomSet's modulo indexing.
            throw;
        }
        catch (Exception ex)
        {
            // Any OTHER failure is a bug in this mod, and an unfiltered run beats a dead one.
            Main.Logger.Error($"Pruning failed for {__instance.Id.Entry}, leaving it unfiltered: {ex}");
        }
    }

    private static void Prune(ActModel model, RoomSet rooms)
    {
        string act = model.Id.Entry;
        bool hadAncient = rooms.HasAncient;   // a saved first run has none in Act 1
        PruneList(rooms.events, e => e.Id.Entry, $"{act} events");
        PruneList(rooms.normalEncounters, e => e.Id.Entry, $"{act} fights");
        PruneList(rooms.eliteEncounters, e => e.Id.Entry, $"{act} elites");
        ReplaceBossIfDisabled(model, rooms, act);
        ReplaceAncientIfDisabled(model, rooms, act);

        // Enforcement, not a safety net: if the filter emptied a category the run must NOT
        // start. Refusing here aborts run setup with a clear message (the game returns to the
        // menu and stays alive) instead of limping on to a DivideByZeroException from
        // RoomSet's `list[visited % list.Count]` thirty floors later.
        //
        // The menu already refuses toggles that would cause this, so reaching it means a
        // hand-edited filter.json.
        RefuseIfAnyCategoryEmpty(rooms, act, hadAncient);
    }

    /// <summary>
    /// Takes disabled content out of a saved run that is still in its first room. If that can't be
    /// done for one of the acts, this throws and the save is as it was.
    /// </summary>
    internal static void PruneSave(SerializableRun run, Func<string, bool> isDisabled)
    {
        _isDisabled = isDisabled;
        var pruned = run.Acts.Select(act =>
        {
            var model = ModelDb.GetById<ActModel>(act.Id!);
            var rooms = RoomSet.FromSave(act.SerializableRooms);
            Prune(model, rooms);
            ReplaceSecondBossIfDisabled(model, rooms);
            return rooms.ToSave();
        }).ToList();
        for (int i = 0; i < pruned.Count; i++) run.Acts[i].SerializableRooms = pruned[i];
    }

    /// <summary>A save already has the second boss of the highest ascensions. It can't be the same as the first.</summary>
    private static void ReplaceSecondBossIfDisabled(ActModel act, RoomSet rooms)
    {
        if (rooms.SecondBoss is not { } second || (!_isDisabled(second.Id.Entry) && second.Id != rooms.Boss.Id)) return;

        // With only one boss allowed, the second has to be a disabled one.
        rooms.SecondBoss = act.AllBossEncounters
            .Where(e => e.Id != rooms.Boss.Id)
            .OrderBy(e => _isDisabled(e.Id.Entry)).ThenBy(e => e.Id.Entry, StringComparer.Ordinal)
            .FirstOrDefault() ?? second;
        Main.Logger.Info($"{act.Id.Entry}: second boss {second.Id.Entry} replaced by {rooms.SecondBoss.Id.Entry}.");
    }

    /// <summary>
    /// Abort run setup if the filter left any room type with nothing to draw from.
    /// </summary>
    private static void RefuseIfAnyCategoryEmpty(RoomSet rooms, string act, bool needsAncient)
    {
        var empty = new List<string>();
        if (rooms.events.Count == 0) empty.Add("events (? rooms)");
        if (rooms.normalEncounters.Count == 0) empty.Add("monster rooms");
        if (rooms.eliteEncounters.Count == 0) empty.Add("elite rooms");
        if (rooms.Boss is null) empty.Add("bosses");
        if (needsAncient && !rooms.HasAncient) empty.Add("Ancients");

        if (empty.Count == 0) return;

        string message =
            $"Room Filter: {act} has no {string.Join(", no ", empty)} enabled, so this run cannot " +
            "be generated. Allow at least one of each in Room Filter's settings in SSMM, in Settings > Rooms " +
            "if you don't have SSMM, or in filter.json.";
        Main.Logger.Error(message);
        throw new FilterTooStrictException(message);
    }

    /// <summary>
    /// Drop disabled entries. Emptying a list is allowed here and caught by
    /// RefuseIfAnyCategoryEmpty, because RoomSet's modulo indexing would turn an empty list into
    /// a DivideByZeroException the moment that room type is entered.
    /// </summary>
    private static void PruneList<T>(List<T> list, Func<T, string> idOf, string label)
    {
        if (list.Count == 0) return;

        int before = list.Count;
        int removed = list.RemoveAll(item => _isDisabled(idOf(item)));
        if (removed == 0) return;

        Main.Logger.Info($"{label}: removed {removed} of {before}, {list.Count} remain.");
    }

    private static void ReplaceBossIfDisabled(ActModel act, RoomSet rooms, string actName)
    {
        var boss = rooms.Boss;
        if (boss is null || !_isDisabled(boss.Id.Entry)) return;

        // Deterministic replacement (ordinal-first), NOT an RNG draw: drawing here would move
        // the shared Rng.UpFront counter that the checksum hashes.
        var replacement = act.AllBossEncounters
            .Where(e => e != null && !_isDisabled(e.Id.Entry))
            .OrderBy(e => e.Id.Entry, StringComparer.Ordinal)
            .FirstOrDefault();

        if (replacement is null)
        {
            // Every boss disabled: let RefuseIfAnyCategoryEmpty reject the run.
            Main.Logger.Error($"{actName}: every boss is disabled.");
            return;
        }

        rooms.Boss = replacement;
        Main.Logger.Info($"{actName}: boss {boss.Id.Entry} was disabled, using {replacement.Id.Entry}.");
    }

    private static void ReplaceAncientIfDisabled(ActModel act, RoomSet rooms, string actName)
    {
        if (!rooms.HasAncient) return;

        var ancient = rooms.Ancient;
        if (ancient is null || !_isDisabled(ancient.Id.Entry)) return;

        var replacement = act.AllAncients
            .Where(a => a != null && !_isDisabled(a.Id.Entry))
            .OrderBy(a => a.Id.Entry, StringComparer.Ordinal)
            .FirstOrDefault();

        if (replacement is null)
        {
            Main.Logger.Error($"{actName}: every Ancient is disabled.");
            return;
        }

        rooms.Ancient = replacement;
        Main.Logger.Info($"{actName}: Ancient {ancient.Id.Entry} was disabled, using {replacement.Id.Entry}.");
    }
}
