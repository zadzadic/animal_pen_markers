using System;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AnimalPens;

public sealed class BlockEntityPenMarker : BlockEntity
{
    public string PenId { get; private set; } = "";
    public bool Active { get; private set; } = true;
    private PenManager? Manager => Api?.ModLoader.GetModSystem<AnimalPensSystem>().Manager;
    public PenGeometry? Geometry { get; private set; }
    public string ScanStatus { get; private set; } = "Unscanned";
    public int RegisteredAnimals { get; private set; }
    public int Area { get; private set; }
    public int Width { get; private set; }
    public int Length { get; private set; }

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side == EnumAppSide.Server && string.IsNullOrEmpty(PenId))
        {
            PenId = Guid.NewGuid().ToString("N");
            MarkDirty(true);
        }
        if (api.Side == EnumAppSide.Server)
        {
            Manager?.Register(this);
        }
    }

    public void UpdateDisplay(bool active, string status, PenGeometry? geometry, int count)
    {
        Active = active;
        Geometry = geometry;
        int area = geometry?.Interior.Count ?? 0;
        int width = geometry?.Width ?? 0;
        int length = geometry?.Length ?? 0;
        if (ScanStatus == status && Area == area && Width == width && Length == length && RegisteredAnimals == count) return;
        RegisteredAnimals = count;
        ScanStatus = status;
        Area = area;
        Width = width;
        Length = length;
        MarkDirty(true);
    }

    public override void OnBlockUnloaded()
    {
        Manager?.Unregister(this, false);
        base.OnBlockUnloaded();
    }

    public override void OnBlockRemoved()
    {
        Manager?.Unregister(this, true);
        base.OnBlockRemoved();
    }

    public void Toggle()
    {
        if (Api.Side != EnumAppSide.Server) return;
        Active = !Active;
        Manager?.SetActive(this);
        MarkDirty(true);
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetString("penId", PenId);
        tree.SetBool("active", Active);
        tree.SetString("scanStatus", ScanStatus);
        tree.SetInt("area", Area);
        tree.SetInt("registeredAnimals", RegisteredAnimals);
        tree.SetInt("width", Width);
        tree.SetInt("length", Length);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        PenId = tree.GetString("penId", "");
        Active = tree.GetBool("active", true);
        ScanStatus = tree.GetString("scanStatus", "Unscanned");
        Area = tree.GetInt("area");
        RegisteredAnimals = tree.GetInt("registeredAnimals");
        Width = tree.GetInt("width");
        Length = tree.GetInt("length");
    }

    public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
    {
        base.GetBlockInfo(forPlayer, dsc);
        dsc.AppendLine(Active ? "Pen marker enabled" : "Pen marker disabled");
        dsc.AppendLine($"Enclosure: {ScanStatus}");
        dsc.AppendLine($"Registered animals: {RegisteredAnimals}");
        if (ScanStatus == "Valid") dsc.AppendLine($"Footprint: {Width} x {Length}; {Area} interior blocks");
    }
}
