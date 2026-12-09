using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Loc;

namespace Sts2RoomFilter;

/// <summary>
/// Co-op with players who don't have this mod: only the host needs it.
///
/// Every game generates a new run's rooms itself, so one without the mod can't filter them, and the
/// host can't either without the two ending up with different rooms. A SAVED run is different: the
/// host sends it whole, rooms included, and the game loads what it gets. So the run starts unfiltered
/// for everyone, and if the host agrees it's reloaded once, in its first room, with the list applied
/// to the save. The others join the loaded lobby as they would after any Save and Quit.
/// </summary>
internal static class HostReload
{
    private static int _offer;   // a newer run makes an older offer stop

    /// <summary>Host, as a run begins: ask once everyone is in the first room.</summary>
    internal static void Offer(StartRunLobby lobby, IReadOnlyList<ulong> without, HashSet<string> filter) =>
        _ = OfferAsync(++_offer, lobby.NetService.Platform, without, filter);

    private static async Task OfferAsync(int offer, PlatformType platform, IReadOnlyList<ulong> without, HashSet<string> filter)
    {
        try
        {
            if (!await FirstRoomSaved(offer)) return;

            var seed = RunManager.Instance.DebugOnlyGetState()!.Rng.StringSeed;
            var names = string.Join(", ", without.Select(id => PlatformUtil.GetPlayerName(platform, id))).Replace("[", "[lb]");
            if (!await Ask(names))
            {
                Main.Logger.Info("The host kept every room for this run.");
                return;
            }
            if (offer != _offer || !InFirstRoom())
            {
                Main.Logger.Warn("The run has moved on, so it isn't reloaded.");
                return;
            }
            await Reload(platform, seed, filter);
        }
        catch (Exception ex)
        {
            Main.Logger.Error($"Could not reload the run with the filter: {ex}");
        }
    }

    private static bool InFirstRoom() =>
        RunManager.Instance.IsInProgress && RunManager.Instance.DebugOnlyGetState() is { CurrentActIndex: 0, VisitedMapCoords.Count: <= 1 };

    /// <summary>Waits for the first room to be entered (the game saves just before) with no other popup open.</summary>
    private static async Task<bool> FirstRoomSaved(int offer)
    {
        bool started = false;
        for (int i = 0; offer == _offer; i++)
        {
            await Wait(1);
            if (!InFirstRoom())
            {
                // Still loading the run, or it's over or past its first room.
                if (started || i > 180) return false;
                continue;
            }
            started = true;
            if (RunManager.Instance.DebugOnlyGetState() is { VisitedMapCoords.Count: 1, CurrentRoom: not null }
                && SaveManager.Instance is { HasMultiplayerRunSave: true, CurrentRunSaveTask: null }
                && NModalContainer.Instance is { OpenModal: null })
                return true;
        }
        return false;
    }

    private static async Task<bool> Ask(string names)
    {
        var popup = NGenericPopup.Create() ?? throw new InvalidOperationException("no popup");
        NModalContainer.Instance!.Add(popup);
        // The popup only takes the game's own texts, so it gets one of those first and then ours.
        var ok = new LocString("main_menu_ui", "GENERIC_POPUP.ok");
        var answer = popup.WaitForConfirmation(ok, ok, ok, ok);
        var inside = popup.GetNode<NVerticalPopup>("VerticalPopup");
        inside.SetText(L.T("Use your room filter?"),
            L.F("Not everyone has Room Filter ({0}), so this run started with every room.\n\n" +
                "To use your list, reload the run once. The others go back to the main menu and have to join you again.", names));
        inside.YesButton.SetText(L.T("Reload"));
        inside.NoButton.SetText(L.T("Keep all rooms"));
        return await answer;
    }

    /// <summary>Save and Quit, then Load, the way the game's own buttons do it, with the list applied in between.</summary>
    private static async Task Reload(PlatformType platform, string seed, HashSet<string> filter)
    {
        Main.Logger.Info($"Reloading the run to apply the host's filter ({filter.Count} disabled).");
        await NGame.Instance!.ReturnToMainMenu();
        for (int i = 0; i < 60 && NGame.Instance?.MainMenu is null; i++) await Wait(0.5);
        var menu = NGame.Instance?.MainMenu ?? throw new InvalidOperationException("the main menu didn't open");

        var read = SaveManager.Instance.LoadAndCanonicalizeMultiplayerRunSave(PlatformUtil.GetLocalPlayerId(platform));
        if (read.SaveData is not { } run) throw new InvalidOperationException($"the save can't be read ({read.Status})");
        if (run.SerializableRng.Seed != seed) throw new InvalidOperationException("the save is of another run");

        try
        {
            Patches.GenerateRoomsPatch.PruneSave(run, filter.Contains);
        }
        catch (Exception ex)
        {
            // The run is fine, only not filtered: let everyone back into it.
            Main.Logger.Error($"The filter couldn't be applied, so the run goes on with every room: {ex.Message}");
        }
        menu.OpenMultiplayerSubmenu().StartHost(run);
    }

    private static async Task Wait(double seconds)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        await tree.ToSignal(tree.CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
    }
}
