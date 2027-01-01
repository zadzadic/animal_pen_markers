using Vintagestory.API.MathTools;
using HarmonyLib;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace AnimalPens;

public sealed class AnimalPensSystem : ModSystem
{
    public PenManager? Manager { get; private set; }
    private Harmony? harmony;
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
        var multiply = AccessTools.TypeByName("Vintagestory.GameContent.EntityBehaviorMultiply");
        var newborn = multiply == null ? null : AccessTools.Method(multiply, "SpawnNewborn");
        if (newborn != null) harmony.Patch(newborn, postfix: new HarmonyMethod(typeof(AnimalPensSystem), nameof(Newborn)));
        else api.Logger.Warning("Animal Pens: newborn hook unavailable.");
        var traverser = AccessTools.TypeByName("Vintagestory.Essentials.WaypointsTraverser");
        if (traverser != null)
        {
            foreach (var name in new[] { "AfterFoundPath", "HandleNoPath", "WalkTowards", "FollowRoute" })
            {
                var target = AccessTools.Method(traverser, name);
                if (target == null) { api.Logger.Warning("Animal Pens: navigation hook missing: {0}", name); continue; }
                var prefix = name == "AfterFoundPath" ? nameof(ValidatePath) : name == "HandleNoPath" ? nameof(PreventFallback) : name == "FollowRoute" ? nameof(ValidateRoute) : nameof(ValidateTarget);
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(AnimalPensSystem), prefix));
            }
        }
        else api.Logger.Warning("Animal Pens: waypoint traverser unavailable.");
        api.Logger.Notification("Animal Pens: Pen Marker loaded.");
    }
    public static bool AllowDespawnTick(EntityBehavior __instance)
    {
        var entity = __instance.entity;
        if (!entity.Alive || entity.World.Side != EnumAppSide.Server) return true;
        return entity.Api.ModLoader.GetModSystem<AnimalPensSystem>().Manager?.ProtectFromDespawn(entity.EntityId) != true;
    }

    public static void Newborn(Entity? foster, Entity? __result)
    {
        if (foster != null && __result != null)
            foster.Api.ModLoader.GetModSystem<AnimalPensSystem>().Manager?.RegisterOffspring(foster, __result);
    }

    private static PenGeometry? Geometry(object traverser)
    {
        var entity = Traverse.Create(traverser).Field("entity").GetValue<Entity>();
        return entity?.Api.ModLoader.GetModSystem<AnimalPensSystem>().Manager?.NavigationGeometry(entity);
    }

    private static bool Inside(PenGeometry geometry, Vec3d? point)
        => point == null || geometry.Contains(point.X, point.Z);

    private static bool RouteInside(PenGeometry geometry, IEnumerable<Vec3d>? route)
        => route == null || route.All(p => Inside(geometry, p));

    private static void Stop(object traverser)
        => AccessTools.Method(traverser.GetType(), "Stop").Invoke(traverser, null);

    public static bool ValidatePath(object __instance, ref bool __result)
    {
        var geometry = Geometry(__instance);
        if (geometry == null) return true;
        var t = Traverse.Create(__instance);
        var task = t.Field("asyncSearchObject").GetValue();
        var route = task == null ? t.Field("newWaypoints").GetValue<List<Vec3d>>() :
            Traverse.Create(task).Field("waypoints").GetValue<List<Vec3d>>();
        if (Inside(geometry, t.Field("desiredTarget").GetValue<Vec3d>()) && RouteInside(geometry, route)) return true;
        Stop(__instance);
        __result = false;
        return false;
    }

    public static bool PreventFallback(object __instance)
    {
        if (Geometry(__instance) == null) return true;
        Stop(__instance);
        return false;
    }

    public static bool ValidateTarget(object __instance, Vec3d? target, ref bool __result)
    {
        var geometry = Geometry(__instance);
        if (geometry == null || Inside(geometry, target)) return true;
        Stop(__instance);
        __result = false;
        return false;
    }

    public static bool ValidateRoute(object __instance, List<Vec3d> swoopPath)
    {
        var geometry = Geometry(__instance);
        if (geometry == null || RouteInside(geometry, swoopPath)) return true;
        Stop(__instance);
        return false;
    }

    public override void Dispose()
    {
        harmony?.UnpatchAll("animalpens.despawn");
        Manager = null;
        base.Dispose();
    }
}
