# Room Filter

A mod for Slay the Spire 2. [Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3816214741).

Room Filter adds a **Rooms** tab to the game's Settings screen with 147 checkboxes, one for every normal encounter, elite, boss, event and Ancient in the game. They're sorted by act and room type, with a heading for each group.

Untick a room and the map stops generating it. Use it on the event you've read forty times, the elite that wrecks one particular character, or the Ancient you never pick.

The tab is made from the game's own settings widgets, so it looks like part of the menu.

If you untick so much that an act can't be generated, the run won't start and a message tells you why. Each act needs at least one room of each type left ticked.

In co-op, the host's checkboxes apply to everyone. They're sent to the other players when the run starts, so everyone plays the same map, and the other players' own checkboxes are ignored for that run. The Rooms tab says so at the top.

**Co-op:** this mod changes gameplay, so everyone in the lobby needs the same version of it or the game won't let them join.

## Known limitations

- Room names come from the game's own text, so they show in your language. The mod's own text is in English or Chinese (Simplified or Traditional).
- Sections don't collapse yet, so it's a long scroll.

## Building

You need the .NET 9 SDK. Run `dotnet build -c Release`. It uses your installed copy of the game if it finds one, and public reference assemblies if it doesn't. The mod is `bin/Release/net9.0/Sts2RoomFilter.dll` plus `Sts2RoomFilter.json`.

Built for game version 0.111.1. Some code comments mention `docs/`, `research/` and `tools/` files from my own workspace. They aren't in this repo and you don't need them to build.

## License

The code in this repo is under the [MIT license](LICENSE). This is an unofficial fan mod. Slay the Spire 2 belongs to Mega Crit, and none of the game's files are included.

## 简体中文

在游戏设置中新增“房间”标签页，游戏中的每一个普通战斗、精英、Boss、事件和先古之民都有一个勾选框，按幕和房间类型分组。取消勾选后，地图就不再生成该房间。

如果取消得太多，导致某一幕无法生成，这局游戏就不会开始，并会提示原因：每一幕的每种房间类型至少要保留一个。

多人游戏中以房主的勾选为准，开局时同步给所有玩家。多人游戏中，所有玩家都需要安装相同版本的本模组，否则无法加入。

本模组的界面文字支持简体中文和繁體中文，跟随游戏的语言设置。
