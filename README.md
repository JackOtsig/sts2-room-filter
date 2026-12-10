# Room Filter

A mod for Slay the Spire 2. [Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3816214741).

Room Filter gives you 147 checkboxes for the game's normal encounters, elites, bosses, events and Ancients. They're sorted by act and room type, with a heading for each group.

Untick a room and the map stops generating it. Use it on the event you've read forty times, the elite that wrecks one particular character, or the Ancient you never pick.

## Where the checkboxes are

- With SSMM (Slay the Spire Mod Menu) 0.2.0 or newer, they're in Room Filter's settings there. You can search them, fold each group, turn a whole group on or off, and switch the filter off without losing your list.
- Without SSMM, they're in a **Rooms** tab in the game's Settings screen. You don't need SSMM to use this mod.

Changes apply from your next run.

If you untick so much that an act can't be generated, the run won't start and a message tells you why. Each act needs at least one room of each type left ticked.

## Co-op

The host's checkboxes apply to everyone, and only the host needs the mod.

- If everyone has the same version, the run starts with the host's list.
- If someone doesn't, the run starts with every room, and the host is asked whether to reload it. The others go back to the main menu and join again, once, and the rest of the run uses the host's list. The host can also keep all the rooms.

Other players' own checkboxes are ignored.

## Known limitations

- Room names come from the game's own text, so they show in your language. The mod's own text is in English or Chinese (Simplified or Traditional).
- Sections don't collapse in the Rooms tab, so it's a long scroll. They do in SSMM.

![](docs/image.png)

![](docs/01-nossmm-roomfilter-settings-tab.png)

![](docs/02-ssmm-ssmm-sts2roomfilter.png)

## Building

You need the .NET 9 SDK. Run `dotnet build -c Release`. It uses your installed copy of the game if it finds one, and public reference assemblies if it doesn't. The mod is `bin/Release/net9.0/Sts2RoomFilter.dll` plus `Sts2RoomFilter.json`.

Built for game version 0.111.1. Some code comments mention `docs/`, `research/` and `tools/` files from my own workspace. They aren't in this repo and you don't need them to build.

## License

The code in this repo is under the [MIT license](LICENSE). This is an unofficial fan mod. Slay the Spire 2 belongs to Mega Crit, and none of the game's files are included.

## 简体中文

为游戏中的普通战斗、精英、Boss、事件和先古之民提供147个勾选框，按幕和房间类型分组。取消勾选后，地图就不再生成该房间。

如果装有SSMM（Slay the Spire Mod Menu）0.2.0或更新版本，勾选框在SSMM的Room Filter设置中；否则在游戏设置的“房间”标签页中。本模组不需要SSMM也能使用。

如果取消得太多，导致某一幕无法生成，这局游戏就不会开始，并会提示原因：每一幕的每种房间类型至少要保留一个。

多人游戏中以房主的勾选为准，只有房主需要安装本模组。如果有玩家没有安装，本局会先以所有房间开始，房主可以选择重新加载一次，其他玩家重新加入后即使用房主的列表。

本模组的界面文字支持简体中文和繁體中文，跟随游戏的语言设置。
