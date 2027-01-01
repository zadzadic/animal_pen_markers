using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace AnimalPens;

public sealed class AnimalPensSystem : ModSystem
{
    public PenManager? Manager { get; private set; }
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
        tickId = api.Event.RegisterGameTickListener(Manager.Tick, 250);
        api.Logger.Notification("Animal Pens: Pen Marker loaded.");
    }
    public override void Dispose()
    {
        if (server != null) server.Event.UnregisterGameTickListener(tickId);
        Manager = null;
        base.Dispose();
    }
}
