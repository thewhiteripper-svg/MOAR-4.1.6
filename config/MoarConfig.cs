using System.Text.Json.Serialization;

namespace DewardianDev.MOAR.Config;

/// <summary>
/// Mirrors the old TypeScript <c>config/config.json</c> 1:1 (same JSON names and
/// defaults), plus the fields the BepInEx client sends in its ConfigSettings.
/// Property names in JSON are the camelCase names the client expects.
/// </summary>
public class MoarConfig
{
    [JsonPropertyName("enableBotSpawning")]
    public bool EnableBotSpawning { get; set; } = true;

    [JsonPropertyName("spawnSmoothing")]
    public bool SpawnSmoothing { get; set; } = true;

    [JsonPropertyName("pmcDifficulty")]
    public double PmcDifficulty { get; set; } = 0.6;

    [JsonPropertyName("scavDifficulty")]
    public double ScavDifficulty { get; set; } = 0.4;

    [JsonPropertyName("scavWaveDistribution")]
    public double ScavWaveDistribution { get; set; } = 0.6;

    [JsonPropertyName("scavWaveQuantity")]
    public double ScavWaveQuantity { get; set; } = 1;

    [JsonPropertyName("startingPmcs")]
    public bool StartingPmcs { get; set; }

    [JsonPropertyName("pmcWaveDistribution")]
    public double PmcWaveDistribution { get; set; } = 0.3;

    [JsonPropertyName("pmcWaveQuantity")]
    public double PmcWaveQuantity { get; set; } = 1;

    [JsonPropertyName("randomSpawns")]
    public bool RandomSpawns { get; set; }

    [JsonPropertyName("zombiesEnabled")]
    public bool ZombiesEnabled { get; set; }

    [JsonPropertyName("zombieWaveDistribution")]
    public double ZombieWaveDistribution { get; set; } = 0.8;

    [JsonPropertyName("zombieWaveQuantity")]
    public double ZombieWaveQuantity { get; set; } = 1;

    [JsonPropertyName("zombieHealth")]
    public double ZombieHealth { get; set; } = 1;

    [JsonPropertyName("maxBotCap")]
    public double MaxBotCap { get; set; } = 28;

    [JsonPropertyName("maxBotPerZone")]
    public double MaxBotPerZone { get; set; } = 7;

    [JsonPropertyName("sniperGroupChance")]
    public double SniperGroupChance { get; set; } = 0.2;

    [JsonPropertyName("scavGroupChance")]
    public double ScavGroupChance { get; set; } = 0.2;

    [JsonPropertyName("pmcGroupChance")]
    public double PmcGroupChance { get; set; } = 0.2;

    [JsonPropertyName("pmcMaxGroupSize")]
    public double PmcMaxGroupSize { get; set; } = 4;

    [JsonPropertyName("scavMaxGroupSize")]
    public double ScavMaxGroupSize { get; set; } = 3;

    [JsonPropertyName("sniperMaxGroupSize")]
    public double SniperMaxGroupSize { get; set; } = 1;

    [JsonPropertyName("bossOpenZones")]
    public bool BossOpenZones { get; set; }

    [JsonPropertyName("randomRaiderGroup")]
    public bool RandomRaiderGroup { get; set; }

    [JsonPropertyName("randomRaiderGroupChance")]
    public double RandomRaiderGroupChance { get; set; } = 10;

    [JsonPropertyName("randomRogueGroup")]
    public bool RandomRogueGroup { get; set; }

    [JsonPropertyName("randomRogueGroupChance")]
    public double RandomRogueGroupChance { get; set; } = 10;

    [JsonPropertyName("disableBosses")]
    public bool DisableBosses { get; set; }

    [JsonPropertyName("mainBossChanceBuff")]
    public double MainBossChanceBuff { get; set; }

    [JsonPropertyName("bossInvasion")]
    public bool BossInvasion { get; set; }

    [JsonPropertyName("bossInvasionSpawnChance")]
    public double BossInvasionSpawnChance { get; set; } = 5;

    [JsonPropertyName("gradualBossInvasion")]
    public bool GradualBossInvasion { get; set; } = true;

    [JsonPropertyName("debug")]
    public bool Debug { get; set; }

    public MoarConfig Clone() => (MoarConfig)MemberwiseClone();

    /// <summary>
    /// Applies values keyed by JSON property name (override config / preset),
    /// mirroring the old JS object-spread merge. Unknown keys are ignored.
    /// </summary>
    public void ApplyValues(IReadOnlyDictionary<string, System.Text.Json.JsonElement> values)
    {
        foreach (var (key, value) in values)
        {
            var prop = typeof(MoarConfig)
                .GetProperties()
                .FirstOrDefault(p =>
                    p.GetCustomAttributes(typeof(JsonPropertyNameAttribute), false)
                        is JsonPropertyNameAttribute[] attrs
                    && attrs.Length > 0
                    && string.Equals(attrs[0].Name, key, StringComparison.OrdinalIgnoreCase));
            if (prop == null)
            {
                continue;
            }

            if (prop.PropertyType == typeof(bool))
            {
                prop.SetValue(this, value.GetBoolean());
            }
            else if (prop.PropertyType == typeof(double))
            {
                prop.SetValue(this, value.GetDouble());
            }
            else if (prop.PropertyType == typeof(int))
            {
                prop.SetValue(this, value.GetInt32());
            }
        }
    }

    /// <summary>All config keys, by JSON name (used by the preset sanity check).</summary>
    public static HashSet<string> JsonPropertyNames() =>
        typeof(MoarConfig)
            .GetProperties()
            .Select(p => p.GetCustomAttributes(typeof(JsonPropertyNameAttribute), false))
            .OfType<JsonPropertyNameAttribute[]>()
            .Where(a => a.Length > 0)
            .Select(a => a[0].Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Mirrors the old <c>config/advancedConfig.json</c>.</summary>
public class AdvancedConfig
{
    public bool ActivateSpawnCullingOnServerStart { get; set; }
    public bool MarksmanDifficultyChanges { get; set; } = true;
    public bool EnableBossPerformanceImprovements { get; set; } = true;
    public int SpawnpointAreaTarget { get; set; } = 1;
    public bool ShowMapCullingDebug { get; set; }
}

/// <summary>
/// Mirrors one entry of the old <c>config/mapConfig.json</c>.
/// Loaded case-insensitively, so both the camelCase keys in the shipped file
/// and PascalCase keys (EscapeTimeLimitOverride) work.
/// </summary>
public class MoarMapConfig
{
    public int? SniperQuantity { get; set; }
    public int InitialSpawnDelay { get; set; }
    public double SmoothingDistribution { get; set; } = 0.9;
    public double MapCullingNearPointValuePlayer { get; set; }
    public double MapCullingNearPointValuePmc { get; set; }
    public double MapCullingNearPointValueScav { get; set; }
    public double SpawnMinDistance { get; set; }
    public double? EscapeTimeLimitOverride { get; set; }
    public double? EscapeTimeLimit { get; set; }
    public int? MaxBotPerZoneOverride { get; set; }
    public int? MaxBotCapOverride { get; set; }
    public List<string>? ScavHotZones { get; set; }
    public List<string>? PmcHotZones { get; set; }
    public int PmcWaveCount { get; set; }
    public int ScavWaveCount { get; set; }
    public int? ZombieWaveCount { get; set; }
    public Dictionary<string, BossChanceSetting>? DefaultBossSettings { get; set; }
}

public class BossChanceSetting
{
    public double? BossChance { get; set; }
}

/// <summary>One custom spawn coordinate from config/Spawns/*.json (x/y/z).</summary>
public class SpawnCoord
{
    [JsonPropertyName("x")]
    public float X { get; set; }

    [JsonPropertyName("y")]
    public float Y { get; set; }

    [JsonPropertyName("z")]
    public float Z { get; set; }
}
