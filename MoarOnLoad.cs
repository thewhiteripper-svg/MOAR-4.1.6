using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace DewardianDev.MOAR;

/// <summary>
/// Entry point, replacing the old TS lifecycle split:
/// preSptLoad (routes) is handled by DI discovery of MoarRouter,
/// postDBLoad (setupSpawns) and postSptLoad (buildWaves) both run here,
/// after the database has been imported.
/// PostLoad+1 snapshots location bases after core's own PostLoad callbacks.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 1)]
public class MoarOnLoad(MoarService moar, ISptLogger<MoarOnLoad> logger) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        moar.LoadConfigFiles();

        if (!moar.Enabled)
        {
            logger.Info("[MOAR] enableBotSpawning is false in config.json - MOAR is disabled.");
            return Task.CompletedTask;
        }

        moar.CheckPresetLogic();
        logger.Info("\n[MOAR]: Starting up, may the bots ever be in your favour!");

        try
        {
            moar.SetupSpawns();
            moar.BuildWaves();
        }
        catch (Exception ex)
        {
            logger.Error($"[MOAR] Failed to initialise spawn waves: {ex.Message}", ex);
        }

        return Task.CompletedTask;
    }
}
