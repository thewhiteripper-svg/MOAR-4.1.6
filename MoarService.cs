using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Cloners;
using SPTarkov.Server.Core.Helpers.Server;
using DewardianDev.MOAR.Config;
using DewardianDev.MOAR.Spawning;

namespace DewardianDev.MOAR;

/// <summary>
/// Core MOAR logic: a direct port of the old TypeScript server mod
/// (src/mod.ts, src/Routes, src/Spawning, src/SpawnZoneChanges) to the
/// SPT 4.1.x C# server API.
/// </summary>
[Injectable(InjectionType.Singleton)]
public partial class MoarService(
    ISptLogger<MoarService> logger,
    LocationTable locationTable,
    BotTable botTable,
    BotConfig botConfig,
    LocationConfig locationConfig,
    ICloner cloner,
    JsonUtil jsonUtil,
    ModHelper modHelper
)
{
    readonly object _lock = new();

    public string ModFolder { get; } =
        modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());

    public MoarConfig BaseConfig { get; private set; } = new();
    public AdvancedConfig Advanced { get; private set; } = new();
    public Dictionary<string, MoarMapConfig> MapConfig { get; private set; } = new();
    public Dictionary<string, Dictionary<string, JsonElement>> BossConfig { get; private set; } = new();
    public Dictionary<string, Dictionary<string, JsonElement>> Presets { get; private set; } = new();
    public Dictionary<string, int> PresetWeightings { get; private set; } = new();

    public Dictionary<string, List<SpawnCoord>> CustomPlayerSpawns { get; private set; } = new();
    public Dictionary<string, List<SpawnCoord>> CustomPmcSpawns { get; private set; } = new();
    public Dictionary<string, List<SpawnCoord>> CustomScavSpawns { get; private set; } = new();
    public Dictionary<string, List<SpawnCoord>> CustomSniperSpawns { get; private set; } = new();

    /// <summary>Overrides pushed by the BepInEx client, by JSON property name.</summary>
    public Dictionary<string, JsonElement> OverrideConfig { get; private set; } = new();

    public string ForcedPreset { get; private set; } = "random";
    public string CurrentPreset { get; private set; } = "";

    /// <summary>Classified spawn points per map index (see SetupSpawns).</summary>
    public List<List<IndexedSpawn>> IndexedMapSpawns { get; private set; } = [];

    /// <summary>The randomly chosen player spawn per map index (set by UpdateSpawnLocations).</summary>
    public List<SpawnPointParam?> PlayerSpawnByMap { get; private set; } = [];

    List<LocationBase>? _locationsBaseSnapshot;

    public bool Enabled => BaseConfig.EnableBotSpawning;

    public ICloner Cloner => cloner;

    static readonly JsonSerializerOptions FileJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    public void LoadConfigFiles()
    {
        BaseConfig = LoadJson<MoarConfig>("config/config.json") ?? new MoarConfig();
        Advanced = LoadJson<AdvancedConfig>("config/advancedConfig.json") ?? new AdvancedConfig();
        MapConfig =
            LoadJson<Dictionary<string, MoarMapConfig>>("config/mapConfig.json") ?? new();
        BossConfig =
            LoadJson<Dictionary<string, Dictionary<string, JsonElement>>>("config/bossConfig.json")
            ?? new();
        Presets =
            LoadJson<Dictionary<string, Dictionary<string, JsonElement>>>("config/Presets.json")
            ?? new();
        PresetWeightings = LoadJson<Dictionary<string, int>>("config/PresetWeightings.json") ?? new();

        CustomPlayerSpawns = LoadSpawns("config/Spawns/playerSpawns.json");
        CustomPmcSpawns = LoadSpawns("config/Spawns/pmcSpawns.json");
        CustomScavSpawns = LoadSpawns("config/Spawns/scavSpawns.json");
        CustomSniperSpawns = LoadSpawns("config/Spawns/sniperSpawns.json");
    }

    T? LoadJson<T>(string relativePath)
    {
        var path = System.IO.Path.Combine(ModFolder, relativePath);
        if (!File.Exists(path))
        {
            logger.Warning($"[MOAR] Config file not found, using defaults: {path}");
            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), FileJsonOptions);
        }
        catch (Exception ex)
        {
            logger.Error($"[MOAR] Failed to load {path}: {ex.Message}", ex);
            return default;
        }
    }

    Dictionary<string, List<SpawnCoord>> LoadSpawns(string relativePath) =>
        LoadJson<Dictionary<string, List<SpawnCoord>>>(relativePath) ?? new();

    public string Serialize<T>(T value) => jsonUtil.Serialize(value) ?? "null";

    /// <summary>Locations in OriginalMapList order (the maps MOAR manages).</summary>
    public List<Location> GetManagedLocations()
    {
        var locations = locationTable.GetDictionary();
        var result = new List<Location>();
        foreach (var map in Constants.OriginalMapList)
        {
            // Dictionary keys are C# property names ("Factory4Day"); GetMappedKey
            // translates database ids ("factory4_day") to them.
            var key = locationTable.GetMappedKey(map);
            if (!locations.TryGetValue(key, out var location) || location == null)
            {
                logger.Error($"[MOAR] OH CRAP we have a problem! Missing location: {map}");
                continue;
            }

            result.Add(location);
        }

        return result;
    }

    /// <summary>Sanity check from the old Tests/checkPresets.ts.</summary>
    public void CheckPresetLogic()
    {
        foreach (var key in PresetWeightings.Keys)
        {
            if (!Presets.ContainsKey(key))
            {
                logger.Error(
                    $"[MOAR] No preset found in PresetWeightings.json for preset \"{key}\" in Presets.json"
                );
            }
        }

        var configKeys = MoarConfig.JsonPropertyNames();
        foreach (var (presetName, preset) in Presets)
        {
            foreach (var id in preset.Keys)
            {
                if (!configKeys.Contains(id))
                {
                    logger.Error(
                        $"[MOAR] No associated key found in config.json called \"{id}\" for preset \"{presetName}\" in Presets.json"
                    );
                }
            }
        }
    }

    public Dictionary<string, JsonElement> GetRandomPresetOrCurrentlySelectedPreset()
    {
        if (string.Equals(ForcedPreset, "custom", StringComparison.OrdinalIgnoreCase))
        {
            return new Dictionary<string, JsonElement>();
        }

        if (string.IsNullOrEmpty(ForcedPreset))
        {
            ForcedPreset = "random";
        }

        if (ForcedPreset != "random")
        {
            return Presets.TryGetValue(ForcedPreset, out var forced) ? forced : new();
        }

        var all = new List<string>();
        foreach (var (key, weight) in PresetWeightings)
        {
            for (var i = 0; i < weight; i++)
            {
                all.Add(key);
            }
        }

        if (all.Count == 0)
        {
            CurrentPreset = "";
            return new Dictionary<string, JsonElement>();
        }

        var preset = all[WaveBuilders.RoundJs(Random.Shared.NextDouble() * (all.Count - 1))];
        CurrentPreset = preset;
        return Presets.TryGetValue(preset, out var result) ? result : new();
    }

    public void SetForcedPreset(string preset)
    {
        lock (_lock)
        {
            ForcedPreset = preset;
        }
    }

    public void SetOverrideConfig(Dictionary<string, JsonElement> overrides)
    {
        lock (_lock)
        {
            OverrideConfig = overrides ?? new Dictionary<string, JsonElement>();
        }
    }

    /// <summary>Base config with client overrides applied (no preset).</summary>
    public MoarConfig GetConfigWithOverrides()
    {
        var merged = BaseConfig.Clone();
        merged.ApplyValues(OverrideConfig);
        return merged;
    }

    static string KebabToTitle(string str) =>
        string.Join(
            " ",
            str.Split('-').Select(word =>
                word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..]
            )
        );

    /// <summary>
    /// Rebuilds all custom waves / spawn culling for every map.
    /// Port of buildWaves in Spawning.ts. Safe to call repeatedly: the
    /// post-SetupSpawns location bases are snapshotted on first run and
    /// restored before each rebuild.
    /// </summary>
    public void BuildWaves()
    {
        lock (_lock)
        {
            try
            {
                BuildWavesLocked();
            }
            catch (Exception ex)
            {
                logger.Error($"[MOAR] Failed to build waves: {ex.Message}", ex);
            }
        }
    }

    void BuildWavesLocked()
    {
        if (!Enabled)
        {
            return;
        }

        locationConfig.RogueLighthouseSpawnTimeSettings.WaitTimeSeconds = 60;
        locationConfig.EnableBotTypeLimits = false;
        locationConfig.FitLootIntoContainerAttempts = 1;
        locationConfig.AddCustomBotWavesToMaps = false;
        locationConfig.CustomWaves = new CustomWaves
        {
            Boss = new Dictionary<string, List<BossLocationSpawn>>(),
            Normal = new Dictionary<string, List<Wave>>(),
        };

        var config = BaseConfig.Clone();
        var preset = GetRandomPresetOrCurrentlySelectedPreset();

        foreach (var (key, value) in OverrideConfig)
        {
            config.ApplyValues(new Dictionary<string, JsonElement> { [key] = value });
        }

        foreach (var (key, value) in preset)
        {
            config.ApplyValues(new Dictionary<string, JsonElement> { [key] = value });
        }

        logger.Info(
            "[MOAR] Building waves with preset: "
                + (
                    string.Equals(ForcedPreset, "custom", StringComparison.OrdinalIgnoreCase)
                        ? "custom"
                        : !string.IsNullOrEmpty(ForcedPreset)
                            ? ForcedPreset
                            : CurrentPreset
                )
        );

        var locationList = GetManagedLocations();
        var bases = locationList.Select(l => l.Base).ToList();

        // Snapshot the (post-SetupSpawns) bases on first run, restore on later runs.
        if (_locationsBaseSnapshot == null)
        {
            _locationsBaseSnapshot = bases.Select(b => cloner.Clone(b)!).ToList();
        }
        else
        {
            for (var i = 0; i < locationList.Count; i++)
            {
                // Labyrinth's base is owned by the Enable Labyrinth mod
                // (acidphantasm-enablelabyrinth), whose OnLoad runs after
                // MOAR's first snapshot: it sets Enabled=true and rewrites
                // the exfils. A full snapshot restore would revert those
                // (Enabled=false => the map vanishes from the raid menu,
                // and the client's startup setPreset/setOverrideConfig
                // calls rebuild waves immediately). Keep the live base
                // object and reset only the fields MOAR itself rewrites
                // during a rebuild (spawn points via UpdateSpawnLocations,
                // boss waves via BuildPmcs/smoothing, escape-time overrides).
                if (Constants.ConfigLocations[i] == "labyrinth")
                {
                    var live = locationList[i].Base!;
                    var snapshot = _locationsBaseSnapshot[i];
                    live.SpawnPointParams =
                        cloner.Clone(snapshot.SpawnPointParams) ?? [];
                    live.BossLocationSpawn =
                        cloner.Clone(snapshot.BossLocationSpawn) ?? [];
                    live.EscapeTimeLimit = snapshot.EscapeTimeLimit;
                    live.EscapeTimeLimitCoop = snapshot.EscapeTimeLimitCoop;
                    live.EscapeTimeLimitPVE = snapshot.EscapeTimeLimitPVE;
                    live.ExitAccessTime = snapshot.ExitAccessTime;
                    continue;
                }

                locationList[i].Base = cloner.Clone(_locationsBaseSnapshot[i])!;
                bases[i] = locationList[i].Base;
            }
        }

        // SPT 5.0 dropped PmcConfig.RemoveExistingPmcWaves/CustomPmcWaves and no
        // longer injects SPT's own PMC waves; the map's vanilla PMC waves live in
        // its base BossLocationSpawn and BuildPmcs prepends MOAR's on top.
        // (This matches the 4.1 behavior where MOAR emptied CustomPmcWaves.)

        if (config.StartingPmcs && (!config.RandomSpawns || config.SpawnSmoothing))
        {
            logger.Warning(
                "[MOAR] Starting pmcs turned on, turning off cascade system and smoothing.\n"
            );
            config.SpawnSmoothing = false;
            config.RandomSpawns = true;
        }

        if (Advanced.MarksmanDifficultyChanges)
        {
            MarksmanChanges();
        }

        UpdateSpawnLocations(bases, config);
        WaveBuilders.SetEscapeTimeOverrides(
            bases,
            MapConfig,
            msg => logger.Warning(msg),
            msg => logger.Info(msg),
            config
        );

        BuildBossWaves(config, bases);

        if (config.ZombiesEnabled)
        {
            BuildZombieWaves(config, bases);
        }

        BuildPmcs(config, bases);
        BuildScavMarksmanWaves(config, bases);

        if (config.SpawnSmoothing)
        {
            WaveBuilders.EnforceSmoothing(bases, MapConfig);
        }
    }

    /// <summary>
    /// Picks one random player spawn per map and drops every other player
    /// spawn point, then re-sorts all points by distance from it.
    /// Port of updateSpawnLocations.ts.
    /// </summary>
    void UpdateSpawnLocations(List<LocationBase> bases, MoarConfig config)
    {
        PlayerSpawnByMap = new List<SpawnPointParam?>(new SpawnPointParam?[bases.Count]);

        for (var index = 0; index < bases.Count; index++)
        {
            var mapSpawns = IndexedMapSpawns[index];
            var playerSpawns = mapSpawns.Where(s => s.Type == "player").ToList();
            if (playerSpawns.Count == 0)
            {
                logger.Warning($"[MOAR] No player spawns indexed for {Constants.OriginalMapList[index]}");
                continue;
            }

            var playerSpawn = WaveBuilders.GetRandomInArray(playerSpawns).Point;
            PlayerSpawnByMap[index] = playerSpawn;

            var pos = playerSpawn.Position;
            var sorted = SpawnZoneUtils.GetSortedIndexedSpawnList(
                mapSpawns,
                pos.X,
                pos.Y,
                pos.Z,
                debug: config.Debug,
                log: m => logger.Info(m)
            );

            var possibleSpawnList = new List<IndexedSpawn>();
            foreach (var point in sorted)
            {
                if (
                    possibleSpawnList.Count < Advanced.SpawnpointAreaTarget
                    && point.Type == "player"
                )
                {
                    if (point.Point.ColliderParams?.Properties != null)
                    {
                        point.Point.ColliderParams.Properties.Radius = 1;
                    }

                    possibleSpawnList.Add(point);
                }
            }

            bases[index].SpawnPointParams =
            [
                .. possibleSpawnList.Select(s => s.Point),
                .. sorted.Where(s => s.Type != "player").Select(s => s.Point),
            ];
        }
    }

    public BotType? GetBotType(string type)
    {
        if (botTable.Types.TryGetValue(type, out var botType) && botType != null)
        {
            return botType;
        }

        foreach (var (key, value) in botTable.Types)
        {
            if (string.Equals(key, type, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    public static string KebabToTitlePublic(string str) => KebabToTitle(str);

    // Injected services, exposed to the partial-class builder files and the router.
    protected LocationTable LocationTable => locationTable;
    protected BotTable BotTable => botTable;
    protected BotConfig BotCfg => botConfig;
    public ISptLogger<MoarService> Logger => logger;

    /// <summary>Preset list for /moar/getPresets (same order as the old TS route).</summary>
    public List<Routes.PresetDto> GetPresetList()
    {
        var result = PresetWeightings.Keys.Select(preset => new Routes.PresetDto
        {
            Name = KebabToTitle(preset),
            Label = preset,
        }).ToList();
        result.Add(new Routes.PresetDto { Name = "Random", Label = "random" });
        result.Add(new Routes.PresetDto { Name = "Custom", Label = "custom" });
        return result;
    }
}
