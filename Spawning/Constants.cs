using SPTarkov.Server.Core.Models.Eft.Common;

namespace DewardianDev.MOAR.Spawning;

/// <summary>
/// Direct port of the old constants.ts. The index alignment between
/// <see cref="ConfigLocations"/>, <see cref="OriginalMapList"/> and
/// <see cref="DefaultEscapeTimes"/> is load-bearing (the old JS code relied
/// on Object.keys() ordering); here every lookup is by explicit key/index.
/// </summary>
public static class Constants
{
    /// <summary>Keys used in mapConfig.json / bossConfig.json, by map index.</summary>
    public static readonly string[] ConfigLocations =
    [
        "customs",
        "factoryDay",
        "factoryNight",
        "interchange",
        "laboratory",
        "lighthouse",
        "rezervbase",
        "shoreline",
        "tarkovstreets",
        "woods",
        "gzLow",
        "gzHigh",
        // Labyrinth (13th, appended last so index alignment with the other
        // maps is preserved if it is ever missing from the location table).
        // MOAR only adds PMC spawn points/waves here; its curated boss
        // arena (boss waves, caps, hostility) is left vanilla — see the
        // skip guards in BuildBossWaves / BuildWaves.
        "labyrinth",
    ];

    /// <summary>Location ids in the database (LocationTable keys), by map index.</summary>
    public static readonly string[] OriginalMapList =
    [
        "bigmap",
        "factory4_day",
        "factory4_night",
        "interchange",
        "laboratory",
        "lighthouse",
        "rezervbase",
        "shoreline",
        "tarkovstreets",
        "woods",
        "sandbox",
        "sandbox_high",
        "labyrinth",
    ];

    /// <summary>Vanilla escape time limit (minutes) per map, by config key.</summary>
    public static readonly Dictionary<string, double> DefaultEscapeTimes = new()
    {
        ["customs"] = 40,
        ["factoryDay"] = 20,
        ["factoryNight"] = 25,
        ["interchange"] = 40,
        ["laboratory"] = 35,
        ["lighthouse"] = 40,
        ["rezervbase"] = 40,
        ["shoreline"] = 45,
        ["tarkovstreets"] = 50,
        ["woods"] = 40,
        ["gzLow"] = 35,
        ["gzHigh"] = 35,
        ["labyrinth"] = 40,
    };

    /// <summary>Boss-area spawn zones forced into the boss bucket during classification.</summary>
    public static readonly HashSet<string> BossZoneList =
    [
        "Zone_Blockpost",
        "Zone_RoofRocks",
        "Zone_RoofContainers",
        "Zone_RoofBeach",
        "Zone_TreatmentRocks",
        "Zone_TreatmentBeach",
        "Zone_Hellicopter",
        "Zone_Island",
        "BotZoneGate1",
        "BotZoneGate2",
        "BotZoneBasement",
    ];

    /// <summary>BossName values stripped from the vanilla pool (replaced by MOAR waves).</summary>
    public static readonly HashSet<string> BossesToRemoveFromPool =
    [
        "assault",
        "pmcBEAR",
        "pmcUSEC",
        "infectedAssault",
        "infectedTagilla",
        "infectedLaborant",
        "infectedCivil",
    ];

    /// <summary>The "main" bosses eligible for invasions / chance buffs.</summary>
    public static readonly string[] MainBossNameList =
    [
        "bossKojaniy",
        "bossGluhar",
        "bossSanitar",
        "bossKilla",
        "bossTagilla",
        "bossKnight",
        "bossBoar",
        "bossKolontay",
        "bossPartisan",
        "bossBully",
    ];

    public static readonly string[] ZombieTypes = ["infectedassault", "infectedpmc", "infectedlaborant", "infectedcivil"];

    public static readonly string[] ZombieTypesCaps = ["infectedAssault", "infectedPmc", "infectedLaborant", "infectedCivil"];

    /// <summary>Set on every map's BotLocationModifier: makes PMCs hostile to everything.</summary>
    public static List<AdditionalHostilitySettings> DefaultHostility() =>
    [
        new()
        {
            AlwaysEnemies =
            [
                "bossTest",
                "followerTest",
                "bossKilla",
                "bossKojaniy",
                "followerKojaniy",
                "cursedAssault",
                "bossGluhar",
                "followerGluharAssault",
                "followerGluharSecurity",
                "followerGluharScout",
                "followerGluharSnipe",
                "followerSanitar",
                "bossSanitar",
                "test",
                "assaultGroup",
                "sectantWarrior",
                "sectantPriest",
                "bossTagilla",
                "followerTagilla",
                "bossKnight",
                "followerBigPipe",
                "followerBirdEye",
                "bossBoar",
                "followerBoar",
                "arenaFighter",
                "arenaFighterEvent",
                "bossBoarSniper",
                "crazyAssaultEvent",
                "sectactPriestEvent",
                "followerBoarClose1",
                "followerBoarClose2",
                "bossKolontay",
                "followerKolontayAssault",
                "followerKolontaySecurity",
                "bossPartisan",
                "spiritWinter",
                "spiritSpring",
                "peacemaker",
                "skier",
                "assault",
                "marksman",
                "pmcUSEC",
                "exUsec",
                "pmcBot",
                "bossBully",
            ],
            AlwaysFriends = ["bossZryachiy", "followerZryachiy", "peacefullZryachiyEvent", "ravangeZryachiyEvent", "gifter"],
            BearEnemyChance = 100,
            BearPlayerBehaviour = "AlwaysEnemies",
            BotRole = "pmcBEAR",
            ChancedEnemies = [],
            Neutral = ["shooterBTR"],
            SavagePlayerBehaviour = "AlwaysEnemies",
            UsecEnemyChance = 100,
            UsecPlayerBehaviour = "AlwaysEnemies",
            Warn = ["sectactPriestEvent"],
        },
        new()
        {
            AlwaysEnemies =
            [
                "bossTest",
                "followerTest",
                "bossKilla",
                "bossKojaniy",
                "followerKojaniy",
                "cursedAssault",
                "bossGluhar",
                "followerGluharAssault",
                "followerGluharSecurity",
                "followerGluharScout",
                "followerGluharSnipe",
                "followerSanitar",
                "bossSanitar",
                "test",
                "assaultGroup",
                "sectantWarrior",
                "sectantPriest",
                "bossTagilla",
                "followerTagilla",
                "bossKnight",
                "followerBigPipe",
                "followerBirdEye",
                "bossBoar",
                "followerBoar",
                "arenaFighter",
                "arenaFighterEvent",
                "bossBoarSniper",
                "crazyAssaultEvent",
                "sectactPriestEvent",
                "followerBoarClose1",
                "followerBoarClose2",
                "bossKolontay",
                "followerKolontayAssault",
                "followerKolontaySecurity",
                "bossPartisan",
                "spiritWinter",
                "spiritSpring",
                "peacemaker",
                "skier",
                "assault",
                "marksman",
                "pmcBEAR",
                "exUsec",
                "pmcBot",
                "bossBully",
            ],
            AlwaysFriends = ["bossZryachiy", "followerZryachiy", "peacefullZryachiyEvent", "ravangeZryachiyEvent", "gifter"],
            BearEnemyChance = 100,
            BearPlayerBehaviour = "AlwaysEnemies",
            BotRole = "pmcUSEC",
            ChancedEnemies = [],
            Neutral = ["shooterBTR"],
            SavagePlayerBehaviour = "AlwaysEnemies",
            UsecEnemyChance = 100,
            UsecPlayerBehaviour = "AlwaysEnemies",
            Warn = ["sectactPriestEvent"],
        },
    ];
}
