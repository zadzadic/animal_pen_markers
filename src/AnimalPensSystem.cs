using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace AnimalPens;

public sealed class AnimalPensSystem : ModSystem
{
    public override void Start(ICoreAPI api)
    {
        api.RegisterBlockClass("BlockPenMarker", typeof(BlockPenMarker));
        api.RegisterBlockEntityClass("PenMarker", typeof(BlockEntityPenMarker));
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        api.Logger.Notification("Animal Pens: Pen Marker loaded.");
    }
}
