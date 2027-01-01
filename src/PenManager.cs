using System;
using System.Collections.Generic;
using System.Text.Json;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.API.MathTools;

namespace AnimalPens;

public sealed class PenManager
{
    private readonly ICoreServerAPI api;
    private readonly Dictionary<string, BlockEntityPenMarker> markers = new();
    private readonly Dictionary<long, Assignment> animals = new();
    public sealed class Assignment
    {
        public string PenId = "";
        public double X, Y, Z;
        public string EntityCode = "";
    }

    private const string SaveKey = "animalpens-assignments-v1";
    private static readonly JsonSerializerOptions JsonOptions = new() { IncludeFields = true };

    public PenManager(ICoreServerAPI api)
    {
        this.api = api;
        api.Event.SaveGameLoaded += Load;
        api.Event.GameWorldSave += Save;
        api.Event.OnEntityLoaded += OnEntityLoaded;
        api.Event.OnEntitySpawn += OnEntityLoaded;
        api.Event.OnEntityDeath += OnEntityDeath;
    }

    private void Load()
    {
        var bytes = api.WorldManager.SaveGame.GetData(SaveKey);
        if (bytes == null || bytes.Length == 0) return;
        try
        {
            var records = JsonSerializer.Deserialize<Dictionary<long, Assignment>>(bytes, JsonOptions);
            if (records == null) return;
            animals.Clear();
            foreach (var record in records) animals[record.Key] = record.Value;
        }
        catch (Exception ex) { api.Logger.Error("Animal Pens registry load failed: {0}", ex); }
    }

    private void Save()
    {
        api.WorldManager.SaveGame.StoreData(SaveKey, JsonSerializer.SerializeToUtf8Bytes(animals, JsonOptions));
    }

    private void OnEntityDeath(Entity entity, DamageSource source)
    {
        animals.Remove(entity.EntityId);
    }

    private readonly HashSet<long> pendingRestore = new();

    private void OnEntityLoaded(Entity entity)
    {
        if (animals.ContainsKey(entity.EntityId)) pendingRestore.Add(entity.EntityId);
    }


    public void Register(BlockEntityPenMarker marker)
    {
        if (!string.IsNullOrEmpty(marker.PenId)) markers[marker.PenId] = marker;
    }

    public void Unregister(BlockEntityPenMarker marker, bool removed)
    {
        markers.Remove(marker.PenId);
        if (!removed) return;
        foreach (var id in new List<long>(animals.Keys))
            if (animals[id].PenId == marker.PenId) animals.Remove(id);
    }

    public int Count(string penId)
    {
        int count = 0;
        foreach (var assignment in animals.Values) if (assignment.PenId == penId) count++;
        return count;
    }

    public void Tick(float dt)
    {
        foreach (var pair in new List<KeyValuePair<long, Assignment>>(animals))
        {
            var entity = api.World.GetEntityById(pair.Key);
            if (entity == null) continue;
            if (!entity.Alive) { animals.Remove(pair.Key); continue; }
            var assignment = pair.Value;
            if (!markers.TryGetValue(assignment.PenId, out var marker)) continue;
            var geometry = marker.Geometry;
            if (geometry == null) continue;
            if (!pendingRestore.Contains(pair.Key) && geometry.Contains(entity.ServerPos.X, entity.ServerPos.Z))
            {
                SavePosition(assignment, entity);
                continue;
            }
            if (!marker.Active) { pendingRestore.Remove(pair.Key); if (!geometry.Contains(entity.ServerPos.X, entity.ServerPos.Z)) animals.Remove(pair.Key); continue; }
            if (!geometry.Contains(assignment.X, assignment.Z)) continue;
            var pos = marker.Pos.Copy();
            pos.X = (int)Math.Floor(assignment.X);
            pos.Y = (int)Math.Floor(assignment.Y);
            pos.Z = (int)Math.Floor(assignment.Z);
            if (api.World.BlockAccessor.GetChunkAtBlockPos(pos) == null) continue;
            if (api.World.BlockAccessor.GetBlock(pos).GetCollisionBoxes(api.World.BlockAccessor, pos) is { Length: > 0 }) continue;
            pendingRestore.Remove(pair.Key);
            entity.TeleportToDouble(assignment.X, assignment.Y, assignment.Z);
            entity.ServerPos.Motion.Set(0, 0, 0);
        }

        foreach (var marker in markers.Values)
        {
            var geometry = marker.Geometry;
            if (!marker.Active || geometry == null) continue;
            var center = new Vec3d(marker.Pos.X + 0.5, marker.Pos.Y + 0.5, marker.Pos.Z + 0.5);
            var nearby = api.World.GetEntitiesAround(center, 22, 4, e => e is EntityAgent && e is not EntityPlayer && e.Alive);
            foreach (var entity in nearby)
            {
                if (animals.ContainsKey(entity.EntityId) || !geometry.Contains(entity.ServerPos.X, entity.ServerPos.Z)) continue;
                // Require a creature with an AI task configuration; exclude explicitly non-creature agents.
                if (entity.Properties.Server?.Behaviors == null) continue;
                bool hasAi = false;
                foreach (var behavior in entity.Properties.Server.Behaviors)
                    if (behavior.Code == "taskai") { hasAi = true; break; }
                if (!hasAi) continue;
                var assignment = new Assignment { PenId = marker.PenId, EntityCode = entity.Code.ToString() };
                SavePosition(assignment, entity);
                animals.Add(entity.EntityId, assignment);
            }
        }
    }

    private static void SavePosition(Assignment assignment, Entity entity)
    {
        assignment.X = entity.ServerPos.X;
        assignment.Y = entity.ServerPos.Y;
        assignment.Z = entity.ServerPos.Z;
    }
}
