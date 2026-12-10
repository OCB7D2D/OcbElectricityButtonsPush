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

    private int editingPlayerId = -1;
    private bool suppressCloseUpdate;

    public void SendClosingOptions()
    {
        SetModified();
        suppressCloseUpdate = true;
    }

    public void FinishClosingOptions() => suppressCloseUpdate = false;

    public override void setModified()
    {
        if (suppressCloseUpdate && ConnectionManager.Instance.IsClient)
        {
            suppressCloseUpdate = false;
            return;
        }
        base.setModified();
    }

    public override bool OnLockRequestServer(int playerId, PooledBinaryReader reader, ushort channel)
    {
        var root = GetCurcuitRoot();
        var world = GameManager.Instance.World;
        var player = GameManager.Instance.persistentPlayers.GetPlayerDataFromEntityID(playerId);
        if (channel != 0 || root != this || player == null ||
            !(world.GetEntity(playerId) is EntityPlayer entity) || entity.IsDead() ||
            !world.CanPlaceBlockAt(ToWorldPos(), player))
        {
            Log.Warning("Rejected push button options lock at {0} for entity {1}.", ToWorldPos(), playerId);
            return false;
        }
        return base.OnLockRequestServer(playerId, reader, channel);
    }

    public override void OnLockResponseServer(int playerId, PooledBinaryWriter writer, ushort channel)
    {
        editingPlayerId = playerId;
        base.OnLockResponseServer(playerId, writer, channel);
    }

    public override void OnUnlockedServer(int playerId, ushort channel)
    {
        if (editingPlayerId == playerId) editingPlayerId = -1;
        base.OnUnlockedServer(playerId, channel);
    }

    public bool CanEditFromClient(int playerId)
    {
        var world = GameManager.Instance.World;
        var player = GameManager.Instance.persistentPlayers.GetPlayerDataFromEntityID(playerId);
        return editingPlayerId == playerId && GetCurcuitRoot() == this && player != null &&
            world.GetEntity(playerId) is EntityPlayer entity && !entity.IsDead() &&
            world.CanPlaceBlockAt(ToWorldPos(), player);
    }

    public override void read(PooledBinaryReader reader, StreamModeRead mode)
    {
        if (mode != StreamModeRead.FromClient)
        {
            base.read(reader, mode);
            return;
        }

        StreamUtils.ReadVector3i(reader);
        int version = reader.ReadInt32();
        reader.ReadBoolean();
        reader.ReadByte();
        int wireCount = reader.ReadByte();
        for (int i = 0; i < wireCount; ++i) StreamUtils.ReadVector3i(reader);
        StreamUtils.ReadVector3i(reader);
        if (version > 0) { reader.ReadSingle(); reader.ReadSingle(); }
        if ((PowerTrigger.TriggerTypes)reader.ReadByte() != PowerTrigger.TriggerTypes.Motion)
        {
            Log.Warning("Rejected invalid push button trigger type at {0}.", ToWorldPos());
            return;
        }
        PlatformUserIdentifierAbs.FromStream(reader);
        byte delay = reader.ReadByte();
        byte duration = reader.ReadByte();
        bool reset = reader.ReadBoolean();
        int target = reader.ReadInt32();
        if (delay > (byte)PowerTrigger.TriggerPowerDelayTypes.FiveSecond ||
            duration > (byte)PowerTrigger.TriggerPowerDurationTypes.SixtyMinute ||
            (target & ~15) != 0 || !(GetPowerItem() is PowerPushButton button))
        {
            Log.Warning("Rejected invalid push button options at {0}.", ToWorldPos());
            return;
        }
        button.TriggerPowerDelay = (PowerTrigger.TriggerPowerDelayTypes)delay;
        button.TriggerPowerDuration = (PowerTrigger.TriggerPowerDurationTypes)duration;
        if (reset) button.ResetPushButton();
        button.TargetType = (PowerTrigger.TargetTypes)target;
    }

    // ####################################################################
    // ####################################################################

}
