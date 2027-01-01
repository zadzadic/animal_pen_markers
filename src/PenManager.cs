using System;
using System.Collections.Generic;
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
    private sealed class Assignment
    {
        public string PenId = "";
        public double X, Y, Z;
    }

    public PenManager(ICoreServerAPI api) { this.api = api; }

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
            if (geometry.Contains(entity.ServerPos.X, entity.ServerPos.Z))
            {
                SavePosition(assignment, entity);
                continue;
            }
            if (!marker.Active) { animals.Remove(pair.Key); continue; }
            if (!geometry.Contains(assignment.X, assignment.Z)) continue;
            var pos = marker.Pos.Copy();
            pos.X = (int)Math.Floor(assignment.X);
            pos.Y = (int)Math.Floor(assignment.Y);
            pos.Z = (int)Math.Floor(assignment.Z);
            if (api.World.BlockAccessor.GetChunkAtBlockPos(pos) == null) continue;
            if (api.World.BlockAccessor.GetBlock(pos).GetCollisionBoxes(api.World.BlockAccessor, pos) is { Length: > 0 }) continue;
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
                var assignment = new Assignment { PenId = marker.PenId };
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
