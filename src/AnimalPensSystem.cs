using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace AnimalPens;

public sealed class AnimalPensSystem : ModSystem
{
    public override void StartServerSide(ICoreServerAPI api)
    {
        api.Logger.Notification("Animal Pens: development scaffold loaded.");
    }
}
