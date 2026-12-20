using System.Text.Json;
using SPTarkov.Server.Core.Models.Eft.Common;
using DewardianDev.MOAR.Config;
using DewardianDev.MOAR.Spawning;

namespace DewardianDev.MOAR;

/// <summary>Port of buildBossWaves.ts.</summary>
public partial class MoarService
{
    static readonly HashSet<string> BossesToSkipCull = ["sectantPriest", "pmcBot"];

    static double BossChanceOf(BossLocationSpawn boss) => boss.BossChance ?? 0;

    static void ApplyBossPerformance(BossLocationSpawn boss, LocationBase owner)
    {
        switch (boss.BossName)
        {
            case "bossZryachiy":
                boss.BossChance = 50;
                boss.BossEscortAmount = "0";
                break;
            case "exUsec":
                boss.BossEscortAmount = "1";
                boss.BossChance = 40;
                break;
            case "bossBully":
                boss.BossEscortAmount = "2,3";
                break;
            case "bossBoar":
                boss.BossEscortAmount = "1,2,2,2";
                break;
            case "bossBoarSniper":
                boss.BossEscortAmount = "1";
                break;
            case "bossKojaniy":
                boss.BossEscortAmount = "1,2,2";
                break;
            case "bossPartisan":
                boss.TriggerId = "";
                boss.TriggerName = "";
                boss.IsRandomTimeSpawn = false;
                // Old JS: Math.floor(Math.random() * 50 * max) with max = EscapeTimeLimit (minutes).
                boss.Time = Math.Floor(
                    Random.Shared.NextDouble() * 50 * (owner.EscapeTimeLimit ?? 0)
                );
                break;
        }
    }

    void BuildBossWaves(MoarConfig config, List<LocationBase> bases)
    {
        var bossList = Constants.MainBossNameList
            .Where(b => b != "bossKnight")
            .ToList();

        var allBosses = new Dictionary<string, BossLocationSpawn>();
        foreach (var b in bases)
        {
            foreach (var boss in b.BossLocationSpawn)
            {
                if (boss.BossName != null && !allBosses.ContainsKey(boss.BossName))
                {
                    allBosses[boss.BossName] = boss;
                }
            }
        }

        var bosses = new Dictionary<string, BossLocationSpawn>();

        for (var indx = 0; indx < bases.Count; indx++)
        {
            var locationBase = bases[indx];

            if (config.DisableBosses && locationBase.BossLocationSpawn != null)
            {
                locationBase.BossLocationSpawn = [];
                continue;
            }

            // Labyrinth is a curated boss arena whose vanilla boss table
            // already works (bossTagillaAgro/bossKillaAgro/helpers with
            // trigger-based helper waves). MOAR's chance rolls, performance
            // tweaks and pool filtering must not touch it; only PMC waves
            // are added there (BuildPmcs).
            if (Constants.ConfigLocations[indx] == "labyrinth")
            {
                continue;
            }

            locationBase.BossLocationSpawn = (locationBase.BossLocationSpawn ?? [])
                .Where(boss => boss.BossName == null || !Constants.BossesToRemoveFromPool.Contains(boss.BossName))
                .ToList();

            if (Advanced.EnableBossPerformanceImprovements)
            {
                foreach (var boss in locationBase.BossLocationSpawn)
                {
                    if (BossChanceOf(boss) < 1)
                    {
                        continue;
                    }

                    ApplyBossPerformance(boss, locationBase);
                }
            }

            var configMapName = Constants.ConfigLocations[indx];
            var defaultBossSettings =
                MapConfig.TryGetValue(configMapName, out var mc) ? mc.DefaultBossSettings : null;

            if (defaultBossSettings != null && defaultBossSettings.Count > 0)
            {
                foreach (var (bossName, settings) in defaultBossSettings)
                {
                    if (settings.BossChance == null)
                    {
                        continue;
                    }

                    foreach (var boss in locationBase.BossLocationSpawn)
                    {
                        if (boss.BossName == bossName)
                        {
                            boss.BossChance = settings.BossChance;
                        }
                    }
                }
            }

            if (config.RandomRaiderGroup)
            {
                locationBase.BossLocationSpawn.Add(
                    WaveBuilders.BuildBossBasedWave(
                        config.RandomRaiderGroupChance,
                        "1,2,2,2,3",
                        "pmcBot",
                        "pmcBot",
                        "",
                        locationBase.EscapeTimeLimit
                    )
                );
            }

            if (config.RandomRogueGroup)
            {
                locationBase.BossLocationSpawn.Add(
                    WaveBuilders.BuildBossBasedWave(
                        config.RandomRogueGroupChance,
                        "1,2,2,2,3",
                        "exUsec",
                        "exUsec",
                        "",
                        locationBase.EscapeTimeLimit
                    )
                );
            }

            foreach (var boss in locationBase.BossLocationSpawn)
            {
                if (boss.BossName == null || !Constants.MainBossNameList.Contains(boss.BossName))
                {
                    continue;
                }

                if (
                    !bosses.TryGetValue(boss.BossName, out var existing)
                    || BossChanceOf(existing) < BossChanceOf(boss)
                )
                {
                    bosses[boss.BossName] = cloner.Clone(boss)!;
                }
            }
        }

        if (config.DisableBosses)
        {
            return;
        }

        // Boss invasion across maps.
        if (config.BossInvasion)
        {
            if (config.BossInvasionSpawnChance != 0)
            {
                foreach (var bossName in bossList)
                {
                    if (bosses.TryGetValue(bossName, out var invader))
                    {
                        invader.BossChance = config.BossInvasionSpawnChance;
                    }
                }
            }

            for (var key = 0; key < bases.Count; key++)
            {
                // No boss invasions into the labyrinth arena (see above).
                if (Constants.ConfigLocations[key] == "labyrinth")
                {
                    continue;
                }

                var duplicateBosses = bases[key]
                    .BossLocationSpawn.Where(b => b.BossName != null && bossList.Contains(b.BossName))
                    .Select(b => b.BossName!)
                    .ToList();
                duplicateBosses.Add("bossKnight");

                var bossesToAdd = WaveBuilders.Shuffle(bosses.Values.ToList())
                    .Where(b => b.BossName == null || !duplicateBosses.Contains(b.BossName))
                    .Select(
                        (boss, j) =>
                        {
                            var clone = cloner.Clone(boss)!;
                            clone.BossZone = "";
                            clone.BossEscortAmount =
                                clone.BossEscortAmount == "0" ? clone.BossEscortAmount : "1";
                            if (config.GradualBossInvasion)
                            {
                                clone.Time = j * 20 + 1;
                            }

                            return clone;
                        }
                    )
                    .ToList();

                bases[key].BossLocationSpawn.AddRange(bossesToAdd);
            }
        }

        var hasChangedBossSpawns = false;

        for (var index = 0; index < bases.Count; index++)
        {
            var mapName = Constants.ConfigLocations[index];

            // Labyrinth boss chances stay vanilla (see first loop above).
            if (mapName == "labyrinth")
            {
                continue;
            }

            var bossBase = bases[index];
            var mapBossConfig = BossConfig.TryGetValue(mapName, out var mbc)
                ? new Dictionary<string, JsonElement>(mbc)
                : new Dictionary<string, JsonElement>();

            var adjusted = new HashSet<string>();
            foreach (var boss in bossBase.BossLocationSpawn)
            {
                if (boss.BossName == null)
                {
                    continue;
                }

                if (
                    mapBossConfig.TryGetValue(boss.BossName, out var configured)
                    && configured.ValueKind == JsonValueKind.Number
                )
                {
                    var newChance = configured.GetDouble();
                    if (BossChanceOf(boss) != newChance)
                    {
                        if (!hasChangedBossSpawns)
                        {
                            logger.Info(
                                "\n[MOAR]: --- Adjusting default boss spawn rates from bossConfig.json --- "
                            );
                            hasChangedBossSpawns = true;
                        }

                        logger.Info(
                            $"[MOAR]: {mapName} {boss.BossName}: {BossChanceOf(boss)} => {newChance}"
                        );
                        boss.BossChance = newChance;
                    }

                    adjusted.Add(boss.BossName);
                }
            }

            var bossesToAdd = mapBossConfig
                .Keys.Where(name =>
                    !adjusted.Contains(name)
                    && mapBossConfig[name].ValueKind == JsonValueKind.Number
                    && allBosses.ContainsKey(name)
                )
                .Select(name =>
                {
                    var clone = cloner.Clone(allBosses[name])!;
                    clone.BossChance = mapBossConfig[name].GetDouble();
                    return clone;
                })
                .ToList();

            if (config.BossOpenZones || config.MainBossChanceBuff > 0)
            {
                foreach (var boss in bossBase.BossLocationSpawn)
                {
                    if (boss.BossName == null || !bossList.Contains(boss.BossName))
                    {
                        continue;
                    }

                    if (config.BossOpenZones)
                    {
                        boss.BossZone = "";
                    }

                    if (BossChanceOf(boss) > 0 && config.MainBossChanceBuff > 0)
                    {
                        boss.BossChance =
                            BossChanceOf(boss) + config.MainBossChanceBuff > 100
                                ? 100
                                : Math.Round(BossChanceOf(boss) + config.MainBossChanceBuff);
                    }
                }
            }

            bossBase.BossLocationSpawn.AddRange(bossesToAdd);
            if (bossesToAdd.Count > 0)
            {
                logger.Info(
                    $"[MOAR] Adding the following bosses to map {mapName}: "
                        + string.Join(",", bossesToAdd.Select(b => b.BossName))
                );
            }

            // Roll spawn chances: survivors become guaranteed, losers are culled below.
            foreach (var boss in bossBase.BossLocationSpawn)
            {
                var chance = BossChanceOf(boss);
                if (chance < 1)
                {
                    continue;
                }

                if (
                    string.IsNullOrEmpty(boss.TriggerId)
                    && !(boss.BossName != null && BossesToSkipCull.Contains(boss.BossName))
                    && chance < 100
                )
                {
                    if (chance / 100 < Random.Shared.NextDouble())
                    {
                        boss.BossChance = 0;
                        boss.ForceSpawn = false;
                        boss.IgnoreMaxBots = false;
                    }
                    else
                    {
                        boss.BossChance = 100;
                    }
                }
            }

            bossBase.BossLocationSpawn.RemoveAll(boss =>
                boss.BossChance.HasValue && boss.BossChance.Value < 1
            );
        }

        if (hasChangedBossSpawns)
        {
            logger.Info("[MOAR]: --- Adjusting default boss spawn rates complete --- \n");
        }
    }
}
