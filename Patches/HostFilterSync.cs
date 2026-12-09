using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;

namespace Sts2RoomFilter.Patches;

/// <summary>
/// Co-op: the HOST's checkboxes apply to everyone in the run.
///
/// WHY THIS IS NEEDED (research/decompiled-answers.md §1): RunManager.SetUpNewMultiplayer calls
/// GenerateRooms on EVERY peer, from the shared seed. Each peer prunes its own baked RoomSet, so
/// two different filters give two different maps and fights, and the run desyncs at the first
/// combat. Every peer must therefore prune with the same list, and the host's is the one used.
///
/// HOW IT TRAVELS: appended to the end of the game's own LobbyBeginRunMessage, the message the
/// host sends with the seed when the run starts. That means:
///   * it arrives in the same packet as the seed, so it can never be late or out of order;
///   * no new INetMessage type, so the wire ID table is not renumbered (see Sts2Trade's TradeNet);
///   * one message per packet (NetMessageBus.TryDeserializeMessage), so trailing bytes are ours.
///
/// Loaded runs and rejoins never call GenerateRooms -- their rooms come from the save -- so the
/// run start is the only moment this has to cover.
///
/// The mod is optional (affects_gameplay is false), so some players may not have it. The host only
/// filters here when everyone has this exact version. Otherwise it sends no list and nobody filters,
/// so all the maps still match, and <see cref="HostReload"/> offers the way that works without the
/// mod. A client that gets no list (that, or a host without the mod) rewinds the reader and runs
/// unfiltered, which matches the host.
/// </summary>
internal static class HostFilterSync
{
    /// <summary>"RFH1": marks the block so a client never mistakes other bytes for a filter.</summary>
    private const int Magic = 0x31484652;

    /// <summary>Far above the ~150 known ids; anything bigger is corrupt, not a filter.</summary>
    private const int MaxIds = 4096;

    /// <summary>
    /// The disabled ids that apply to the multiplayer run being generated: the host's own list on
    /// the host, the received list on a client. Null means nothing was received, so the run is
    /// generated unfiltered.
    /// </summary>
    internal static HashSet<string>? RunFilter { get; private set; }

    /// <summary>True on a client whose RunFilter came from the host.</summary>
    internal static bool FromHost { get; private set; }

    private static MethodInfo? _setBitPosition;

    /// <summary>
    /// Set by Resolve. Each patch below checks it in Prepare(), so if anything moved in a game
    /// update none of them is applied and co-op falls back to unfiltered on every peer.
    /// </summary>
    internal static bool Ready { get; private set; }

    internal static bool Resolve(out string? error)
    {
        _setBitPosition = AccessTools.PropertySetter(typeof(PacketReader), nameof(PacketReader.BitPosition));
        if (_setBitPosition is null) { error = "PacketReader.BitPosition setter not found"; return false; }
        if (AccessTools.Method(typeof(StartRunLobby), "BeginRunForAllPlayers") is null)
        {
            error = "StartRunLobby.BeginRunForAllPlayers not found";
            return false;
        }
        error = null;
        Ready = true;
        return true;
    }

    private static HashSet<string> SnapshotLocal() =>
        new(ModMenuPage.FilterRooms ? FilterConfig.SnapshotDisabled() : [], StringComparer.Ordinal);

    private static string ModAndVersion => $"{Main.ModId}-{Main.Version}";   // as the game lists mods when players connect

    private static List<ulong> PlayersWithoutMod(StartRunLobby lobby) =>
        lobby.NetService is not INetHostGameService host ? []
        : lobby.Players.Select(p => p.id)
            .Where(id => id != host.NetId && host.GetVersionInfoForPeer(id)?.otherMods?.Contains(ModAndVersion) != true).ToList();

    /// <summary>Host: freeze the filter at the moment the run starts.</summary>
    [HarmonyPatch(typeof(StartRunLobby), "BeginRunForAllPlayers")]
    private static class BeginRunForAllPlayersPatch
    {
        private static bool Prepare() => Ready;

        [HarmonyPrefix]
        private static void Prefix(StartRunLobby __instance)
        {
            RunFilter = null;
            FromHost = false;
            try
            {
                var filter = SnapshotLocal();
                var without = PlayersWithoutMod(__instance);
                if (without.Count > 0)
                {
                    Main.Logger.Info($"{without.Count} player(s) don't have {ModAndVersion}, so this run starts unfiltered for everyone.");
                    if (filter.Count > 0) HostReload.Offer(__instance, without, filter);
                    return;
                }
                RunFilter = filter;
                Main.Logger.Info($"Hosting a co-op run: sending this filter to every player " +
                                 $"({RunFilter.Count} disabled).");
            }
            catch (Exception ex)
            {
                Main.Logger.Error($"Could not snapshot the filter for co-op: {ex}");
            }
        }
    }

    /// <summary>Host: append the filter after the game's own fields.</summary>
    [HarmonyPatch(typeof(LobbyBeginRunMessage), nameof(LobbyBeginRunMessage.Serialize))]
    private static class SerializePatch
    {
        private static bool Prepare() => Ready;

        [HarmonyPostfix]
        private static void Postfix(PacketWriter writer)
        {
            // No list: the host doesn't filter this run either (see Prefix above).
            if (RunFilter is null) return;
            var ids = RunFilter.OrderBy(id => id, StringComparer.Ordinal).ToList();

            writer.WriteInt(Magic);
            writer.WriteInt(ids.Count);
            foreach (var id in ids) writer.WriteString(id);
        }
    }

    /// <summary>Client: read the host's filter, or rewind if it is not there.</summary>
    [HarmonyPatch(typeof(LobbyBeginRunMessage), nameof(LobbyBeginRunMessage.Deserialize))]
    private static class DeserializePatch
    {
        private static bool Prepare() => Ready;

        [HarmonyPostfix]
        private static void Postfix(PacketReader reader)
        {
            int start = reader.BitPosition;
            RunFilter = null;
            FromHost = false;
            try
            {
                if (reader.ReadInt() != Magic) { Rewind(reader, start, "no filter block"); return; }

                int count = reader.ReadInt();
                if (count < 0 || count > MaxIds) { Rewind(reader, start, $"bad count {count}"); return; }

                var ids = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < count; i++) ids.Add(reader.ReadString());

                RunFilter = ids;
                FromHost = true;
                Main.Logger.Info($"Joined a co-op run: using the host's filter ({ids.Count} disabled). " +
                                 "Your own checkboxes are ignored for this run.");
            }
            catch (Exception ex)
            {
                RunFilter = null;
                FromHost = false;
                Rewind(reader, start, ex.Message);
            }
        }

        private static void Rewind(PacketReader reader, int start, string why)
        {
            try { _setBitPosition?.Invoke(reader, new object[] { start }); }
            catch (Exception ex) { Main.Logger.Error($"Could not rewind the packet reader: {ex.Message}"); }
            Main.Logger.Warn($"The host sent no Room Filter settings ({why}). " +
                             "This co-op run will be generated unfiltered.");
        }
    }
}
