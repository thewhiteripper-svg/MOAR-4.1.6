using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Utils.Cloners;
using DewardianDev.MOAR.Config;

namespace DewardianDev.MOAR.Spawning;

/// <summary>
/// A SpawnPointParam plus the bucket the old JS code tagged onto it as a
/// `type` property ("player" | "pmc" | "scav" | "sniper" | "boss").
/// Kept out-of-band so the extra field never reaches the client JSON.
/// </summary>
public record IndexedSpawn(SpawnPointParam Point, string Type);

/// <summary>Port of the old Spawning/spawnZoneUtils.ts.</summary>
public static class SpawnZoneUtils
{
    public static double GetDistance(
        double x,
        double y,
        double z,
        double mX,
        double mY,
        double mZ
    )
    {
        x = Math.Abs(x - mX);
        y = Math.Abs(y - mY);
        z = Math.Abs(z - mZ);
        return Math.Sqrt(Math.Pow(Math.Sqrt(x * x + z * z), 2) + y * y);
    }

    public static double GetDistance(Vector3 a, Vector3 b) =>
        GetDistance(a.X, a.Y, a.Z, b.X, b.Y, b.Z);

    static double DistTo(SpawnPointParam p, double mX, double mY, double mZ) =>
        p.Position.HasValue
            ? GetDistance(p.Position.Value.X, p.Position.Value.Y, p.Position.Value.Z, mX, mY, mZ)
            : double.MaxValue;

    /// <summary>
    /// Sorts spawn points by distance from (mX, mY, mZ), optionally culling the
    /// closest fraction. Returns a new list (the old JS sorted in place).
    /// </summary>
    public static List<SpawnPointParam> GetSortedSpawnPointList(
        IEnumerable<SpawnPointParam> spawnPointParams,
        double mX,
        double mY,
        double mZ,
        double? cull = null,
        bool debug = false,
        Action<string>? log = null
    )
    {
        var list = spawnPointParams.ToList();
        list.Sort((a, b) => DistTo(a, mX, mY, mZ).CompareTo(DistTo(b, mX, mY, mZ)));

        var culledAmount = 0;
        var sorted = list
            .Where((_, index) =>
            {
                if (cull == null)
                {
                    return true;
                }

                var result = index > list.Count * cull.Value;
                if (!result)
                {
                    culledAmount++;
                }

                return result;
            })
            .ToList();

        if (debug && culledAmount > 0 && log != null)
        {
            log(
                "Reduced to "
                    + Math.Round((double)sorted.Count / Math.Max(1, list.Count) * 100)
                    + "% of original spawns"
                    + $"\n{list.Count} > {sorted.Count}\n"
            );
        }

        return sorted;
    }

    /// <summary>IndexedSpawn equivalent of <see cref="GetSortedSpawnPointList"/>.</summary>
    public static List<IndexedSpawn> GetSortedIndexedSpawnList(
        IEnumerable<IndexedSpawn> spawns,
        double mX,
        double mY,
        double mZ,
        double? cull = null,
        bool debug = false,
        Action<string>? log = null
    )
    {
        var list = spawns.ToList();
        list.Sort((a, b) =>
            DistTo(a.Point, mX, mY, mZ).CompareTo(DistTo(b.Point, mX, mY, mZ))
        );

        var culledAmount = 0;
        var sorted = list
            .Where((_, index) =>
            {
                if (cull == null)
                {
                    return true;
                }

                var result = index > list.Count * cull.Value;
                if (!result)
                {
                    culledAmount++;
                }

                return result;
            })
            .ToList();

        if (debug && culledAmount > 0 && log != null)
        {
            log(
                "Reduced to "
                    + Math.Round((double)sorted.Count / Math.Max(1, list.Count) * 100)
                    + "% of original spawns"
                    + $"\n{list.Count} > {sorted.Count}\n"
            );
        }

        return sorted;
    }

    /// <summary>
    /// Removes points that are within <paramref name="mapCullingNearPointValue"/>
    /// of another point (keeping the first of each cluster).
    /// Port of cleanClosest in spawnZoneUtils.ts.
    /// </summary>
    public static List<SpawnPointParam> CleanClosest(
        IReadOnlyList<SpawnPointParam> spawnPointParams,
        string map,
        double mapCullingNearPointValue,
        bool debug,
        Action<string>? log = null
    )
    {
        var okayList = new HashSet<string>();
        var kept = new List<SpawnPointParam>();

        foreach (var point in spawnPointParams)
        {
            var result = true;
            if (point.Position.HasValue)
            {
                var (x, y, z) = (point.Position.Value.X, point.Position.Value.Y, point.Position.Value.Z);
                result = !spawnPointParams.Any(other =>
                {
                    if (!other.Position.HasValue)
                    {
                        return false;
                    }

                    var dist = GetDistance(
                        x,
                        y,
                        z,
                        other.Position.Value.X,
                        other.Position.Value.Y,
                        other.Position.Value.Z
                    );
                    var otherId = other.Id ?? "";
                    return mapCullingNearPointValue > dist && dist != 0 && !okayList.Contains(otherId);
                });
            }

            if (!result)
            {
                okayList.Add(point.Id ?? "");
                continue;
            }

            if (point.Categories?.Any() == true)
            {
                kept.Add(point);
            }
        }

        if (debug && log != null)
        {
            log(
                $"{map} {spawnPointParams.Count} > {kept.Count} "
                    + $"Reduced to {Math.Round((double)kept.Count / Math.Max(1, spawnPointParams.Count) * 100)}% of original spawns"
            );
        }

        return kept;
    }

    public static double Random360() => Random.Shared.NextDouble() * 360;

    public static string UuidV4() => Guid.NewGuid().ToString();

    static ColliderParams SphereCollider(double radius) =>
        new()
        {
            Parent = "SpawnSphereParams",
            Properties = new ColliderProperties
            {
                Center = new Vector3(0, 0, 0),
                Radius = radius,
            },
        };

    public static string GetClosestZone(
        IEnumerable<SpawnPointParam> parms,
        double x,
        double y,
        double z,
        bool debug = false
    )
    {
        var list = parms.ToList();
        if (list.Count > 0 && list.All(p => string.IsNullOrEmpty(p.BotZoneName)))
        {
            return "";
        }

        var found = GetSortedSpawnPointList(list, x, y, z, debug: debug)
            .FirstOrDefault(p => !string.IsNullOrEmpty(p.BotZoneName));
        return found?.BotZoneName ?? "";
    }

    static int NearestValidCorePointId(
        IReadOnlyList<SpawnPointParam> points,
        double x,
        double y,
        double z
    )
    {
        var bestId = 1;
        var bestDist = double.MaxValue;
        foreach (var p in points)
        {
            var pos = p.Position;
            if (p.CorePointId is not > 0 || pos == null)
            {
                continue;
            }

            var dx = pos.Value.X - x;
            var dy = pos.Value.Y - y;
            var dz = pos.Value.Z - z;
            var dist = dx * dx + dy * dy + dz * dz;
            if (dist < bestDist)
            {
                bestDist = dist;
                bestId = p.CorePointId.Value;
            }
        }

        return bestId;
    }

    public static List<SpawnPointParam> AddCustomPmcSpawnPoints(
        List<SpawnPointParam> spawnPointParams,
        string map,
        IReadOnlyDictionary<string, List<SpawnCoord>> pmcSpawns,
        bool debug,
        Action<string>? log = null
    )
    {
        if (!pmcSpawns.TryGetValue(map, out var coords) || coords.Count == 0)
        {
            if (debug)
            {
                log?.Invoke("no custom Bot spawns for " + map);
            }

            return spawnPointParams;
        }

        var custom = coords.Select(c => new SpawnPointParam
        {
            BotZoneName = GetClosestZone(
                spawnPointParams,
                c.X,
                c.Y,
                c.Z,
                debug
            ),
            // BotPmc required by the 0.16.9 PMC-bot spawn gates (see SetupSpawns).
            Categories = ["BotPmc", "Coop", Random.Shared.Next(2) == 1 ? "Group" : "Opposite"],
            // Savage side required by the 0.16.9 PMC point filter (see SetupSpawns).
            Sides = ["Savage"],
            // Valid core point required (see SetupSpawns): use the nearest
            // source point's authored id, else 1.
            CorePointId = NearestValidCorePointId(spawnPointParams, c.X, c.Y, c.Z),
            ColliderParams = SphereCollider(20),
            DelayToCanSpawnSec = 4,
            Id = UuidV4(),
            Infiltration = "",
            Position = new Vector3(c.X, c.Y, c.Z),
            Rotation = Random360(),
        });

        return [.. spawnPointParams, .. custom];
    }

    public static List<SpawnPointParam> AddCustomBotSpawnPoints(
        List<SpawnPointParam> spawnPointParams,
        string map,
        IReadOnlyDictionary<string, List<SpawnCoord>> scavSpawns,
        bool debug,
        Action<string>? log = null
    )
    {
        if (!scavSpawns.TryGetValue(map, out var coords) || coords.Count == 0)
        {
            if (debug)
            {
                log?.Invoke("no custom Bot spawns for " + map);
            }

            return spawnPointParams;
        }

        var custom = coords.Select(c => new SpawnPointParam
        {
            BotZoneName = GetClosestZone(spawnPointParams, c.X, c.Y, c.Z, debug),
            Categories = ["Bot"],
            ColliderParams = SphereCollider(20),
            CorePointId = 1,
            DelayToCanSpawnSec = 4,
            Id = UuidV4(),
            Infiltration = "",
            Position = new Vector3(c.X, c.Y, c.Z),
            Rotation = Random360(),
            Sides = ["Savage"],
        });

        return [.. spawnPointParams, .. custom];
    }

    public static List<SpawnPointParam> AddCustomSniperSpawnPoints(
        List<SpawnPointParam> spawnPointParams,
        string map,
        IReadOnlyDictionary<string, List<SpawnCoord>> sniperSpawns,
        bool debug,
        Action<string>? log = null
    )
    {
        if (!sniperSpawns.TryGetValue(map, out var coords) || coords.Count == 0)
        {
            if (debug)
            {
                log?.Invoke("no custom Player spawns for " + map);
            }

            return spawnPointParams;
        }

        var custom = coords.Select(
            (c, index) => new SpawnPointParam
            {
                BotZoneName = GetClosestZone(spawnPointParams, c.X, c.Y, c.Z, debug) is { Length: > 0 } zone
                    ? zone
                    : "custom_snipe_" + index,
                Categories = ["Bot"],
                ColliderParams = SphereCollider(20),
                CorePointId = 1,
                DelayToCanSpawnSec = 4,
                Id = UuidV4(),
                Infiltration = "",
                Position = new Vector3(c.X, c.Y, c.Z),
                Rotation = Random360(),
                Sides = ["Savage"],
            }
        );

        return [.. spawnPointParams, .. custom];
    }

    /// <summary>
    /// Player spawn points derived from the vanilla points (nearest infiltration),
    /// plus any custom player spawns from config. Port of BuildCustomPlayerSpawnPoints.
    /// </summary>
    public static List<SpawnPointParam> BuildCustomPlayerSpawnPoints(
        string map,
        IReadOnlyList<SpawnPointParam> refSpawns,
        IReadOnlyDictionary<string, List<SpawnCoord>> playerSpawnsCustom,
        ICloner cloner,
        bool debug,
        Action<string>? log = null
    )
    {
        var playerOnlySpawns = refSpawns
            .Where(item =>
                !string.IsNullOrEmpty(item.Infiltration)
                && item.Categories?.FirstOrDefault() == "Player"
            )
            .Select(item =>
            {
                var clone = cloner.Clone(item) ?? item;
                clone.ColliderParams ??= SphereCollider(1);
                if (clone.ColliderParams.Properties != null)
                {
                    clone.ColliderParams.Properties.Radius = 1;
                }

                if (clone.Position.HasValue)
                {
                    var p = clone.Position.Value;
                    clone.Position = new Vector3(p.X, p.Y + 0.5f, p.Z);
                }

                clone.BotZoneName = "";
                clone.Id = UuidV4();
                clone.Sides = ["Pmc"];
                return clone;
            })
            .ToList();

        if (!playerSpawnsCustom.TryGetValue(map, out var coords) || coords.Count == 0)
        {
            if (debug)
            {
                log?.Invoke("no custom Player spawns for " + map);
            }

            return playerOnlySpawns;
        }

        string GetClosestInfil(float x, float y, float z)
        {
            var closest = double.PositiveInfinity;
            var selectedInfil = "";
            foreach (var p in playerOnlySpawns)
            {
                if (string.IsNullOrEmpty(p.Infiltration) || !p.Position.HasValue)
                {
                    continue;
                }

                var dist = GetDistance(
                    x,
                    y,
                    z,
                    p.Position.Value.X,
                    p.Position.Value.Y,
                    p.Position.Value.Z
                );
                if (dist < closest)
                {
                    closest = dist;
                    selectedInfil = p.Infiltration;
                }
            }

            return selectedInfil;
        }

        var custom = coords.Select(c => new SpawnPointParam
        {
            BotZoneName = "",
            Categories = ["Player"],
            ColliderParams = SphereCollider(1),
            CorePointId = 0,
            DelayToCanSpawnSec = 4,
            Id = UuidV4(),
            Infiltration = GetClosestInfil(c.X, c.Y, c.Z),
            Position = new Vector3(c.X, c.Y, c.Z),
            Rotation = Random360(),
            Sides = ["Pmc"],
        });

        return [.. playerOnlySpawns, .. custom];
    }

    /// <summary>
    /// Prunes custom spawn coords that cluster too closely (used when
    /// ActivateSpawnCullingOnServerStart is enabled).
    /// Port of removeClosestSpawnsFromCustomBots (the first, dead, filter pass
    /// in the JS original is omitted).
    /// </summary>
    public static List<SpawnCoord> RemoveClosestSpawnsFromCustomBots(
        IReadOnlyDictionary<string, List<SpawnCoord>> customBots,
        string map,
        MoarMapConfig mapConfigForMap,
        Action<string>? log = null
    )
    {
        if (!customBots.TryGetValue(map, out var coords) || coords.Count == 0)
        {
            log?.Invoke(map + "Is empty");
            return [];
        }

        var mapCullingNearPointValue =
            (
                mapConfigForMap.MapCullingNearPointValuePlayer
                + mapConfigForMap.MapCullingNearPointValuePmc
                + mapConfigForMap.MapCullingNearPointValueScav
            ) / 3;

        var okayList = new HashSet<string>();
        var filteredCoords = coords
            .Where(coord =>
            {
                var (X, Y, Z) = (coord.X, coord.Y, coord.Z);
                var result = !coords.Any(other =>
                {
                    var dist = GetDistance(X, Y, Z, other.X, other.Y, other.Z);
                    var key = "" + other.X + other.Y + other.Z;
                    return mapCullingNearPointValue * 1.3 > dist && dist != 0 && !okayList.Contains(key);
                });
                if (!result)
                {
                    okayList.Add("" + X + Y + Z);
                }

                return result;
            })
            .ToList();

        log?.Invoke(
            $"{map} {coords.Count} > {filteredCoords.Count} culled {coords.Count - filteredCoords.Count} spawns"
        );
        return filteredCoords;
    }
}
