using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace AnimalPens;

public sealed class BlockPenMarker : Block
{
    public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode)
    {
        if (blockSel.Face == BlockFacing.DOWN) { failureCode = "requiresurface"; return false; }
        bool standing = blockSel.Face == BlockFacing.UP;
        var facing = standing ? SuggestedHVOrientation(byPlayer, blockSel)[0] : blockSel.Face;
        var target = world.GetBlock(new AssetLocation("animalpens", $"penmarker-{(standing ? "standing" : "mounted")}-{facing.Code}")) as BlockPenMarker;
        return target != null && target.PlaceVariant(world, byPlayer, itemstack, blockSel, ref failureCode);
    }

    private bool PlaceVariant(IWorldAccessor world, IPlayer player, ItemStack stack, BlockSelection sel, ref string failure)
        => base.TryPlaceBlock(world, player, stack, sel, ref failure);

    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is not BlockEntityPenMarker marker) return false;
        if (world.Side == EnumAppSide.Server) marker.Toggle();
        return true;
    }
}
