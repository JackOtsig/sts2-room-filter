using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace Sts2RoomFilter;

[ModInitializer(nameof(Initialize))]
public static class Main
{
    public const string ModId = "Sts2RoomFilter";
    public const string Version = "0.5.0";

    /// <summary>The game build this was verified against. Keep in step with the csproj + manifest.</summary>
    public const string VerifiedAgainstGameVersion = "0.111.1";

    public static Logger Logger { get; } = new(ModId, LogType.Generic);

    /// <summary>The patches are in. False when a game update moved something and the mod switched itself off.</summary>
    internal static bool Running { get; private set; }

    public static void Initialize()
    {
        try
        {
            // First, even if the rest can't start: SSMM shows the list either way.
            FilterConfig.Load();

            // Fail closed on a moved target rather than binding something half-working.
            if (!Patches.GenerateRoomsPatch.Resolve(out string? error))
            {
                Logger.Error(
                    $"{ModId} {Version} disabled: {error}. " +
                    $"Verified against game {VerifiedAgainstGameVersion}; re-run tools/decompile.ps1 against the current build.");
                return;
            }

            // Co-op sync is optional: if it cannot bind, singleplayer still filters and co-op
            // runs stay unfiltered on every peer (all peers run the same build, so they agree).
            if (!Patches.HostFilterSync.Resolve(out string? syncError))
                Logger.Error($"Co-op filter sync disabled: {syncError}. Co-op runs will be unfiltered.");

            ReportGuardViolations();

            var harmony = new Harmony(ModId);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Running = true;

            // For players without SSMM: the "Rooms" tab in the game's own Settings screen. Never
            // throws into the loader; if injection fails the mod still works via filter.json.
            Ui.SettingsTabInjector.Install();
            Logger.Info($"{ModId} {Version} initialised (verified against game {VerifiedAgainstGameVersion}). " +
                        $"Config: {FilterConfig.ConfigPath}");
        }
        catch (Exception ex)
        {
            Logger.Error($"{ModId} failed to initialise: {ex}");
        }
    }

    /// <summary>
    /// Warn about configs that would empty a category. The patch also guards at prune time, but
    /// saying so at launch is far more useful than a surprise mid-run log line.
    /// </summary>
    private static void ReportGuardViolations()
    {
        var violations = PoolGuard.Validate(FilterConfig.IsDisabled);
        foreach (var v in violations)
            Logger.Warn($"Filter would empty a pool: {v} One item will be force-kept to avoid a crash.");
    }
}
