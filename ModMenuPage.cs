using System.ComponentModel;
using Sts2Loc;

namespace Sts2RoomFilter;

/// <summary>
/// Room Filter in SSMM. The checkboxes themselves stay in Settings > Rooms.
/// SSMM (Slay the Spire Mod Menu) finds this class by its name, so nothing here needs it: public
/// properties are settings, and methods with a DisplayName are buttons in its Control Panel.
/// Without SSMM, the settings keep the values below.
/// </summary>
internal static class ModMenuPage
{
    [DisplayName("Filter rooms")]
    [Description("Turn this off to play with every room without losing your checkboxes. Applies to your next run. In co-op, the host's choice counts.")]
    public static bool FilterRooms { get; set; } = true;

    [DisplayName("Show what's turned off")]
    public static string ShowDisabled()
    {
        var names = FilterConfig.SnapshotDisabled().Select(id => FilterConfig.DisplayName(id)).Order().ToList();
        return names.Count == 0 ? L.T("Every room is allowed.") : string.Join(", ", names);
    }

    [DisplayName("Allow every room again")]
    [Description("Ticks every checkbox. Your old list is kept next to it as filter.backup.json.")]
    public static string AllowAll()
    {
        if (FilterConfig.DisabledCount == 0) return L.T("Every room is allowed.");
        File.Copy(FilterConfig.ConfigPath, Path.Combine(FilterConfig.ConfigDirectory, "filter.backup.json"), overwrite: true);
        foreach (var id in FilterConfig.SnapshotDisabled()) FilterConfig.SetDisabled(id, false);
        FilterConfig.Save();
        Ui.SettingsTabInjector.RefreshTicks();
        return L.T("Every room is allowed again, from your next run.");
    }

    internal static string Translate(string english) => L.T(english);
}
