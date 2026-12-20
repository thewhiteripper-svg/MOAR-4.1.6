using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using DewardianDev.MOAR.Config;
using DewardianDev.MOAR.Spawning;

namespace DewardianDev.MOAR;

/// <summary>
/// Ports of buildPmcs.ts, buildScavMarksmanWaves.ts, buildZombieWaves.ts and
/// marksmanChanges.ts. Note: the old JS read the *last* map's random player
/// spawn (globalValues.playerSpawn overwritten per map) for every map's
/// distance sorting; here each map correctly uses its own chosen spawn.
/// </summary>
public partial class MoarService
{
    void BuildPmcs(MoarConfig config, List<LocationBase> bases)
    {
        for (var index = 0; index < bases.Count; index++)
        {
            var map = Constants.ConfigLocations[index];
            var bossBase = bases[index];
            var mapConfig = MapConfig.TryGetValue(map, out var mc) ? mc : new MoarMapConfig();

            // Labyrinth keeps its vanilla hostility table: it already lists
            // pmcBEAR/pmcUSEC against its bosses, and its curated arena
            // behaviour must not be overwritten (see BuildBossWaves guards).
            if (map != "labyrinth")
            {
                bossBase.BotLocationModifier.AdditionalHostilitySettings =
                    Constants.DefaultHostility();
            }

            var playerSpawn = PlayerSpawnByMap[index];
            var (x, y, z) = playerSpawn?.Position.HasValue == true
                ? (
                    playerSpawn.Position.Value.X,
                    playerSpawn.Position.Value.Y,
                    playerSpawn.Position.Value.Z
                )
                : (0f, 0f, 0f);

            var pmcZones = SpawnZoneUtils.GetSortedIndexedSpawnList(
                    IndexedMapSpawns[index].Where(s => s.Type == "pmc"),
                    x,
                    y,
                    z,
                    0.05,
                    config.Debug,
                    m => logger.Info(m)
                )
                .Select(s => s.Point.BotZoneName ?? "")
                .ToList();

            WaveBuilders.LooselyShuffle(pmcZones, 3);

            if (map == "laboratory")
            {
                pmcZones = Enumerable.Repeat(pmcZones, 10).SelectMany(z => z).ToList();
            }

            if (config.RandomSpawns)
            {
                WaveBuilders.Shuffle(pmcZones);
            }

            var escapeTimeLimit = bossBase.EscapeTimeLimit ?? 0;
            var escapeTimeLimitRatio = WaveBuilders.RoundJs(
                escapeTimeLimit / Constants.DefaultEscapeTimes[map]
            );

            var totalWaves = WaveBuilders.RoundJs(
                mapConfig.PmcWaveCount * config.PmcWaveQuantity * escapeTimeLimitRatio
            );

            var pmcHotZones = mapConfig.PmcHotZones ?? [];
            if (pmcHotZones.Count > 0 && totalWaves > 0)
            {
                totalWaves += pmcHotZones.Count;
            }

            while (totalWaves - pmcZones.Count > 0)
            {
                logger.Info(
                    $"{map} ran out of appropriate zones for pmcs, duplicating zones"
                );
                pmcZones = [.. pmcZones, .. pmcZones];
                if (pmcZones.Count == 0)
                {
                    pmcZones = [""];
                }
            }

            if (config.Debug)
            {
                logger.Info($"{map} PMC count {totalWaves} \n");
                if (escapeTimeLimitRatio != 1)
                {
                    logger.Info(
                        $"{map} PMC wave count changed due to escapeTimeLimit adjustment"
                    );
                }
            }

            var timeLimit = escapeTimeLimit * 60;
            var half = WaveBuilders.RoundJs(
                totalWaves % 2 == 0 ? totalWaves / 2.0 : (totalWaves + 1) / 2.0
            );

            var usecSpawns = pmcZones.Where((_, i) => i % 2 == 0).ToList();
            var bearSpawns = pmcZones.Where((_, i) => i % 2 != 0).ToList();

            var pmcUsec = WaveBuilders.BuildBotWaves(
                half,
                config.StartingPmcs ? WaveBuilders.RoundJs(0.2 * timeLimit) : timeLimit,
                config.PmcMaxGroupSize - 1,
                config.PmcGroupChance,
                usecSpawns,
                config.PmcDifficulty,
                "pmcUSEC",
                false,
                config.PmcWaveDistribution,
                mapConfig.InitialSpawnDelay + WaveBuilders.RoundJs(10 * Random.Shared.NextDouble())
            );

            var pmcBear = WaveBuilders.BuildBotWaves(
                half,
                config.StartingPmcs ? WaveBuilders.RoundJs(0.1 * timeLimit) : timeLimit,
                config.PmcMaxGroupSize - 1,
                config.PmcGroupChance,
                bearSpawns,
                config.PmcDifficulty,
                "pmcBEAR",
                false,
                config.PmcWaveDistribution,
                mapConfig.InitialSpawnDelay + WaveBuilders.RoundJs(10 * Random.Shared.NextDouble())
            );

            var pmcs = new List<BossLocationSpawn>();
            pmcs.AddRange(pmcUsec);
            pmcs.AddRange(pmcBear);

            if (pmcs.Count > 0)
            {
                foreach (var hotzone in pmcHotZones)
                {
                    var hotIndex = (int)Math.Floor(pmcs.Count * Random.Shared.NextDouble());
                    pmcs[hotIndex].BossZone = hotzone;
                }
            }

            bossBase.BossLocationSpawn =
            [
                .. pmcs,
                .. bossBase.BossLocationSpawn,
            ];
        }
    }

    void BuildScavMarksmanWaves(MoarConfig config, List<LocationBase> bases)
    {
        for (var index = 0; index < bases.Count; index++)
        {
            var map = Constants.ConfigLocations[index];

            // Labyrinth has no scav/sniper buckets in vanilla (only boss and
            // player points) and its bot caps/waves are curated for the boss
            // arena (BotMax 30, MaxBotPerZone 4). Leave it fully vanilla;
            // MOAR only adds PMC waves there (BuildPmcs above).
            if (map == "labyrinth")
            {
                continue;
            }

            var bossBase = bases[index];
            var mapConfig = MapConfig.TryGetValue(map, out var mc) ? mc : new MoarMapConfig();

            bossBase.Waves = [];
            bossBase.NewSpawn = false;
            bossBase.OcculsionCullingEnabled = true;
            bossBase.OfflineNewSpawn = false;
            bossBase.OfflineOldSpawn = true;
            bossBase.OldSpawn = true;
            bossBase.BotSpawnCountStep = 0;

            if (bossBase.NonWaveGroupScenario != null)
            {
                bossBase.NonWaveGroupScenario.IsEnabled = false;
            }

            bossBase.BotStartPlayer = 0;

            var escapeTimeLimit = bossBase.EscapeTimeLimit ?? 0;
            if ((bossBase.BotStop ?? 0) < escapeTimeLimit * 60)
            {
                bossBase.BotStop = (int)(escapeTimeLimit * 60);
            }

            if (mapConfig.EscapeTimeLimit.HasValue)
            {
                bossBase.EscapeTimeLimit = mapConfig.EscapeTimeLimit;
                bossBase.ExitAccessTime = (int)mapConfig.EscapeTimeLimit.Value + 1;
                escapeTimeLimit = mapConfig.EscapeTimeLimit.Value;
            }

            var capToSet = mapConfig.MaxBotCapOverride ?? (int?)config.MaxBotCap;
            if (capToSet.HasValue)
            {
                bossBase.BotMax = capToSet.Value;
                bossBase.BotMaxPvE = capToSet.Value;
                bossBase.BotMaxPlayer = capToSet.Value;
                botConfig.MaxBotCap[Constants.OriginalMapList[index]] = capToSet.Value;
            }

            var botPerZone = mapConfig.MaxBotPerZoneOverride ?? (int?)config.MaxBotPerZone;
            if (botPerZone.HasValue)
            {
                bossBase.MaxBotPerZone = botPerZone.Value;
            }

            var playerSpawn = PlayerSpawnByMap[index];
            var (x, y, z) = playerSpawn?.Position.HasValue == true
                ? (
                    playerSpawn.Position.Value.X,
                    playerSpawn.Position.Value.Y,
                    playerSpawn.Position.Value.Z
                )
                : (0f, 0f, 0f);

            var sniperSpawns = SpawnZoneUtils.GetSortedIndexedSpawnList(
                IndexedMapSpawns[index].Where(s => s.Type == "sniper"),
                x,
                y,
                z,
                debug: config.Debug,
                log: m => logger.Info(m)
            );

            var sniperLocations = sniperSpawns.Select(s => s.Point.BotZoneName ?? "").ToList();
            const int sniperDelay = 25;

            var sniperIds = sniperSpawns
                .Select(s => s.Point.Id)
                .Where(id => id != null)
                .ToHashSet()!;
            if (bossBase.SpawnPointParams != null)
            {
                foreach (var point in bossBase.SpawnPointParams)
                {
                    if (point.Id != null && sniperIds.Contains(point.Id))
                    {
                        point.DelayToCanSpawnSec = 20;
                    }
                }
            }

            if (sniperLocations.Count > 0)
            {
                bossBase.MinMaxBots =
                [
                    new MinMaxBot
                    {
                        WildSpawnType = "marksman",
                        Max = sniperLocations.Count * 5,
                        Min = sniperLocations.Count,
                    },
                ];
            }

            var scavZones = SpawnZoneUtils.GetSortedIndexedSpawnList(
                    IndexedMapSpawns[index].Where(s => s.Type == "scav"),
                    x,
                    y,
                    z,
                    0.05,
                    config.Debug,
                    m => logger.Info(m)
                )
                .Select(s => s.Point.BotZoneName ?? "")
                .ToList();

            WaveBuilders.LooselyShuffle(scavZones, 3);

            var escapeTimeLimitRatio = WaveBuilders.RoundJs(
                escapeTimeLimit / Constants.DefaultEscapeTimes[map]
            );

            var scavTotalWaveCount = WaveBuilders.RoundJs(
                mapConfig.ScavWaveCount * config.ScavWaveQuantity * escapeTimeLimitRatio
            );

            var scavHotZones = mapConfig.ScavHotZones ?? [];
            if (scavHotZones.Count > 0 && scavTotalWaveCount > 0)
            {
                scavTotalWaveCount += scavHotZones.Count;
            }

            while (scavTotalWaveCount - scavZones.Count > 0)
            {
                logger.Info(
                    $"{map} ran out of appropriate zones for scavs, duplicating zones"
                );
                scavZones = [.. scavZones, .. scavZones];
                if (scavZones.Count == 0)
                {
                    scavZones = [""];
                }
            }

            if (config.Debug && escapeTimeLimitRatio != 1)
            {
                logger.Info(
                    $"{map} Scav wave count changed due to escapeTimeLimit adjustment"
                );
            }

            var timeLimit = escapeTimeLimit * 60;
            var sniperQuantity = mapConfig.SniperQuantity ?? 1;

            var snipers = WaveBuilders.BuildBotWaves(
                Math.Min(sniperQuantity, sniperLocations.Count),
                timeLimit,
                config.SniperMaxGroupSize,
                config.SniperGroupChance,
                sniperLocations,
                0.8,
                "marksman",
                true,
                0.3,
                sniperDelay
            );

            if (config.RandomSpawns)
            {
                WaveBuilders.Shuffle(scavZones);
            }

            var scavWaves = WaveBuilders.BuildBotWaves(
                scavTotalWaveCount,
                timeLimit,
                config.ScavMaxGroupSize,
                config.ScavGroupChance,
                scavZones,
                config.ScavDifficulty,
                "assault",
                false,
                config.ScavWaveDistribution,
                mapConfig.InitialSpawnDelay + WaveBuilders.RoundJs(10 * Random.Shared.NextDouble())
            );

            if (scavWaves.Count > 0)
            {
                foreach (var hotzone in scavHotZones)
                {
                    var hotIndex = (int)Math.Floor(scavWaves.Count * Random.Shared.NextDouble());
                    scavWaves[hotIndex].BossZone = hotzone;
                }
            }

            bossBase.BossLocationSpawn =
            [
                .. snipers,
                .. scavWaves,
                .. bossBase.BossLocationSpawn,
            ];
        }
    }

    void BuildZombieWaves(MoarConfig config, List<LocationBase> bases)
    {
        var zombieBodyParts = WaveBuilders.GetHealthBodyPartsByPercentage(config.ZombieHealth);

        foreach (var type in Constants.ZombieTypes)
        {
            var botType = GetBotType(type);
            if (botType?.BotHealth?.BodyParts == null)
            {
                continue;
            }

            botType.BotHealth.BodyParts = botType.BotHealth.BodyParts
                .Select(_ => cloner.Clone(zombieBodyParts)!)
                .ToList();
        }

        for (var indx = 0; indx < bases.Count; indx++)
        {
            var bossBase = bases[indx];
            var map = Constants.ConfigLocations[indx];
            var zombieWaveCount =
                MapConfig.TryGetValue(map, out var mc) ? mc.ZombieWaveCount : null;

            // Old JS returned from the whole function when a map had no zombie waves.
            if (zombieWaveCount == null || zombieWaveCount == 0)
            {
                return;
            }

            var escapeTimeLimit = bossBase.EscapeTimeLimit ?? 0;
            var escapeTimeLimitRatio = WaveBuilders.RoundJs(
                escapeTimeLimit / Constants.DefaultEscapeTimes[map]
            );

            var zombieTotalWaveCount = WaveBuilders.RoundJs(
                zombieWaveCount.Value * config.ZombieWaveQuantity * escapeTimeLimitRatio
            );

            if (config.Debug && escapeTimeLimitRatio != 1)
            {
                logger.Info(
                    $"{map} Zombie wave count changed due to escapeTimeLimit adjustment"
                );
            }

            var zombieWaves = WaveBuilders.BuildZombie(
                zombieTotalWaveCount,
                escapeTimeLimit * 60,
                config.ZombieWaveDistribution,
                9999
            );

            if (config.Debug)
            {
                logger.Info($"{map} generated {zombieWaves.Count} Zombies");
            }

            bossBase.BossLocationSpawn.AddRange(zombieWaves);
        }
    }

    void MarksmanChanges()
    {
        var marksman = GetBotType("marksman");
        if (marksman?.BotDifficulty == null)
        {
            return;
        }

        foreach (var difficulty in marksman.BotDifficulty.Values)
        {
            if (difficulty.Core != null)
            {
                difficulty.Core.VisibleAngle = 300;
                difficulty.Core.VisibleDistance = 245;
                difficulty.Core.ScatteringPerMeter = 0.1f;
                difficulty.Core.HearingSense = 2.85f;
            }

            if (difficulty.Mind != null)
            {
                difficulty.Mind.BulletFeelDist = 360;
                difficulty.Mind.ChanceFuckYouOnContact100 = 10;
            }

            if (difficulty.Hearing != null)
            {
                difficulty.Hearing.ChanceToHearSimpleSound01 = 0.7f;
                difficulty.Hearing.DispersionCoef = 3.6f;
                difficulty.Hearing.CloseDist = 10;
                difficulty.Hearing.FarDist = 30;
            }
        }
    }
}
