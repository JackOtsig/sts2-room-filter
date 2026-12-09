using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using MegaCrit.Sts2.Core.Localization;
using Sts2Loc;
using Sts2RoomFilter.Generated;

namespace Sts2RoomFilter;

/// <summary>
/// The disabled-content set, loaded from a JSON file in the Godot user directory.
///
/// NOT under &lt;game&gt;/mods/: the loader deserialises EVERY .json below mods/ as a candidate
/// ModManifest, so dropping a config there would have it parsed as a (broken) mod manifest.
/// The LAN Multiplayer mod puts its settings in the user dir for exactly this reason.
///
/// Edited in SSMM (ModMenuPage), in the "Rooms" tab in Settings for players without it, or by hand.
/// </summary>
public static class FilterConfig
{
    private sealed class ConfigFile
    {
        [JsonPropertyName("_readme")]
        public string[] Readme { get; set; } = Array.Empty<string>();

        /// <summary>Content ids that may NOT appear. Everything not listed stays enabled.</summary>
        [JsonPropertyName("disabled")]
        public List<string> Disabled { get; set; } = new();
    }

    private static readonly JsonSerializerOptions _json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    // Ordinal: these are exact Model.Id.Entry strings, never culture-sensitive.
    private static HashSet<string> _disabled = new(StringComparer.Ordinal);

    public static int DisabledCount => _disabled.Count;

    /// <summary>filter.json is there but couldn't be read at launch. Nothing is filtered, and the file is left alone.</summary>
    public static bool Unreadable { get; private set; }

    public static bool IsDisabled(string contentId) => _disabled.Contains(contentId);

    /// <summary>A copy of the disabled ids, sorted ordinally. Sent to every player in co-op.</summary>
    public static IReadOnlyList<string> SnapshotDisabled() =>
        _disabled.OrderBy(id => id, StringComparer.Ordinal).ToList();

    public static string ConfigDirectory => Path.Combine(OS.GetUserDataDir(), "Sts2RoomFilter");
    public static string ConfigPath => Path.Combine(ConfigDirectory, "filter.json");
    public static string ReferencePath => Path.Combine(ConfigDirectory, "available-ids.txt");

    /// <summary>
    /// Load the config, writing a default (nothing disabled) plus a human-readable id reference
    /// on first run so the file is discoverable without reading the source.
    /// </summary>
    public static void Load()
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            WriteReferenceFile();

            if (!File.Exists(ConfigPath))
            {
                WriteDefaultConfig();
                _disabled = new HashSet<string>(StringComparer.Ordinal);
                Main.Logger.Info($"Wrote a default config to {ConfigPath} (nothing disabled).");
                return;
            }

            var parsed = JsonSerializer.Deserialize<ConfigFile>(File.ReadAllText(ConfigPath), _json);
            _disabled = new HashSet<string>(parsed?.Disabled ?? new List<string>(), StringComparer.Ordinal);

            // Unknown ids are reported, never silently dropped: a game patch may have renamed
            // something, and quietly rewriting the player's file would hide that.
            var known = new HashSet<string>(AllKnownIds(), StringComparer.Ordinal);
            var unknown = _disabled.Where(id => !known.Contains(id)).ToList();
            if (unknown.Count > 0)
                Main.Logger.Warn($"{unknown.Count} disabled id(s) are not in this build's content list " +
                                 $"(renamed or from another mod): {string.Join(", ", unknown)}");

            Main.Logger.Info($"Loaded filter: {_disabled.Count} item(s) disabled.");
        }
        catch (Exception ex)
        {
            // Fail OPEN: a malformed config must never stop the game from launching, and
            // "everything enabled" is the harmless interpretation.
            _disabled = new HashSet<string>(StringComparer.Ordinal);
            Unreadable = true;
            Main.Logger.Error($"Could not read {ConfigPath}, running unfiltered: {ex.Message}");
        }
    }

    private static void WriteDefaultConfig()
    {
        var file = new ConfigFile
        {
            Readme = new[]
            {
                "Slay the Spire 2 - Room Filter. List content ids under \"disabled\" to stop them appearing.",
                "Ids are the game's own Model.Id.Entry strings; see available-ids.txt next to this file.",
                "Example: \"disabled\": [\"BYRDONIS_NEST\", \"NIBBITS_WEAK\"]",
                "Changes apply to the NEXT run you start; a run's rooms are baked when it begins.",
                "In co-op the HOST's list applies to everyone; it is sent with the seed when the run",
                "starts. A joining player's own list is ignored for that run.",
                "RULE: every room type must keep at least one entry enabled in every act.",
                "  The menu (SSMM, or Settings > Rooms without it) refuses a change that would break this. If you edit",
                "  this file by hand and break it, the run REFUSES TO START and the log says which",
                "  act and which type is empty - it does not silently fix it for you.",
                "  Note shared events count toward every act, so disabling all of one act's own",
                "  events is fine while any of the 18 shared events are still enabled.",
            },
            Disabled = new List<string>(),
        };
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(file, _json), Encoding.UTF8);
    }

    /// <summary>Human-readable id list so the config can be edited without reading code.</summary>
    private static void WriteReferenceFile()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Slay the Spire 2 - Room Filter: every id you can put in filter.json's \"disabled\" list.");
        sb.AppendLine($"Generated for game content as of mod build {Main.Version}. {SpireContentIds.TogglableCount} items.");
        sb.AppendLine();

        void Section(string title, IEnumerable<string> ids)
        {
            var list = ids.ToList();
            if (list.Count == 0) return;
            sb.AppendLine($"== {title} ({list.Count}) ==");
            foreach (var id in list) sb.AppendLine("  " + id);
            sb.AppendLine();
        }

        void Act(string name, string[] weak, string[] normal, string[] elites, string[] bosses, string[] events, string[] ancients)
        {
            sb.AppendLine($"######## {name} ########");
            Section($"{name}: opening fights", weak);
            Section($"{name}: normal fights", normal);
            Section($"{name}: elites", elites);
            Section($"{name}: bosses", bosses);
            Section($"{name}: events (act-exclusive)", events);
            Section($"{name}: ancients", ancients);
        }

        Act("Act 1 - Overgrowth", SpireContentIds.Overgrowth.WeakEncounters, SpireContentIds.Overgrowth.NormalEncounters,
            SpireContentIds.Overgrowth.Elites, SpireContentIds.Overgrowth.Bosses,
            SpireContentIds.Overgrowth.Events, SpireContentIds.Overgrowth.Ancients);
        Act("Act 1 - Underdocks", SpireContentIds.Underdocks.WeakEncounters, SpireContentIds.Underdocks.NormalEncounters,
            SpireContentIds.Underdocks.Elites, SpireContentIds.Underdocks.Bosses,
            SpireContentIds.Underdocks.Events, SpireContentIds.Underdocks.Ancients);
        Act("Act 2 - Hive", SpireContentIds.Hive.WeakEncounters, SpireContentIds.Hive.NormalEncounters,
            SpireContentIds.Hive.Elites, SpireContentIds.Hive.Bosses,
            SpireContentIds.Hive.Events, SpireContentIds.Hive.Ancients);
        Act("Act 3 - Glory", SpireContentIds.Glory.WeakEncounters, SpireContentIds.Glory.NormalEncounters,
            SpireContentIds.Glory.Elites, SpireContentIds.Glory.Bosses,
            SpireContentIds.Glory.Events, SpireContentIds.Glory.Ancients);

        sb.AppendLine("######## Not tied to one act ########");
        Section("Shared events (can appear in any act)", SpireContentIds.SharedEvents);
        Section("Ancients", SpireContentIds.AncientEvents);
        sb.AppendLine("Note: these event-spawned fights belong to a parent event and are NOT filterable:");
        foreach (var id in SpireContentIds.EventSpawnedEncounters) sb.AppendLine("  " + id);

        File.WriteAllText(ReferencePath, sb.ToString(), Encoding.UTF8);
    }


    /// <summary>One line in the menu: either a heading or a toggle.</summary>
    public abstract record MenuEntry;

    /// <param name="Level">0 = act heading (gets a divider above it), 1 = room-type subheading.</param>
    /// <param name="Count">How many toggles a room-type subheading has under it. SSMM counts them itself.</param>
    public sealed record MenuHeading(string Text, int Level, int Count = 0) : MenuEntry;

    public sealed record MenuToggle(string Id, string Label) : MenuEntry;

    /// <summary>
    /// The menu, ordered: each act, then shared content, then anything unassigned.
    ///
    /// Act is NOT a partition of the content, which is why this is built by hand:
    ///   * OVERGROWTH and UNDERDOCKS are both act index 0 -- two Act 1 biomes, one of which is
    ///     picked per run, so BOTH must be filterable.
    ///   * 18 events are type=Shared and can appear in ANY act, so they get their own section.
    ///   * NEOW and SUNKEN_STATUE appear in both Act 1 biomes. They are listed under both (the
    ///     UI keeps the duplicate tickboxes in sync, since one id is one setting).
    ///   * TUNNELER_NORMAL, DARV and THE_ARCHITECT have no act in the content data at all --
    ///     DARV can show up in Act 2 or 3, and the others look like data gaps -- so rather than
    ///     silently dropping them they go in a clearly-labelled section.
    /// </summary>
    public static IReadOnlyList<MenuEntry> BuildMenu()
    {
        var entries = new List<MenuEntry>();

        void Heading(string text, int level) => entries.Add(new MenuHeading(text, level));

        // Shown first so nobody wonders why their ticks did nothing in someone else's lobby.
        Heading(L.T("In co-op, the host's choices apply to everyone"), 1);

        // Names come from the game's own loc tables, so they follow the player's language.
        void Toggles(string subheading, string? locTable, IEnumerable<string> ids)
        {
            var list = ids.Where(id => !string.IsNullOrWhiteSpace(id))
                          .Distinct(StringComparer.Ordinal)
                          .Select(id => (Id: id, Label: DisplayName(id, locTable)))
                          .OrderBy(row => row.Label, StringComparer.CurrentCultureIgnoreCase)
                          .ToList();
            if (list.Count == 0) return;

            entries.Add(new MenuHeading(subheading, 1, list.Count));
            foreach (var (id, label) in list)
                entries.Add(new MenuToggle(id, label));
        }

        void Act(string title, string[] weak, string[] normal, string[] elites,
                 string[] bosses, string[] events, string[] ancients)
        {
            Heading(title, 0);
            Toggles(L.T("Opening fights"), EncountersTable, weak);
            Toggles(L.T("Normal monster rooms"), EncountersTable, normal);
            Toggles(L.T("Elite rooms"), EncountersTable, elites);
            Toggles(L.T("Bosses"), EncountersTable, bosses);
            Toggles(L.T("Events (? rooms)"), EventsTable, events);
            Toggles(L.T("Ancients"), AncientsTable, ancients);
        }

        Act(L.F("ACT {0} - {1}", 1, ActName(SpireContentIds.Overgrowth.ActId)),
            SpireContentIds.Overgrowth.WeakEncounters, SpireContentIds.Overgrowth.NormalEncounters,
            SpireContentIds.Overgrowth.Elites, SpireContentIds.Overgrowth.Bosses,
            SpireContentIds.Overgrowth.Events, SpireContentIds.Overgrowth.Ancients);

        Act(L.F("ACT {0} - {1} (alternate biome)", 1, ActName(SpireContentIds.Underdocks.ActId)),
            SpireContentIds.Underdocks.WeakEncounters, SpireContentIds.Underdocks.NormalEncounters,
            SpireContentIds.Underdocks.Elites, SpireContentIds.Underdocks.Bosses,
            SpireContentIds.Underdocks.Events, SpireContentIds.Underdocks.Ancients);

        Act(L.F("ACT {0} - {1}", 2, ActName(SpireContentIds.Hive.ActId)),
            SpireContentIds.Hive.WeakEncounters, SpireContentIds.Hive.NormalEncounters,
            SpireContentIds.Hive.Elites, SpireContentIds.Hive.Bosses,
            SpireContentIds.Hive.Events, SpireContentIds.Hive.Ancients);

        Act(L.F("ACT {0} - {1}", 3, ActName(SpireContentIds.Glory.ActId)),
            SpireContentIds.Glory.WeakEncounters, SpireContentIds.Glory.NormalEncounters,
            SpireContentIds.Glory.Elites, SpireContentIds.Glory.Bosses,
            SpireContentIds.Glory.Events, SpireContentIds.Glory.Ancients);

        Heading(L.T("ANY ACT - SHARED CONTENT"), 0);
        Toggles(L.T("Events (? rooms)"), EventsTable, SpireContentIds.SharedEvents);

        // Anything the content data does not place in an act. Computed, not hardcoded, so a
        // regenerated id list cannot silently hide content from the menu.
        var placed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var act in new[]
        {
            (SpireContentIds.Overgrowth.WeakEncounters, SpireContentIds.Overgrowth.NormalEncounters, SpireContentIds.Overgrowth.Elites, SpireContentIds.Overgrowth.Bosses, SpireContentIds.Overgrowth.Events, SpireContentIds.Overgrowth.Ancients),
            (SpireContentIds.Underdocks.WeakEncounters, SpireContentIds.Underdocks.NormalEncounters, SpireContentIds.Underdocks.Elites, SpireContentIds.Underdocks.Bosses, SpireContentIds.Underdocks.Events, SpireContentIds.Underdocks.Ancients),
            (SpireContentIds.Hive.WeakEncounters, SpireContentIds.Hive.NormalEncounters, SpireContentIds.Hive.Elites, SpireContentIds.Hive.Bosses, SpireContentIds.Hive.Events, SpireContentIds.Hive.Ancients),
            (SpireContentIds.Glory.WeakEncounters, SpireContentIds.Glory.NormalEncounters, SpireContentIds.Glory.Elites, SpireContentIds.Glory.Bosses, SpireContentIds.Glory.Events, SpireContentIds.Glory.Ancients),
        })
        {
            foreach (var arr in new[] { act.Item1, act.Item2, act.Item3, act.Item4, act.Item5, act.Item6 })
                foreach (var id in arr) placed.Add(id);
        }
        foreach (var id in SpireContentIds.SharedEvents) placed.Add(id);

        var strays = SpireContentIds.AllEvents
            .Concat(SpireContentIds.AncientEvents)
            .Concat(SpireContentIds.AllNormalEncounters)
            .Concat(SpireContentIds.AllWeakEncounters)
            .Concat(SpireContentIds.AllElites)
            .Concat(SpireContentIds.AllBosses)
            .Where(id => !placed.Contains(id))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (strays.Count > 0)
        {
            Heading(L.T("NOT TIED TO ONE ACT"), 0);
            Toggles(L.T("Content the game data does not assign to an act"), null, strays);
        }

        return entries;
    }

    private const string EncountersTable = "encounters";
    private const string EventsTable = "events";
    private const string AncientsTable = "ancients";

    /// <summary>
    /// The game's own name for a content id, in the player's language: the same "&lt;ID&gt;.title"
    /// entry EncounterModel.Title / EventModel.Title read (tables "encounters", "events", and
    /// "ancients" for AncientEventModel). Checked with LocString.GetIfExists first, because
    /// resolving a missing key throws. A null table tries all three. Falls back to
    /// <see cref="Humanize"/> if the lookup fails.
    /// </summary>
    public static string DisplayName(string contentId, string? locTable = null)
    {
        var tables = locTable is null
            ? new[] { EncountersTable, EventsTable, AncientsTable }
            : new[] { locTable };
        foreach (var table in tables)
        {
            var title = GameText(table, contentId + ".title");
            if (title is not null) return title;
        }
        return Humanize(contentId);
    }

    /// <summary>An act's name from the game's "acts" table (ActModel.Title), upper-cased like the stock English headings.</summary>
    private static string ActName(string actId) =>
        (GameText("acts", actId + ".title") ?? Humanize(actId)).ToUpperInvariant();

    private static string? GameText(string table, string key)
    {
        try
        {
            var text = LocString.GetIfExists(table, key)?.GetFormattedText();
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }
        catch
        {
            return null;   // loc not ready, or a renamed key: the English fallback is fine
        }
    }

    /// <summary>Turn a content id into something readable: BYRDONIS_NEST -> "Byrdonis Nest".</summary>
    public static string Humanize(string contentId)
    {
        var parts = contentId.Split('_', StringSplitOptions.RemoveEmptyEntries);
        var words = parts
            .Where(p => p is not ("NORMAL" or "WEAK" or "ELITE" or "BOSS"))
            .Select(p => p.Length == 1 ? p : char.ToUpperInvariant(p[0]) + p.Substring(1).ToLowerInvariant());
        var text = string.Join(" ", words);
        return string.IsNullOrWhiteSpace(text) ? contentId : text;
    }

    public static void SetDisabled(string contentId, bool disabled)
    {
        if (disabled) _disabled.Add(contentId);
        else _disabled.Remove(contentId);
    }

    /// <summary>Replaces the whole list and saves it. If it can't be saved, the old list stays and this throws.</summary>
    public static void Replace(IEnumerable<string> disabled)
    {
        var before = _disabled;
        _disabled = new HashSet<string>(disabled, StringComparer.Ordinal);
        try
        {
            Write();
        }
        catch
        {
            _disabled = before;
            throw;
        }
        Main.Logger.Info($"Filter changed: {_disabled.Count} item(s) disabled. Applies to your next run.");
    }

    /// <summary>Persist the current set. A failure is only logged.</summary>
    public static void Save()
    {
        try
        {
            Write();
        }
        catch (Exception ex)
        {
            Main.Logger.Error($"Could not save {ConfigPath}: {ex.Message}");
        }
    }

    /// <summary>Writes the current set, preserving the readme block.</summary>
    private static void Write()
    {
        Directory.CreateDirectory(ConfigDirectory);
        var file = File.Exists(ConfigPath)
            ? JsonSerializer.Deserialize<ConfigFile>(File.ReadAllText(ConfigPath), _json) ?? new ConfigFile()
            : new ConfigFile();
        file.Disabled = SnapshotDisabled().ToList();
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(file, _json), Encoding.UTF8);
    }

    internal static IEnumerable<string> AllKnownIds() =>
        SpireContentIds.AllEvents
            .Concat(SpireContentIds.AncientEvents)
            .Concat(SpireContentIds.AllNormalEncounters)
            .Concat(SpireContentIds.AllWeakEncounters)
            .Concat(SpireContentIds.AllElites)
            .Concat(SpireContentIds.AllBosses);
}
