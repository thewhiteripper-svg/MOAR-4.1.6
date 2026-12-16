using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Utils.Json;
using DewardianDev.MOAR.Config;

namespace DewardianDev.MOAR.Spawning;

/// <summary>
/// Port of the old Spawning/utils.ts wave builders (the unused waveBuilder /
/// saveToFile helpers were dropped).
/// </summary>
public static class WaveBuilders
{
    /// <summary>JS Math.round() semantics (half away from zero), unlike C# banker's rounding.</summary>
    public static int RoundJs(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    public static string GetDifficulty(double diff)
    {
        var randomNumb = Random.Shared.NextDouble() + diff;
        return randomNumb switch
        {
            < 0.55 => "easy",
            < 1.4 => "normal",
            < 1.85 => "hard",
            _ => "impossible",
        };
    }

    public static string GetRandomDifficulty(double num = 1.5) =>
        GetDifficulty(RoundJs(Random.Shared.NextDouble() * num * 10) / 10.0);

    public static T GetRandomInArray<T>(IReadOnlyList<T> arr) => arr[Random.Shared.Next(arr.Count)];

    public static List<T> Shuffle<T>(List<T> array)
    {
        for (var i = array.Count - 1; i > 0; i--)
        {
            var j = Random.Shared.Next(i + 1);
            (array[i], array[j]) = (array[j], array[i]);
        }

        return array;
    }

    public static List<T> LooselyShuffle<T>(List<T> arr, int shuffleStep = 3)
    {
        var n = arr.Count;
        var halfN = n / 2;
        for (var i = shuffleStep - 1; i < halfN; i += shuffleStep)
        {
            var randomIndex = halfN + Random.Shared.Next(n - halfN);
            (arr[i], arr[randomIndex]) = (arr[randomIndex], arr[i]);
        }

        return arr;
    }

    public static string GetBotSide(string spawnType) => spawnType switch
    {
        "pmcBEAR" => "Bear",
        "pmcUSEC" => "Usec",
        _ => "Savage",
    };

    public static BossLocationSpawn BuildBossBasedWave(
        double bossChance,
        string bossEscortAmount,
        string bossEscortType,
        string bossName,
        string bossZone,
        double? raidTime = null
    ) =>
        new()
        {
            BossChance = bossChance,
            BossDifficulty = "normal",
            BossEscortAmount = bossEscortAmount,
            BossEscortDifficulty = "normal",
            BossEscortType = bossEscortType,
            BossName = bossName,
            IsBossPlayer = false,
            BossZone = bossZone,
            Delay = 0,
            ForceSpawn = false,
            IgnoreMaxBots = true,
            IsRandomTimeSpawn = false,
            Time = raidTime.HasValue ? RoundJs(Random.Shared.NextDouble() * (raidTime.Value * 5)) : -1,
            Supports = null!,
            TriggerId = "",
            TriggerName = "",
            SpawnMode = ["regular", "pve"],
        };

    public static string GetRandomZombieType() =>
        Constants.ZombieTypesCaps[Random.Shared.Next(Constants.ZombieTypesCaps.Length)];

    /// <summary>
    /// Builds a spread of single-bot (plus optional escorts) BossLocationSpawn waves
    /// across a raid. Port of buildBotWaves in utils.ts.
    /// </summary>
    public static List<BossLocationSpawn> BuildBotWaves(
        int botTotal,
        double escapeTimeLimit,
        double maxGroup,
        double groupChance,
        IReadOnlyList<string> bossZones,
        double difficulty,
        string botType,
        bool forceSpawn,
        double botDistribution,
        double spawnDelay = 0
    )
    {
        if (botTotal == 0)
        {
            return [];
        }

        var pushToEnd = botDistribution > 1;
        var pullFromEnd = botDistribution < 1;
        var botToZoneTotal = (double)bossZones.Count / botTotal;
        var isMarksman = botType == "marksman";
        var isPmc = botType is "pmcUSEC" or "pmcBEAR";

        var startTime = pushToEnd ? RoundJs((botDistribution - 1) * escapeTimeLimit) : spawnDelay;

        var adjustedEscapeTimeLimit = pullFromEnd
            ? RoundJs(escapeTimeLimit * botDistribution)
            : RoundJs(escapeTimeLimit - startTime);

        var averageTime = RoundJs((double)adjustedEscapeTimeLimit / botTotal);

        var waves = new List<BossLocationSpawn>();
        var maxSlotsReached = botTotal;
        if (maxGroup < 1)
        {
            maxGroup = 1;
        }

        while (true)
        {
            var allowGroup = groupChance > Random.Shared.NextDouble();
            var bossEscortAmount = allowGroup ? RoundJs(maxGroup * Random.Shared.NextDouble()) : 0;

            if (bossEscortAmount < 0 || (bossEscortAmount > 0 && bossEscortAmount + 1 > maxSlotsReached))
            {
                bossEscortAmount = 0;
            }

            var totalCountThisWave = isMarksman ? 1 : bossEscortAmount + 1;
            var totalCountThusFar = botTotal - maxSlotsReached;

            var bossDifficult = GetDifficulty(difficulty);
            var zoneIndex = (int)Math.Floor(totalCountThusFar * botToZoneTotal);
            waves.Add(
                new BossLocationSpawn
                {
                    BossChance = 100,
                    BossDifficulty = bossDifficult,
                    BossEscortAmount = bossEscortAmount.ToString(),
                    BossEscortDifficulty = bossDifficult,
                    BossEscortType = botType,
                    BossName = botType,
                    IsBossPlayer = false,
                    BossZone = zoneIndex >= 0 && zoneIndex < bossZones.Count ? bossZones[zoneIndex] : "",
                    ForceSpawn = forceSpawn,
                    IgnoreMaxBots = forceSpawn,
                    IsRandomTimeSpawn = false,
                    Time = startTime,
                    Supports = null!,
                    TriggerId = "",
                    TriggerName = "",
                    SpawnMode = isPmc ? ["pve"] : ["regular", "pve"],
                }
            );

            startTime += RoundJs(totalCountThisWave * averageTime);
            maxSlotsReached -= 1 + (isMarksman ? 0 : bossEscortAmount);
            if (maxSlotsReached <= 0)
            {
                break;
            }
        }

        return waves;
    }

    public static List<BossLocationSpawn> BuildZombie(
        int botTotal,
        double escapeTimeLimit,
        double botDistribution,
        double bossChance = 100
    )
    {
        if (botTotal == 0)
        {
            return [];
        }

        var pushToEnd = botDistribution > 1;
        var pullFromEnd = botDistribution < 1;

        var startTime = pushToEnd ? RoundJs((botDistribution - 1) * escapeTimeLimit) : 0;

        var adjustedEscapeTimeLimit = pullFromEnd
            ? RoundJs(escapeTimeLimit * botDistribution)
            : RoundJs(escapeTimeLimit - startTime);

        var averageTime = RoundJs((double)adjustedEscapeTimeLimit / botTotal);

        var waves = new List<BossLocationSpawn>();
        var maxSlotsReached = botTotal;

        while (true)
        {
            var allowGroup = 0.2 > Random.Shared.NextDouble();
            var bossEscortAmount = allowGroup ? RoundJs(4 * Random.Shared.NextDouble()) : 0;
            if (bossEscortAmount < 0)
            {
                bossEscortAmount = 0;
            }

            var totalCountThisWave = bossEscortAmount + 1;
            var main = GetRandomZombieType();

            waves.Add(
                new BossLocationSpawn
                {
                    BossChance = bossChance,
                    BossDifficulty = "normal",
                    BossEscortAmount = "0",
                    BossEscortDifficulty = "normal",
                    BossEscortType = main,
                    BossName = main,
                    IsBossPlayer = false,
                    BossZone = "",
                    Delay = 0,
                    IgnoreMaxBots = false,
                    IsRandomTimeSpawn = false,
                    Time = startTime,
                    Supports = Enumerable.Range(0, bossEscortAmount)
                        .Select(_ => new BossSupport
                        {
                            BossEscortType = GetRandomZombieType(),
                            BossEscortDifficulty = new ListOrT<string>(["normal"], null),
                            BossEscortAmount = "1",
                        })
                        .ToList(),
                    TriggerId = "",
                    TriggerName = "",
                    SpawnMode = ["regular", "pve"],
                }
            );

            startTime += RoundJs(totalCountThisWave * averageTime);
            maxSlotsReached -= 1 + bossEscortAmount;
            if (maxSlotsReached <= 0)
            {
                break;
            }
        }

        return waves;
    }

    public static BodyPart GetHealthBodyPartsByPercentage(double num)
    {
        static MinMax<double> Part(double pct, double n) =>
            new() { Min = RoundJs(pct * n), Max = RoundJs(pct * n) };

        return new BodyPart
        {
            Head = Part(35, num),
            Chest = Part(100, num),
            Stomach = Part(100, num),
            LeftArm = Part(70, num),
            RightArm = Part(70, num),
            LeftLeg = Part(80, num),
            RightLeg = Part(80, num),
        };
    }

    /// <summary>
    /// Clamps absurd EscapeTimeLimits and applies per-map overrides.
    /// Port of setEscapeTimeOverrides in utils.ts.
    /// </summary>
    public static void SetEscapeTimeOverrides(
        IReadOnlyList<LocationBase> locationBases,
        IReadOnlyDictionary<string, MoarMapConfig> mapConfig,
        Action<string> warn,
        Action<string> log,
        MoarConfig config
    )
    {
        for (var index = 0; index < locationBases.Count; index++)
        {
            var map = Constants.ConfigLocations[index];
            var escapeLimit = locationBases[index].EscapeTimeLimit ?? 0;
            var defaultLimit = Constants.DefaultEscapeTimes[map];
            var over = mapConfig.TryGetValue(map, out var mc) ? mc.EscapeTimeLimitOverride : null;

            const double hardcodedEscapeLimitMax = 5;
            if (over == null && escapeLimit / defaultLimit > hardcodedEscapeLimitMax)
            {
                var maxLimit = defaultLimit * hardcodedEscapeLimitMax;
                warn(
                    $"[MOAR] EscapeTimeLimit set too high on {map}\n"
                        + $"EscapeTimeLimit changed from {escapeLimit} => {maxLimit}\n"
                );
                locationBases[index].EscapeTimeLimit = maxLimit;
                escapeLimit = maxLimit;
            }

            if (over.HasValue && escapeLimit != over.Value)
            {
                log(
                    $"[Moar] Set {map}'s Escape time limit to {over.Value} from {escapeLimit}\n"
                );
                locationBases[index].EscapeTimeLimit = over.Value;
                locationBases[index].EscapeTimeLimitCoop = (int)over.Value;
                locationBases[index].EscapeTimeLimitPVE = (int)over.Value;
                escapeLimit = over.Value;
            }

            if (config.StartingPmcs && escapeLimit / defaultLimit > 2)
            {
                warn(
                    $"[MOAR] Average EscapeTimeLimit is too high (greater than 2x) to enable starting PMCS\n"
                        + "Starting PMCS has been turned off to prevent performance issues.\n"
                );
                config.StartingPmcs = false;
            }
        }
    }

    /// <summary>
    /// Re-spaces non-boss wave times evenly across the raid.
    /// Port of enforceSmoothing in utils.ts.
    /// </summary>
    public static void EnforceSmoothing(
        IReadOnlyList<LocationBase> locationBases,
        IReadOnlyDictionary<string, MoarMapConfig> mapConfig
    )
    {
        var notBossesSet = new HashSet<string>
        {
            "infectedLaborant",
            "infectedAssault",
            "infectedCivil",
            "assault",
            "marksman",
            "pmcBEAR",
            "pmcUSEC",
        };

        for (var index = 0; index < locationBases.Count; index++)
        {
            var bossBase = locationBases[index];
            var bosses = new List<BossLocationSpawn>();
            var notBosses = new List<BossLocationSpawn>();

            foreach (var wave in bossBase.BossLocationSpawn)
            {
                if (wave.BossName != null && notBossesSet.Contains(wave.BossName))
                {
                    notBosses.Add(wave);
                }
                else
                {
                    bosses.Add(wave);
                }
            }

            if (notBosses.Count == 0)
            {
                continue;
            }

            var first = double.PositiveInfinity;
            var last = double.NegativeInfinity;
            foreach (var notBoss in notBosses)
            {
                var t = notBoss.Time ?? 0;
                first = Math.Min(t, first);
                last = Math.Max(t, last);
            }

            if (first < 15)
            {
                first = 15;
            }

            notBosses.Sort((a, b) => (a.Time ?? 0).CompareTo(b.Time ?? 0));

            var smoothingDistribution = mapConfig.TryGetValue(Constants.ConfigLocations[index], out var mc)
                ? mc.SmoothingDistribution
                : 0.9;

            var increment = RoundJs((last - first) / notBosses.Count) * 2 * smoothingDistribution;

            var start = first;
            for (var i = 0; i < notBosses.Count; i++)
            {
                var ratio = (double)(i + 1) / notBosses.Count;
                notBosses[i].Time = start;
                var inc = RoundJs(increment * ratio);
                if (inc < 10)
                {
                    inc = 5;
                }

                start += inc;
            }

            bossBase.BossLocationSpawn = [.. bosses, .. notBosses];
        }
    }
}

