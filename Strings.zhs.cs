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
        ["ACT {0} - {1}"] = "阶段{0}：{1}",
        ["ACT {0} - {1} (alternate biome)"] = "阶段{0}：{1}（另一种区域）",
        ["ANY ACT - SHARED CONTENT"] = "任意阶段：共享内容",
        ["NOT TIED TO ONE ACT"] = "不限阶段",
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

        // SSMM: settings and Control Panel
        ["Filter rooms"] =
            "过滤房间",
        ["Turn this off to play with every room without losing your checkboxes. Applies to your next run. In co-op, the host's choice counts."] =
            "关闭后会使用所有房间，但会保留你的勾选。从下一局开始生效。联机时以房主的设置为准。",
        ["Show what's turned off"] =
            "显示已禁用的房间",
        ["Every room is allowed."] =
            "所有房间都已允许。",
        ["Allow every room again"] =
            "重新允许所有房间",
        ["Ticks every checkbox. Your old list is kept next to it as filter.backup.json."] =
            "勾选所有选项。旧列表会在同一位置保存为filter.backup.json。",
        ["Every room is allowed again, from your next run."] =
            "从下一局开始，所有房间都会重新允许。",
    };
}
