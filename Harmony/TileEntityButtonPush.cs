public class TileEntityButtonPush : TileEntityPoweredTrigger
{

    // ####################################################################
    // ####################################################################

    public TileEntityButtonPush(Chunk _chunk) : base(_chunk) {}

    // ####################################################################
    // ####################################################################

    public override TileEntityType GetTileEntityType()
    {
        // really just an arbitrary number
        // I tend to use number above 241
        return BlockButtonPush.TileEntityType;
    }
    // EO GetTileEntityType

    // ####################################################################
    // ####################################################################

    public override PowerItem CreatePowerItem()
    {
        return new PowerPushButton
        {
            TriggerType = PowerTrigger.TriggerTypes.Motion,
            TriggerPowerDuration = PowerTrigger.TriggerPowerDurationTypes.Triggered,
            TriggerPowerDelay = PowerTrigger.TriggerPowerDelayTypes.Instant
        };
    }
    // EO CreatePowerItem

    // ####################################################################
    // ####################################################################

    public TileEntityButtonPush GetCurcuitRoot()
    {
        if (ConnectionManager.Instance.IsServer)
        {
            var pwr = GetPowerItem() as PowerPushButton;
            return pwr?.GetCurcuitRoot().TileEntity as TileEntityButtonPush;
        }

        var root = this;
        var world = GameManager.Instance.World;
        var visited = new System.Collections.Generic.HashSet<Vector3i>();
        while (visited.Add(root.ToWorldPos()))
        {
            Vector3i position = root.GetParent();
            if (position.y == -9999) return root;
            if (world.GetChunkFromWorldPos(position) == null) return null;
            if (world.GetTileEntity(position) is TileEntityButtonPush parent)
            {
                root = parent;
                continue;
            }
            return world.GetBlock(position).Block is BlockButtonPush ? null : root;
        }
        Log.Warning("Push button circuit has a cyclic parent chain at {0}.", root.ToWorldPos());
        return null;
    }
    // EO GetCurcuitRoot

    public override bool OnLockRequestServer(int playerId, PooledBinaryReader reader, ushort channel)
    {
        var root = GetCurcuitRoot();
        var world = GameManager.Instance.World;
        var player = GameManager.Instance.persistentPlayers.GetPlayerDataFromEntityID(playerId);
        if (root != this || player == null || !world.CanPlaceBlockAt(ToWorldPos(), player))
        {
            Log.Warning("Rejected push button options lock at {0} for entity {1}.", ToWorldPos(), playerId);
            return false;
        }
        return base.OnLockRequestServer(playerId, reader, channel);
    }

    // ####################################################################
    // ####################################################################

}
