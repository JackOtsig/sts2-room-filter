namespace Sts2Loc;

/// <summary>Simplified Chinese (zhs) text for Sts2RoomFilter. Keys are the exact English passed to L.T / L.F.</summary>
/// <remarks>
/// Encounter, event, Ancient and act names are NOT here: FilterConfig.DisplayName reads them from
/// the game's own loc tables at runtime, so they always match the game's wording.
/// </remarks>
internal static partial class L
{
    private static readonly Dictionary<string, string> Zhs = new()
    {
        // Settings tab
        ["Rooms"] = "房间",

        // Menu headings
        ["In co-op, the host's choices apply to everyone"] = "多人游戏中，所有人都以房主的选择为准",
        ["Act {0} - {1}"] = "阶段{0}：{1}",
        ["Act {0} - {1} (Alternate Biome)"] = "阶段{0}：{1}（另一种区域）",
        ["Any Act - Shared Content"] = "任意阶段：共享内容",
        ["Not Tied to One Act"] = "不限阶段",
        ["{0} ({1})"] = "{0}（{1}）",
        ["Opening fights"] = "开场战斗",
        ["Normal monster rooms"] = "普通敌人房间",
        ["Elite rooms"] = "精英房间",
        ["Bosses"] = "Boss",
        ["Events (? rooms)"] = "事件（？房间）",
        ["Ancients"] = "先古之民",
        ["Content the game data does not assign to an act"] = "游戏数据未归入任何阶段的内容",

        // Tooltip on a refused toggle
        ["{0} cannot be disabled: at least one of every room type must stay enabled in each act."] =
            "无法禁用{0}：每个阶段的每种房间都必须至少保留一项启用。",

        // Question to the host when someone doesn't have the mod
        ["Use your room filter?"] = "使用你的房间过滤？",
        ["Not everyone has Room Filter ({0}), so this run started with every room.\n\n" +
         "To use your list, reload the run once. The others go back to the main menu and have to join you again."] =
            "有玩家没有安装Room Filter（{0}），因此本局以所有房间开始。\n\n要使用你的列表，需要重新加载本局一次。其他玩家会回到主菜单，需要重新加入。",
        ["Reload"] = "重新加载",
        ["Keep all rooms"] = "保留所有房间",

        // SSMM: settings and Control Panel
        ["Filter rooms"] =
            "过滤房间",
        ["Turn this off to play with every room without losing your checkboxes."] =
            "关闭后会使用所有房间，但会保留你的勾选。",
        ["Rooms that can appear"] =
            "可以出现的房间",
        ["Untick a fight, elite, boss, event or Ancient and the map stops generating it."] =
            "取消勾选某个战斗、精英、Boss、事件或先古之民后，地图就不再生成它。",
        ["At least one of every room type has to stay on in each act."] =
            "每个阶段的每种房间都必须至少保留一项。",
        ["Room Filter couldn't start on this version of the game, so no rooms are filtered."] =
            "Room Filter无法在此游戏版本上启动，因此不会过滤任何房间。",
        ["Your filter.json can't be read, so no rooms are filtered. Fix or delete it, then restart the game."] =
            "无法读取你的filter.json，因此不会过滤任何房间。请修复或删除该文件，然后重启游戏。",
        ["Show what's turned off"] =
            "显示已禁用的房间",
        ["Every room is allowed."] =
            "所有房间都已允许。",
        ["Allow every room again"] =
            "重新允许所有房间",
        ["Your old list is kept next to it as filter.backup.json."] =
            "旧列表会在同一位置保存为filter.backup.json。",
        ["This ticks every room in Room Filter's list."] =
            "这会勾选Room Filter列表中的所有房间。",
        ["Every room is allowed again, from your next run."] =
            "从下一局开始，所有房间都会重新允许。",
    };
}
