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

    private sealed class CircuitEditor
    {
        public int PlayerId;
        public int LockCount;
    }

    private static readonly System.Collections.Generic.Dictionary<PowerPushButton, CircuitEditor> CircuitEditors =
        new System.Collections.Generic.Dictionary<PowerPushButton, CircuitEditor>();

    private int editingPlayerId = -1;
    private PowerPushButton editingRoot;
    private bool suppressCloseUpdate;

    public PowerPushButton EditingRoot => editingRoot;

    public bool IsLocalCircuitEditor => editingRoot != null && IsUserAccessing() &&
        GameManager.Instance.World.GetPrimaryPlayerId() == editingPlayerId;

    public bool IsCircuitEditValid => CanEditFromClient(editingPlayerId);

    public static void ClearCircuitEditors() => CircuitEditors.Clear();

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
        var root = (GetPowerItem() as PowerPushButton)?.GetCircuitRoot();
        if (channel != 0 || root == null || !CanAccessCircuit(playerId, root) ||
            (CircuitEditors.TryGetValue(root, out var editor) && editor.PlayerId != playerId))
        {
            Log.Warning("Rejected push button options lock at {0} for entity {1}.", ToWorldPos(), playerId);
            return false;
        }
        return base.OnLockRequestServer(playerId, reader, channel);
    }

    public override void OnLockResponseServer(int playerId, PooledBinaryWriter writer, ushort channel)
    {
        if (editingRoot == null)
        {
            editingRoot = ((PowerPushButton)GetPowerItem()).GetCircuitRoot();
            editingPlayerId = playerId;
            if (!CircuitEditors.TryGetValue(editingRoot, out var editor))
                CircuitEditors.Add(editingRoot, editor = new CircuitEditor { PlayerId = playerId });
            ++editor.LockCount;
        }
        writer.Write((byte)editingRoot.TriggerPowerDelay);
        writer.Write((byte)editingRoot.TriggerPowerDuration);
        writer.Write((int)editingRoot.TargetType);
        base.OnLockResponseServer(playerId, writer, channel);
    }

    public override bool OnLockResponseLocal(bool success, PooledBinaryReader reader, ushort channel)
    {
        if (success)
        {
            ClientData.Property1 = reader.ReadByte();
            ClientData.Property2 = reader.ReadByte();
            ClientData.TargetType = reader.ReadInt32();
        }
        return base.OnLockResponseLocal(success, reader, channel);
    }

    private void ReleaseCircuitEditor()
    {
        if (editingRoot != null && CircuitEditors.TryGetValue(editingRoot, out var editor) &&
            --editor.LockCount == 0) CircuitEditors.Remove(editingRoot);
        editingRoot = null;
        editingPlayerId = -1;
    }

    public override void OnUnlockedServer(int playerId, ushort channel)
    {
        if (editingPlayerId == playerId) ReleaseCircuitEditor();
        base.OnUnlockedServer(playerId, channel);
    }

    public override void OnUnload(World world)
    {
        if (ConnectionManager.Instance.IsServer) ReleaseCircuitEditor();
        base.OnUnload(world);
    }

    public bool CanEditFromClient(int playerId)
    {
        return editingPlayerId == playerId && editingRoot != null &&
            (GetPowerItem() as PowerPushButton)?.GetCircuitRoot() == editingRoot &&
            CanAccessCircuit(playerId, editingRoot);
    }

    private bool CanAccessCircuit(int playerId, PowerPushButton root)
    {
        var manager = GameManager.Instance;
        var world = manager.World;
        var player = manager.persistentPlayers.GetPlayerDataFromEntityID(playerId);
        if (player == null || !(world.GetEntity(playerId) is EntityPlayer entity) || entity.IsDead() ||
            !(world.GetBlock(ToWorldPos()).Block is BlockButtonPush block) ||
            !NetPkgPushButton.IsInRange(entity, block, ToWorldPos()) ||
            !world.CanPlaceBlockAt(ToWorldPos(), player)) return false;
        return CanAccessPosition(world, player, root.Position);
    }

    public static bool CanAccessPosition(World world, PersistentPlayerData player, Vector3i position)
    {
        if (!world.CanPlaceBlockAt(position, player)) return false;
        if (GameStats.GetInt(EnumGameStats.GameModeId) != 1) return true;
        int radius = (GameStats.GetInt(EnumGameStats.LandClaimSize) - 1) / 2;
        foreach (var claim in GameManager.Instance.persistentPlayers.m_lpBlockMap)
            if (System.Math.Abs((long)claim.Key.x - position.x) <= radius &&
                System.Math.Abs((long)claim.Key.z - position.z) <= radius &&
                claim.Value != player && !claim.Value.IsAlly(player) &&
                world.IsLandProtectionValidForPlayer(claim.Value)) return false;
        return true;
    }

    public override void read(PooledBinaryReader reader, StreamModeRead mode)
    {
        if (mode != StreamModeRead.FromClient)
        {
            bool editing = mode == StreamModeRead.FromServer && IsUserAccessing();
            byte savedDelay = ClientData.Property1, savedDuration = ClientData.Property2;
            int savedTarget = ClientData.TargetType;
            base.read(reader, mode);
            if (editing)
            {
                ClientData.Property1 = savedDelay;
                ClientData.Property2 = savedDuration;
                ClientData.TargetType = savedTarget;
            }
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
            (target & ~15) != 0 || editingRoot == null)
        {
            Log.Warning("Rejected invalid push button options at {0}.", ToWorldPos());
            return;
        }
        bool changed = (byte)editingRoot.TriggerPowerDelay != delay ||
            (byte)editingRoot.TriggerPowerDuration != duration || (int)editingRoot.TargetType != target;
        editingRoot.TriggerPowerDelay = (PowerTrigger.TriggerPowerDelayTypes)delay;
        editingRoot.TriggerPowerDuration = (PowerTrigger.TriggerPowerDurationTypes)duration;
        if (reset) editingRoot.ResetPushButton();
        editingRoot.TargetType = (PowerTrigger.TargetTypes)target;
        if ((changed || reset) && editingRoot.TileEntity != null && editingRoot.TileEntity != this)
            editingRoot.TileEntity.SetModified();
    }

    // ####################################################################
    // ####################################################################

}
