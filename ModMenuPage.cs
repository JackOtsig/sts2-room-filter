using System.ComponentModel;
using System.Text.Json.Serialization;
using ModMenu;
using Sts2Loc;

namespace Sts2RoomFilter;

/// <summary>
/// Room Filter's settings and buttons in SSMM (Slay the Spire Mod Menu), which finds this class by its name.
/// Nothing here needs SSMM: without it, FilterRooms stays on and the checkboxes are in Settings > Rooms.
/// </summary>
internal static class ModMenuPage
{
    /// <summary>The level of page SSMM can show, set by SSMM after every mod has loaded. 0 without SSMM.</summary>
    internal static int MenuApi { get; private set; }

    /// <summary>Checklists came with level 2. Below that, the checkboxes need the Rooms tab.</summary>
    internal static bool ShowsCheckboxes => MenuApi >= 2;

    [DisplayName("Filter rooms")]
    [Description("Turn this off to play with every room without losing your checkboxes.")]
    [Setting(Applies = Applies.NextRun, HostDecides = true, BlockedBy = nameof(WhyNotNow))]
    public static bool FilterRooms { get; set; } = true;

    /// <summary>Kept in filter.json by the mod ([JsonIgnore]), so the list also works without SSMM.</summary>
    [DisplayName("Rooms that can appear"), JsonIgnore]
    [Description("Untick a fight, elite, boss, event or Ancient and the map stops generating it.")]
    [Setting(Choices = nameof(Rooms), Check = nameof(WhyNot), Applies = Applies.NextRun, HostDecides = true, BlockedBy = nameof(WhyNotNow))]
    public static HashSet<string> Allowed
    {
        get => [.. FilterConfig.AllKnownIds().Where(id => !FilterConfig.IsDisabled(id))];
        set
        {
            // Ids this build doesn't know (another game version, or another mod) stay as they are.
            var known = FilterConfig.AllKnownIds().ToHashSet();
            FilterConfig.Replace(FilterConfig.SnapshotDisabled().Where(id => !known.Contains(id))
                .Concat(known.Where(id => !value.Contains(id))));
        }
    }

    [DisplayName("Show what's turned off"), Action(BlockedBy = nameof(NothingOff))]
    public static string ShowDisabled() =>
        NothingOff() ?? string.Join(", ", FilterConfig.SnapshotDisabled().Select(id => FilterConfig.DisplayName(id)).Order());

    [DisplayName("Allow every room again")]
    [Description("Your old list is kept next to it as filter.backup.json.")]
    [Action(Confirm = "This ticks every room in Room Filter's list.", BlockedBy = nameof(NothingOff))]
    public static string AllowAll()
    {
        if (NothingOff() is { } nothing) return nothing;   // an older SSMM doesn't ask BlockedBy
        File.Copy(FilterConfig.ConfigPath, Path.Combine(FilterConfig.ConfigDirectory, "filter.backup.json"), overwrite: true);
        FilterConfig.Replace([]);
        Ui.SettingsTabInjector.RefreshTicks();
        return L.T("Every room is allowed again, from your next run.");
    }

    private static IEnumerable<(string Value, string Label, string Group)> Rooms()
    {
        string act = "", type = "";
        foreach (var entry in FilterConfig.BuildMenu())
            switch (entry)
            {
                case FilterConfig.MenuHeading { Level: 0 } heading: act = heading.Text; break;
                case FilterConfig.MenuHeading heading: type = heading.Text; break;
                case FilterConfig.MenuToggle toggle: yield return (toggle.Id, toggle.Label, $"{act} / {type}"); break;
            }
    }

    private static string? WhyNot(HashSet<string> next) =>
        PoolGuard.NewViolations(FilterConfig.IsDisabled, id => !next.Contains(id)).Count > 0
            ? L.T("At least one of every room type has to stay on in each act.") : null;

    private static string? WhyNotNow() =>
        !Main.Running ? L.T("Room Filter couldn't start on this version of the game, so no rooms are filtered.")
        : FilterConfig.Unreadable ? L.T("Your filter.json can't be read, so no rooms are filtered. Fix or delete it, then restart the game.")
        : null;

    private static string? NothingOff() => WhyNotNow() ?? (FilterConfig.DisabledCount == 0 ? L.T("Every room is allowed.") : null);

    internal static string Translate(string english) => L.T(english);
}
