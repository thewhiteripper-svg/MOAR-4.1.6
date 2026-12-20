using SPTarkov.Server.Core.Models.Eft.Common;
using DewardianDev.MOAR.Config;
using DewardianDev.MOAR.Spawning;

namespace DewardianDev.MOAR;

/// <summary>Port of SpawnZoneChanges/setupSpawn.ts (run once at server load).</summary>
public partial class MoarService
{
    public void SetupSpawns()
    {
        lock (_lock)
        {
            SetupSpawnsLocked();
        }
    }

    void SetupSpawnsLocked()
    {
        var indexedMapSpawns = new List<List<IndexedSpawn>>();

        var locations = GetManagedLocations();

        for (var mapIndex = 0; mapIndex < Constants.OriginalMapList.Length; mapIndex++)
        {
            var map = Constants.OriginalMapList[mapIndex];
            var configMap = Constants.ConfigLocations[mapIndex];

            // GetManagedLocations() skips maps missing from the location table,
            // which would misalign the positional indexing below. Guard the
            // last-index case (labyrinth is appended last) so a missing map
            // logs an error instead of throwing and losing every map.
            if (mapIndex >= locations.Count)
            {
                logger.Error(
                    $"[MOAR] No location in table for {map} (index {mapIndex}); skipping remaining maps"
                );
                break;
            }

            var baseLocation = locations[mapIndex].Base;
            var mapConfig = MapConfig.TryGetValue(configMap, out var mc) ? mc : new MoarMapConfig();

            var allSpawnParams = (baseLocation.SpawnPointParams ?? []).ToList();

            // The map's declared spawn zones, captured before OpenZones is
            // overwritten below. Last-resort zone for maps whose vanilla
            // points carry no zone names at all (labyrinth: every point has
            // BotZoneName "" and OpenZones is its single scene zone).
            var fallbackZone =
                (baseLocation.OpenZones ?? "")
                    .Split(',')
                    .Select(z => z.Trim())
                    .FirstOrDefault(z => z.Length > 0) ?? "";

            var allZones = allSpawnParams
                .Where(p => !string.IsNullOrEmpty(p.BotZoneName))
                .Select(p => p.BotZoneName!)
                .Distinct()
                .ToList();
            baseLocation.OpenZones = string.Join(",", allZones);

            var bossSpawns = new List<SpawnPointParam>();
            var scavSpawns = new List<SpawnPointParam>();
            var sniperSpawns = new List<SpawnPointParam>();
            var pmcSpawns = new List<SpawnPointParam>();

            var isGZ = map.Contains("sandbox");

            // The old JS shuffled the points before bucketing (kept for parity).
            var shuffled = WaveBuilders.Shuffle(allSpawnParams.ToList());
            foreach (var point in shuffled)
            {
                var categories = point.Categories ?? [];
                var botZoneName = point.BotZoneName ?? "";

                if (
                    categories.Contains("Boss")
                    || Constants.BossZoneList.Contains(botZoneName)
                )
                {
                    bossSpawns.Add(point);
                }
                else if (
                    botZoneName.ToLowerInvariant().Contains("snipe")
                    || (map != "lighthouse" && (point.DelayToCanSpawnSec ?? 0) > 40)
                )
                {
                    sniperSpawns.Add(point);
                }
                else if (
                    !string.IsNullOrEmpty(point.Infiltration)
                    || categories.Contains("Coop")
                    // 0.16.9+ tags dedicated PMC-bot points with BotPmc; without
                    // this they would be re-tagged as scav spawns below.
                    || categories.Contains("BotPmc")
                )
                {
                    pmcSpawns.Add(point);
                }
                else
                {
                    scavSpawns.Add(point);
                }
            }

            // fix GZ
            if (isGZ)
            {
                for (var i = 0; i < sniperSpawns.Count; i++)
                {
                    sniperSpawns[i].BotZoneName =
                        i < 2
                            ? (Random.Shared.Next(2) == 1
                                ? "ZoneSandSnipeCenter"
                                : "ZoneSandSnipeCenter2")
                            : new[] { "ZoneSandSnipeCenter", "ZoneSandSnipeCenter2" }[i % 2];
                }
            }

            if (Advanced.ActivateSpawnCullingOnServerStart)
            {
                CustomScavSpawns[map] = SpawnZoneUtils.RemoveClosestSpawnsFromCustomBots(
                    CustomScavSpawns,
                    map,
                    mapConfig,
                    m => logger.Info(m)
                );
                CustomPmcSpawns[map] = SpawnZoneUtils.RemoveClosestSpawnsFromCustomBots(
                    CustomPmcSpawns,
                    map,
                    mapConfig,
                    m => logger.Info(m)
                );
                CustomPlayerSpawns[map] =
                    SpawnZoneUtils.RemoveClosestSpawnsFromCustomBots(
                        CustomPlayerSpawns,
                        map,
                        mapConfig,
                        m => logger.Info(m)
                    );
                CustomSniperSpawns[map] = SpawnZoneUtils.RemoveClosestSpawnsFromCustomBots(
                    CustomSniperSpawns,
                    map,
                    mapConfig,
                    m => logger.Info(m)
                );
            }

            var limit = mapConfig.SpawnMinDistance;

            // Fallback zone reference for maps whose scav bucket carries no
            // zone names. Streets is the extreme case: every zoned vanilla
            // point is boss- or sniper-classified (184 Player,Bot,Boss points
            // + 13 ZoneSnipe* Bot points), so the scav bucket is empty and
            // GetClosestZone(scavSpawns, ...) returns "" for every PMC point.
            // A BotPmc point with BotZoneName "" is useless on the client:
            // backend-created markers only join a BotZone (and thus count for
            // AvailableZonesPmc / GetPmcSpawnPoints) when the name is
            // non-empty, so PMC waves found no zones and never spawned.
            // Boss-area points keep their vanilla zone names on every map.
            // Labyrinth goes one step further: no vanilla point carries a
            // zone name (all ""), so this reference bucket is empty too and
            // ZoneOrFallback falls back to the map's declared OpenZones
            // (captured above as fallbackZone).
            var zonedReferenceSpawns = bossSpawns
                .Where(p =>
                    !string.IsNullOrEmpty(p.BotZoneName)
                    && !p.BotZoneName!.ToLowerInvariant().Contains("snipe")
                )
                .ToList();

            string ZoneOrFallback(string? primaryZone, SpawnPointParam point)
            {
                if (!string.IsNullOrEmpty(primaryZone))
                {
                    return primaryZone!;
                }

                var nearest = SpawnZoneUtils.GetClosestZone(
                    zonedReferenceSpawns,
                    point.Position?.X ?? 0,
                    point.Position?.Y ?? 0,
                    point.Position?.Z ?? 0,
                    BaseConfig.Debug
                );
                return !string.IsNullOrEmpty(nearest) ? nearest : fallbackZone;
            }

            var playerSpawns = SpawnZoneUtils.BuildCustomPlayerSpawnPoints(
                map,
                allSpawnParams,
                CustomPlayerSpawns,
                cloner,
                BaseConfig.Debug,
                m => logger.Info(m)
            );
            playerSpawns = SpawnZoneUtils.CleanClosest(
                playerSpawns,
                map,
                mapConfig.MapCullingNearPointValuePlayer,
                BaseConfig.Debug,
                m => logger.Info(m)
            );

            scavSpawns = SpawnZoneUtils.CleanClosest(
                    SpawnZoneUtils.AddCustomBotSpawnPoints(
                        scavSpawns,
                        map,
                        CustomScavSpawns,
                        BaseConfig.Debug,
                        m => logger.Info(m)
                    ),
                    map,
                    mapConfig.MapCullingNearPointValueScav,
                    BaseConfig.Debug,
                    m => logger.Info(m)
                )
                .Select(point =>
                {
                    if ((point.ColliderParams?.Properties?.Radius ?? 0) < limit)
                    {
                        if (point.ColliderParams?.Properties != null)
                        {
                            point.ColliderParams.Properties.Radius = limit;
                        }
                    }

                    return point.Categories?.Any() == true
                        ? Retag(
                            point,
                            // ZoneOrFallback: maps with an empty/unnamed scav
                            // bucket (Streets) would otherwise leave scav
                            // points zoneless and orphaned on the client.
                            BotZoneName: isGZ
                                ? "ZoneSandbox"
                                : ZoneOrFallback(point.BotZoneName, point),
                            Categories: ["Bot"],
                            Sides: ["Savage"],
                            CorePointId: 1
                        )
                        : point;
                })
                .ToList();

            pmcSpawns = SpawnZoneUtils.CleanClosest(
                    SpawnZoneUtils.AddCustomPmcSpawnPoints(
                        pmcSpawns,
                        map,
                        CustomPmcSpawns,
                        BaseConfig.Debug,
                        m => logger.Info(m)
                    ),
                    map,
                    mapConfig.MapCullingNearPointValuePmc,
                    BaseConfig.Debug,
                    m => logger.Info(m)
                )
                .Select(point =>
                {
                    if ((point.ColliderParams?.Properties?.Radius ?? 0) < limit)
                    {
                        if (point.ColliderParams?.Properties != null)
                        {
                            point.ColliderParams.Properties.Radius = limit;
                        }
                    }

                    return point.Categories?.Any() == true
                        ? Retag(
                            point,
                            // ZoneOrFallback: when the scav bucket has no
                            // zone names (Streets), GetClosestZone returns
                            // "" and the point would never join a BotZone on
                            // the client (see zonedReferenceSpawns above).
                            BotZoneName: isGZ
                                ? "ZoneSandbox"
                                : ZoneOrFallback(
                                    SpawnZoneUtils.GetClosestZone(
                                        scavSpawns,
                                        point.Position?.X ?? 0,
                                        point.Position?.Y ?? 0,
                                        point.Position?.Z ?? 0,
                                        BaseConfig.Debug
                                    ),
                                    point
                                ),
                            // BotPmc is required in 0.16.9: BotBossSpawn only
                            // allows pmcBEAR/pmcUSEC waves in zones that have a
                            // BotPmc-category marker, and GetPmcSpawnPoints
                            // filters points on BotPmc. Coop-only (the 3.x
                            // retag) leaves AvailableZonesPmc empty.
                            Categories:
                            [
                                "BotPmc",
                                "Coop",
                                Random.Shared.Next(2) == 1 ? "Group" : "Opposite",
                            ],
                            // Sides must include Savage: BotBossSpawn creates
                            // every wave with EPlayerSide.Savage, and
                            // GetPmcSpawnPoints filters points by
                            // IsValid(creationData.Side) == Sides.Any(Savage).
                            // Vanilla BotPmc points are Sides ["Savage"];
                            // ["Pmc"] (coop player points) filters out every
                            // MOAR PMC point.
                            Sides: ["Savage"],
                            // Keep the point's authored CorePointId: 0.16.9
                            // BotOwner.StartCorePoint is resolved via
                            // AICorePointsHolder.GetCorePoint(CorePointId) and
                            // cover search dereferences it
                            // (BotCoverSearchInfo.ConnectionGroupId), so an
                            // unmatched id (the 0 carried by Coop/player
                            // points) NREs the PMC brain layer and freezes
                            // the bot. Fall back to 1 (the scav convention)
                            // when the source point has no valid id.
                            CorePointId: point.CorePointId is > 0
                                ? point.CorePointId.Value
                                : 1
                        )
                        : point;
                })
                .ToList();

            sniperSpawns = SpawnZoneUtils.AddCustomSniperSpawnPoints(
                sniperSpawns,
                map,
                CustomSniperSpawns,
                BaseConfig.Debug,
                m => logger.Info(m)
            );

            var indexed = new List<IndexedSpawn>();
            indexed.AddRange(sniperSpawns.Select(p => new IndexedSpawn(p, "sniper")));
            indexed.AddRange(bossSpawns.Select(p => new IndexedSpawn(p, "boss")));
            indexed.AddRange(scavSpawns.Select(p => new IndexedSpawn(p, "scav")));
            indexed.AddRange(pmcSpawns.Select(p => new IndexedSpawn(p, "pmc")));
            indexed.AddRange(playerSpawns.Select(p => new IndexedSpawn(p, "player")));
            indexedMapSpawns.Add(indexed);

            if (Advanced.ShowMapCullingDebug)
            {
                logger.Info(
                    $"[MOAR] sniperSpawns {sniperSpawns.Count} bossSpawns {bossSpawns.Count} "
                        + $"scavSpawns {scavSpawns.Count} pmcSpawns {pmcSpawns.Count} "
                        + $"playerSpawns {playerSpawns.Count} {map}"
                );
            }

            baseLocation.SpawnPointParams = indexed.Select(s => s.Point).ToList();

            var listToAddToOpenZones = baseLocation.SpawnPointParams
                .Where(p => !string.IsNullOrEmpty(p.BotZoneName))
                .Select(p => p.BotZoneName!)
                .Distinct()
                .ToList();
            baseLocation.OpenZones = string.Join(",", listToAddToOpenZones);
        }

        if (Advanced.ActivateSpawnCullingOnServerStart)
        {
            SpawnStore.UpdateAllBotSpawns(CustomPlayerSpawns, "playerSpawns", ModFolder, logger);
            SpawnStore.UpdateAllBotSpawns(CustomPmcSpawns, "pmcSpawns", ModFolder, logger);
            SpawnStore.UpdateAllBotSpawns(CustomScavSpawns, "scavSpawns", ModFolder, logger);
            SpawnStore.UpdateAllBotSpawns(CustomSniperSpawns, "sniperSpawns", ModFolder, logger);
        }

        IndexedMapSpawns = indexedMapSpawns;
    }

    /// <summary>
    /// Equivalent of the old JS `{ ...point, BotZoneName, Categories, Sides, CorePointId }`
    /// spread: mutates and returns the same point (points are per-bucket clones/single-use).
    /// </summary>
    static SpawnPointParam Retag(
        SpawnPointParam point,
        string? BotZoneName,
        string[] Categories,
        string[] Sides,
        int CorePointId
    )
    {
        point.BotZoneName = BotZoneName;
        point.Categories = Categories;
        point.Sides = Sides;
        point.CorePointId = CorePointId;
        return point;
    }
}
