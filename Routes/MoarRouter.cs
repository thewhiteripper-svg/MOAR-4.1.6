using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Utils;
using DewardianDev.MOAR.Config;

namespace DewardianDev.MOAR.Routes;

/// <summary>
/// Port of src/Routes/routes.ts. URL paths and response bodies are unchanged
/// so the existing BepInEx client keeps working:
/// bare strings for labels ("random", "success", ...), raw JSON for configs
/// and {"data":[...]} for the preset list.
///
/// Routers+1 puts us after SPT's own handlers, so /client/match/local/end
/// still runs the game's raid-end logic first; we then rebuild waves for
/// the next raid and pass the original output through untouched.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.Routers + 1)]
public class MoarRouter(JsonUtil jsonUtil, MoarService moar)
    : StaticRouter(
        jsonUtil,
        [
            new RouteAction<AddSpawnRequest>(
                "/moar/addBotSpawn",
                (url, info, sessionId, output, ct) =>
                {
                    SpawnStore.UpdateBotSpawn(
                        moar.ModFolder,
                        info.Map,
                        info.Position,
                        info.Type,
                        moar.Logger
                    );
                    return new ValueTask<string>("success");
                }
            ),
            new RouteAction<AddSpawnRequest>(
                "/moar/deleteBotSpawn",
                (url, info, sessionId, output, ct) =>
                {
                    SpawnStore.DeleteBotSpawn(
                        moar.ModFolder,
                        info.Map,
                        info.Position,
                        info.Type,
                        moar.Logger
                    );
                    return new ValueTask<string>("success");
                }
            ),
            new RouteAction<EmptyRequestData>(
                "/client/match/local/end",
                (url, info, sessionId, output, ct) =>
                {
                    moar.BuildWaves();
                    return new ValueTask<string>(output ?? "");
                }
            ),
            new RouteAction<EmptyRequestData>(
                "/moar/currentPreset",
                (url, info, sessionId, output, ct) =>
                    new ValueTask<string>(moar.ForcedPreset ?? "random")
            ),
            new RouteAction<EmptyRequestData>(
                "/moar/announcePreset",
                (url, info, sessionId, output, ct) =>
                    new ValueTask<string>(
                        string.Equals(moar.ForcedPreset, "random", StringComparison.OrdinalIgnoreCase)
                            ? moar.CurrentPreset
                            : moar.ForcedPreset ?? moar.CurrentPreset
                    )
            ),
            new RouteAction<EmptyRequestData>(
                "/moar/getDefaultConfig",
                (url, info, sessionId, output, ct) =>
                    new ValueTask<string>(moar.Serialize(moar.BaseConfig))
            ),
            new RouteAction<EmptyRequestData>(
                "/moar/getServerConfigWithOverrides",
                (url, info, sessionId, output, ct) =>
                    new ValueTask<string>(moar.Serialize(moar.GetConfigWithOverrides()))
            ),
            new RouteAction<EmptyRequestData>(
                "/moar/getPresets",
                (url, info, sessionId, output, ct) =>
                    new ValueTask<string>(moar.Serialize(new PresetListResponse { Data = moar.GetPresetList() }))
            ),
            new RouteAction<OverrideConfigRequest>(
                "/moar/setOverrideConfig",
                (url, info, sessionId, output, ct) =>
                {
                    moar.SetOverrideConfig(info.Values ?? new Dictionary<string, JsonElement>());
                    moar.BuildWaves();
                    return new ValueTask<string>("Success");
                }
            ),
            new RouteAction<SetPresetRequest>(
                "/moar/setPreset",
                (url, info, sessionId, output, ct) =>
                {
                    moar.SetForcedPreset(info.Preset);
                    moar.BuildWaves();
                    return new ValueTask<string>(
                        $"Current Preset: {MoarService.KebabToTitlePublic(moar.ForcedPreset ?? "Random")}"
                    );
                }
            ),
        ]
    );

public record AddSpawnRequest : IRequestData
{
    [JsonPropertyName("map")]
    public string Map { get; set; } = "";

    [JsonPropertyName("position")]
    public Vector3 Position { get; set; }

    [JsonPropertyName("type")]
    public string Type { get; set; } = "";
}

public record SetPresetRequest : IRequestData
{
    [JsonPropertyName("Preset")]
    public string Preset { get; set; } = "random";
}

/// <summary>Captures every client-sent config field by name (partial-merge semantics).</summary>
public record OverrideConfigRequest : IRequestData
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Values { get; set; }
}

public class PresetListResponse
{
    [JsonPropertyName("data")]
    public List<PresetDto> Data { get; set; } = [];
}

public class PresetDto
{
    [JsonPropertyName("Name")]
    public required string Name { get; set; }

    [JsonPropertyName("Label")]
    public required string Label { get; set; }
}
