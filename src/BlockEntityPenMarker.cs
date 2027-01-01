using System;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AnimalPens;

public sealed class BlockEntityPenMarker : BlockEntity
{
    public string PenId { get; private set; } = "";
    public bool Active { get; private set; } = true;

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side == EnumAppSide.Server && string.IsNullOrEmpty(PenId))
        {
            PenId = Guid.NewGuid().ToString("N");
            MarkDirty(true);
        }
    }

    public void Toggle()
    {
        if (Api.Side != EnumAppSide.Server) return;
        Active = !Active;
        MarkDirty(true);
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetString("penId", PenId);
        tree.SetBool("active", Active);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        PenId = tree.GetString("penId", "");
        Active = tree.GetBool("active", true);
    }

    public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
    {
        base.GetBlockInfo(forPlayer, dsc);
        dsc.AppendLine(Active ? "Pen marker enabled" : "Pen marker disabled");
        dsc.AppendLine("Enclosure detection not implemented.");
    }
}
