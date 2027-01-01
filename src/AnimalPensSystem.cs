using HarmonyLib;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace AnimalPens;

public sealed class AnimalPensSystem : ModSystem
{
    public PenManager? Manager { get; private set; }
    private Harmony? harmony;
    private long tickId;
    private ICoreServerAPI? server;

    public override void Start(ICoreAPI api)
    {
        api.RegisterBlockClass("BlockPenMarker", typeof(BlockPenMarker));
        api.RegisterBlockEntityClass("PenMarker", typeof(BlockEntityPenMarker));
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = api;
        Manager = new PenManager(api);
        harmony = new Harmony("animalpens.despawn");
        var type = AccessTools.TypeByName("Vintagestory.GameContent.EntityBehaviorDespawn");
        var method = type == null ? null : AccessTools.Method(type, "OnGameTick", new[] { typeof(float) });
        if (method != null)
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(AnimalPensSystem), nameof(AllowDespawnTick)));
        else
            api.Logger.Warning("Animal Pens: timed despawn behavior not found; despawn protection unavailable.");
        tickId = api.Event.RegisterGameTickListener(Manager.Tick, 250);
        api.Logger.Notification("Animal Pens: Pen Marker loaded.");
    }
    public static bool AllowDespawnTick(EntityBehavior __instance)
    {
        var entity = __instance.entity;
        if (!entity.Alive || entity.World.Side != EnumAppSide.Server) return true;
        return entity.Api.ModLoader.GetModSystem<AnimalPensSystem>().Manager?.ProtectFromDespawn(entity.EntityId) != true;
    }

    public override void Dispose()
    {
        if (server != null) server.Event.UnregisterGameTickListener(tickId);
        harmony?.UnpatchAll("animalpens.despawn");
        Manager = null;
        base.Dispose();
    }
}
