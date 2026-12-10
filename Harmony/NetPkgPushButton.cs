using UnityEngine;

public class NetPkgPushButton : NetPackage
{

    // ####################################################################
    // ####################################################################

    public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

    public Vector3i blockPos;

    // ####################################################################
    // ####################################################################

    public NetPackage Setup(Vector3i position)
    {
        blockPos = position;
        return this;
    }

    // ####################################################################
    // ####################################################################

    public override void ProcessPackage(World _world, GameManager _callbacks)
    {
        if (_world == null || _callbacks == null || !ConnectionManager.Instance.IsServer ||
            Sender == null || !Sender.bAttachedToEntity ||
            !(_world.GetEntity(Sender.entityId) is EntityPlayer player) || player.IsDead())
        {
            Log.Warning("Rejected push button request without an active server player.");
            return;
        }
        var block = _world.GetBlock(blockPos).Block as BlockButtonPush;
        var playerData = _callbacks.persistentPlayers.GetPlayerDataFromEntityID(Sender.entityId);
        if (block == null || playerData == null || !_world.CanPlaceBlockAt(blockPos, playerData))
        {
            Log.Warning("Rejected push button request at {0} from entity {1}.", blockPos, Sender.entityId);
            return;
        }
        if (!IsInRange(player, block, blockPos))
        {
            Log.Warning("Rejected out-of-range push button request at {0} from entity {1}.", blockPos, Sender.entityId);
            return;
        }
        ElectricityPushButon.TriggerPushButton(_world, blockPos);
    }

    public static bool IsInRange(EntityPlayer player, Block block, Vector3i position)
    {
        // Allow for player height, block size, and network position interpolation.
        float range = Mathf.Sqrt(block.GetActivationDistanceSq()) + 3f;
        return (player.position - position.ToVector3Center()).sqrMagnitude <= range * range;
    }

    // ####################################################################
    // ####################################################################

    public override void read(PooledBinaryReader _br)
    {
        blockPos = StreamUtils.ReadVector3i(_br);
    }

    public override void write(PooledBinaryWriter _bw)
    {
        base.write(_bw);
        StreamUtils.Write(_bw, blockPos);
    }

    // ####################################################################
    // ####################################################################

}
