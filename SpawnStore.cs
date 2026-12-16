using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using DewardianDev.MOAR.Config;
using DewardianDev.MOAR.Spawning;
using SPTarkov.Server.Core.Models.Eft.Common;

namespace DewardianDev.MOAR;

/// <summary>
/// File-backed custom spawn editing (port of SpawnZoneChanges/updateUtils.ts).
/// Writes go to &lt;mod folder&gt;/config/Spawns/{type}Spawns.json and take
/// effect on the next server start (the in-memory indexed spawns are not rebuilt),
/// exactly as in the old TypeScript mod.
/// </summary>
public static class SpawnStore
{
    static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    static readonly JsonSerializerOptions ReadOptions =
        new() { PropertyNameCaseInsensitive = true };

    static string SpawnFile(string modFolder, string type) =>
        Path.Combine(modFolder, "config", "Spawns", $"{type}Spawns.json");

    static Dictionary<string, List<SpawnCoord>> ReadSpawns(string path)
    {
        if (!File.Exists(path))
        {
            return new Dictionary<string, List<SpawnCoord>>(StringComparer.OrdinalIgnoreCase);
        }

        var text = File.ReadAllText(path);
        return (
            JsonSerializer.Deserialize<Dictionary<string, List<SpawnCoord>>>(text, ReadOptions)
            ?? []
        );
    }

    static void WriteSpawns(string path, Dictionary<string, List<SpawnCoord>> data) =>
        File.WriteAllText(path, JsonSerializer.Serialize(data, WriteOptions));

    public static void UpdateBotSpawn(
        string modFolder,
        string map,
        Vector3 position,
        string type,
        ISptLogger<MoarService> logger
    )
    {
        var key = map.ToLowerInvariant();
        var file = SpawnFile(modFolder, type);
        var data = ReadSpawns(file);

        // Old JS: value.y = value.y + 0.5 (spawn slightly above the player position)
        var coord = new SpawnCoord { X = position.X, Y = position.Y + 0.5f, Z = position.Z };
        if (!data.TryGetValue(key, out var list))
        {
            list = [];
            data[key] = list;
        }

        list.Add(coord);
        WriteSpawns(file, data);
        logger.Info($"[MOAR] Successfully added one bot spawn to {key}");
    }

    public static void DeleteBotSpawn(
        string modFolder,
        string map,
        Vector3 position,
        string type,
        ISptLogger<MoarService> logger
    )
    {
        var key = map.ToLowerInvariant();
        var file = SpawnFile(modFolder, type);
        var data = ReadSpawns(file);

        if (data.TryGetValue(key, out var list) && list.Count > 0)
        {
            var nearest = -1;
            var nearDist = double.PositiveInfinity;
            for (var i = 0; i < list.Count; i++)
            {
                var dist = SpawnZoneUtils.GetDistance(
                    list[i].X,
                    list[i].Y,
                    list[i].Z,
                    position.X,
                    position.Y,
                    position.Z
                );
                if (dist < nearDist)
                {
                    nearest = i;
                    nearDist = dist;
                }
            }

            // Note: the old JS had `if (nearest)` which silently skipped index 0;
            // that bug is fixed here.
            if (nearest >= 0)
            {
                list.RemoveAt(nearest);
                WriteSpawns(file, data);
                logger.Info($"[MOAR] Successfully removed one bot spawn from {key}");
                return;
            }

            logger.Info($"[MOAR] No nearest spawn on {key}");
        }
    }

    public static void UpdateAllBotSpawns(
        IReadOnlyDictionary<string, List<SpawnCoord>> values,
        string targetFileName,
        string modFolder,
        ISptLogger<MoarService> logger
    )
    {
        // Callers pass full file names like "playerSpawns" (old JS: `${targetType}.json`).
        var file = Path.Combine(modFolder, "config", "Spawns", $"{targetFileName}.json");
        var data = ReadSpawns(file);
        foreach (var map in data.Keys.ToList())
        {
            if (values.TryGetValue(map, out var coords))
            {
                data[map] = coords;
            }
        }

        WriteSpawns(file, data);
        logger.Info("[MOAR] Successfully updated all Spawns");
    }
}

