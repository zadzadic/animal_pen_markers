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
    public sealed class PenRecord
    {
        public string PenId = "";
        public int X, Y, Z;
        public bool Active;
        public PenGeometry? Geometry;
        public string Status = "Unscanned";
        public BlockPos Pos => new BlockPos(X, Y, Z);
    }
    private readonly Dictionary<string, PenRecord> pens = new();
    private const string PenKey = "animalpens-geometry-v1";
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
        api.Event.OnEntityDespawn += OnEntityDespawn;
        api.Event.DidBreakBlock += (player, oldId, sel) => { if (player != null) Changed(sel.Position, false); };
        api.Event.DidPlaceBlock += (player, oldId, sel, stack) => { if (player != null) Changed(sel.Position, true); };
    }

    private void Load()
    {
        var penBytes = api.WorldManager.SaveGame.GetData(PenKey);
        if (penBytes != null && penBytes.Length > 0)
        {
            try {
                var saved = JsonSerializer.Deserialize<Dictionary<string, PenRecord>>(penBytes, JsonOptions);
                if (saved != null) foreach (var pair in saved) pens[pair.Key] = pair.Value;
            } catch (Exception ex) { api.Logger.Error("Animal Pens geometry load failed: {0}", ex); }
        }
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
        foreach (var pair in animals)
        {
            var entity = api.World.GetEntityById(pair.Key);
            if (entity != null) RecordPosition(entity);
        }
        api.WorldManager.SaveGame.StoreData(PenKey, JsonSerializer.SerializeToUtf8Bytes(pens, JsonOptions));
        api.WorldManager.SaveGame.StoreData(SaveKey, JsonSerializer.SerializeToUtf8Bytes(animals, JsonOptions));
    }

    private void OnEntityDeath(Entity entity, DamageSource source)
    {
        if (animals.Remove(entity.EntityId, out var assignment) && pens.TryGetValue(assignment.PenId, out var pen)) Sync(pen);
        pendingRestore.Remove(entity.EntityId);
    }

    private readonly HashSet<long> pendingRestore = new();

    private void OnEntityLoaded(Entity entity)
    {
        if (!animals.TryGetValue(entity.EntityId, out var assignment)) return;
        pendingRestore.Add(entity.EntityId);
        if (pens.TryGetValue(assignment.PenId, out var marker) && marker.Active && marker.Geometry != null)
            Restore(entity, assignment, marker);
    }


    public void Register(BlockEntityPenMarker marker)
    {
        if (string.IsNullOrEmpty(marker.PenId)) return;
        markers[marker.PenId] = marker;
        if (!pens.TryGetValue(marker.PenId, out var pen))
        {
            pen = new PenRecord { PenId = marker.PenId, X = marker.Pos.X, Y = marker.Pos.Y, Z = marker.Pos.Z, Active = marker.Active };
            pens[pen.PenId] = pen;
            Scan(pen);
            Discover(pen);
        }
        Sync(pen);
    }

    public void SetActive(BlockEntityPenMarker marker)
    {
        if (!pens.TryGetValue(marker.PenId, out var pen)) return;
        pen.Active = marker.Active;
        if (pen.Active) { Scan(pen); Discover(pen); }
        else foreach (var id in new List<long>(animals.Keys))
            if (animals[id].PenId == pen.PenId) { animals.Remove(id); pendingRestore.Remove(id); }
        Sync(pen);
    }

    private void Scan(PenRecord pen)
    {
        var geometry = PenGeometry.Scan(api.World.BlockAccessor, pen.Pos);
        pen.Status = geometry.Status;
        if (geometry.Status != "Waiting for chunks") pen.Geometry = geometry.Valid ? geometry : null;
    }

    private void Changed(BlockPos pos, bool placed)
    {
        foreach (var pen in pens.Values)
        {
            if (pos.Y != pen.Y) continue;
            bool boundary = pen.Geometry?.Boundary.Contains((pos.X, pos.Z)) == true;
            bool nearby = Math.Abs(pos.X - pen.X) <= 15 && Math.Abs(pos.Z - pen.Z) <= 15;
            if (!boundary && !(placed && pen.Geometry == null && nearby)) continue;
            Scan(pen);
            Discover(pen);
            Sync(pen);
        }
    }

    private void Sync(PenRecord pen)
    {
        if (markers.TryGetValue(pen.PenId, out var marker))
            marker.UpdateDisplay(pen.Active, pen.Status, pen.Geometry, Count(pen.PenId));
    }

    public void Unregister(BlockEntityPenMarker marker, bool removed)
    {
        markers.Remove(marker.PenId);
        if (!removed) return;
        pens.Remove(marker.PenId);
        foreach (var id in new List<long>(animals.Keys))
            if (animals[id].PenId == marker.PenId) animals.Remove(id);
    }

    public int Count(string penId)
    {
        int count = 0;
        foreach (var assignment in animals.Values) if (assignment.PenId == penId) count++;
        return count;
    }

    private void Discover(PenRecord pen)
    {
        if (!pen.Active || pen.Geometry == null) return;
        var center = new Vec3d(pen.X + 0.5, pen.Y + 0.5, pen.Z + 0.5);
        foreach (var entity in api.World.GetEntitiesAround(center, 22, 4, e => e is EntityAgent && e is not EntityPlayer && e.Alive))
            if (pen.Geometry.Contains(entity.Pos.X, entity.Pos.Z)) Assign(entity, pen);
    }

    private void Assign(Entity entity, PenRecord pen)
    {
        if (animals.ContainsKey(entity.EntityId)) return;
        var assignment = new Assignment { PenId = pen.PenId, EntityCode = entity.Code.ToString() };
        SavePosition(assignment, entity);
        animals.Add(entity.EntityId, assignment);
        Sync(pen);
    }

    public void RegisterOffspring(Entity parent, Entity child)
    {
        if (animals.TryGetValue(parent.EntityId, out var assignment) &&
            pens.TryGetValue(assignment.PenId, out var pen) && pen.Active)
            Assign(child, pen);
    }

    public PenGeometry? NavigationGeometry(Entity entity)
        => animals.TryGetValue(entity.EntityId, out var assignment)
        && pens.TryGetValue(assignment.PenId, out var pen) && pen.Active ? pen.Geometry : null;

    private void RecordPosition(Entity entity)
    {
        if (animals.TryGetValue(entity.EntityId, out var assignment) &&
            NavigationGeometry(entity)?.Contains(entity.Pos.X, entity.Pos.Z) == true)
            SavePosition(assignment, entity);
    }

    private void OnEntityDespawn(Entity entity, EntityDespawnData reason)
    {
        if (reason.Reason == EnumDespawnReason.Unload) RecordPosition(entity);
    }

    public bool IsRegistered(long entityId) => animals.ContainsKey(entityId);

    public bool ProtectFromDespawn(long entityId)
        => animals.TryGetValue(entityId, out var assignment)
        && pens.TryGetValue(assignment.PenId, out var pen)
        && pen.Active && pen.Geometry != null;

    private bool Restore(Entity entity, Assignment assignment, PenRecord marker)
    {
        var geometry = marker.Geometry;
        if (geometry == null) return false;
        if (geometry.Contains(assignment.X, assignment.Z) &&
            CanPlace(entity, marker, assignment.X, assignment.Y, assignment.Z))
        {
            Move(entity, assignment.X, assignment.Y, assignment.Z);
            return true;
        }

        var cells = new List<(int X, int Z)>(geometry.Interior);
        cells.Sort((a, b) => Distance(a, assignment).CompareTo(Distance(b, assignment)));
        foreach (var cell in cells)
        {
            foreach (int dy in new[] { 0, 1, -1, 2, -2 })
            {
                double x = cell.X + 0.5, y = geometry.Y + dy, z = cell.Z + 0.5;
                if (!CanPlace(entity, marker, x, y, z)) continue;
                assignment.X = x; assignment.Y = y; assignment.Z = z;
                Move(entity, x, y, z);
                return true;
            }
        }
        pendingRestore.Add(entity.EntityId);
        return false;
    }

    private static double Distance((int X, int Z) cell, Assignment a)
        => Math.Pow(cell.X + 0.5 - a.X, 2) + Math.Pow(cell.Z + 0.5 - a.Z, 2);

    private void Move(Entity entity, double x, double y, double z)
    {
        pendingRestore.Remove(entity.EntityId);
        entity.TeleportToDouble(x, y, z);
        entity.Pos.Motion.Set(0, 0, 0);
    }

    private bool CanPlace(Entity entity, PenRecord marker, double x, double y, double z)
    {
        var box = entity.CollisionBox;
        var blocks = api.World.BlockAccessor;
        var pos = marker.Pos.Copy();
        double minX = x + box.X1, maxX = x + box.X2;
        double minY = y + box.Y1, maxY = y + box.Y2;
        double minZ = z + box.Z1, maxZ = z + box.Z2;
        const double epsilon = 0.00001;
        for (int bx = (int)Math.Floor(minX); bx <= (int)Math.Floor(maxX - epsilon); bx++)
        for (int by = (int)Math.Floor(minY); by <= (int)Math.Floor(maxY - epsilon); by++)
        for (int bz = (int)Math.Floor(minZ); bz <= (int)Math.Floor(maxZ - epsilon); bz++)
        {
            pos.X = bx; pos.Y = by; pos.Z = bz;
            if (blocks.GetChunkAtBlockPos(pos) == null) return false;
            var collisions = blocks.GetBlock(pos).GetCollisionBoxes(blocks, pos);
            if (collisions == null) continue;
            foreach (var c in collisions)
                if (minX < bx+c.X2 && maxX > bx+c.X1 &&
                    minY < by+c.Y2 && maxY > by+c.Y1 &&
                    minZ < bz+c.Z2 && maxZ > bz+c.Z1) return false;
        }
        return true;
    }

    private static void SavePosition(Assignment assignment, Entity entity)
    {
        assignment.X = entity.Pos.X;
        assignment.Y = entity.Pos.Y;
        assignment.Z = entity.Pos.Z;
    }
}
