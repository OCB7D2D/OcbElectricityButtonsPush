using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using static PowerItem;

public class BlockButtonPush : BlockPowered
{

    // ####################################################################
    // ####################################################################

    public static readonly PowerItemTypes PowerItemType = (PowerItemTypes)243;
    public static readonly TileEntityType TileEntityType = (TileEntityType)243;

    // ####################################################################
    // Basic commands available when pressing `E` for a few seconds
    // If only one command is enabled, pressing `E` will use that directly
    // See `GetBlockActivationCommands` where options get enabled/disabled
    // ####################################################################

    private new readonly BlockActivationCommand[] cmds = new BlockActivationCommand[3]
    {
        new BlockActivationCommand("light", "electric_switch", true),
        new BlockActivationCommand("options", "tool", true),
        new BlockActivationCommand("take", "hand", false)
    };

    // ####################################################################
    // Basic Constructor (configure base settings)
    // ####################################################################

    public BlockButtonPush() => HasTileEntity = true;

    private static readonly ConditionalWeakTable<Transform, Renderer[]> DecoratorRenderers =
        new ConditionalWeakTable<Transform, Renderer[]>();

    private static Renderer[] GetDecoratorRenderers(Transform transform)
    {
        if (DecoratorRenderers.TryGetValue(transform, out Renderer[] renderers))
            return renderers;
        var decorators = new List<Renderer>();
        foreach (var renderer in transform.GetComponentsInChildren<Renderer>(true))
            if (renderer.tag == "T_Deco") decorators.Add(renderer);
        renderers = decorators.ToArray();
        DecoratorRenderers.Add(transform, renderers);
        return renderers;
    }

    // ####################################################################
    // Method is only called on client side where graphics are drawn
    // To setup the model to the stored state after it is created
    // ####################################################################

    public override void OnBlockEntityTransformAfterActivated(
        WorldBase world, Vector3i position,
        BlockValue bv,
        BlockEntityData ebcd)
    {
        // Base code will set `TileEntityPowered.BlockTransform` from `ebcd`
        // It will also start a coroutine to draw connected wires asynchronous
        base.OnBlockEntityTransformAfterActivated(world, position, bv, ebcd);
        if (!bv.ischild) UpdateVisualState(world, position, bv);
    }

    // ####################################################################
    // Method to create a tile entity when needed
    // E.g. on clients after block is added via server
    // ####################################################################

    public override TileEntityPowered CreateTileEntity(Chunk chunk)
    {
        return new TileEntityButtonPush(chunk)
        {
            PowerItemType = BlockButtonPush.PowerItemType,
            TriggerType = PowerTrigger.TriggerTypes.Motion
        };
    }
    // EO CreateTileEntity

    public override void OnBlockAdded(WorldBase world, Chunk chunk,
        Vector3i position, BlockValue bv, PlatformUserIdentifierAbs addedByPlayer)
    {
        base.OnBlockAdded(world, chunk, position, bv, addedByPlayer);
        if (bv.ischild) return;
        if (!(world.GetTileEntity(position) is TileEntityPoweredTrigger))
        {
            var te = (TileEntityButtonPush)CreateTileEntity(chunk);
            te.SetDisableModifiedCheck(true);
            te.localChunkPos = World.toBlock(position);
            if (addedByPlayer != null) te.SetOwner(addedByPlayer);
            te.InitializePowerData();
            chunk.AddTileEntity(te);
            te.SetDisableModifiedCheck(false);
            if (ConnectionManager.Instance.IsServer) te.SetModified();
        }
        chunk.AddEntityBlockStub(new BlockEntityData(bv, position) { bNeedsTemperature = true });
    }

    // ####################################################################
    // Method to return a string for anyone looking at it
    // This will be displayed as the "overlay" text for the block
    // ####################################################################

    public override string GetActivationText(
        WorldBase world, BlockValue bv,
        Vector3i position,
        EntityAlive watcher)
    {
        // Check if we are not the master block position
        // TileEntity is only found there for multi-dims
        if (bv.ischild)
        {
            // Get position of the expected master block to find our TileEntity
            Vector3i parentPos = bv.Block.multiBlockPos.GetParentPos(position, bv);
            // Dispatch again to run as if watcher is lookcing at that position instead
            return GetActivationText(world, world.GetBlock(parentPos), parentPos, watcher);
        }
        // Return the localized label to show to focusing entity
        return Localization.Get("ocbBlockPushPowerButton");
    }
    // EO GetActivationText


    // ####################################################################
    // Invoked when the `BlockValue` has been changed
    // Main method to transfer triggers to the server
    // We use 3rd bit of meta to indicate a client toggle
    // ####################################################################

    public override void OnBlockValueChanged(
        WorldBase world, Chunk chunk,
        Vector3i position,
        BlockValue old_bv, BlockValue new_bv)
    {
        // A change may also indicate that the whole block was replaced
        base.OnBlockValueChanged(world, chunk, position, old_bv, new_bv);
        // Update visual state when server syncs to clients
        UpdateVisualState(world, position, new_bv);
    }
    // EO OnBlockValueChanged

    // ####################################################################
    // Method is called once user has activated an available command
    // See `GetBlockActivationCommands` for the commands available
    // ####################################################################

    public override bool OnBlockActivated(
        string cmd, WorldBase world,
        Vector3i position,
        BlockValue bv, EntityPlayerLocal player)
    {
        // Check for master block
        if (bv.ischild)
        {
            // Redirect command to be executed on the master block instead
            Vector3i parentPos = Block.list[bv.type].multiBlockPos.GetParentPos(position, bv);
            return OnBlockActivated(cmd, world, parentPos, world.GetBlock(parentPos), player);
        }
        else if (cmd == "light")
        {
            // toggle local trigger flag. Server will properly
            // dispatch event to the circuit root when received
            if (ConnectionManager.Instance.IsClient)
            {
                ConnectionManager.Instance.SendToServer(NetPackageManager
                    .GetPackage<NetPkgPushButton>().Setup(position));
            }
            else
            {
                ElectricityPushButon.TriggerPushButton(world, position);
            }
        }
        else if (cmd == "options")
        {
            player.AimingGun = false;
            var te = world.GetTileEntity(position) as TileEntityButtonPush;
            if (te != null) LockManager.Instance.LockRequestLocal(te);
            else
            {
                Log.Warning("Cannot open push button options at {0}: button tile is unavailable.", position);
                GameManager.ShowTooltip(player, Localization.Get("ocbPushButtonRootUnavailable"));
                return false;
            }
        }
        else if (cmd == "take")
        {
            takeItemWithTimer(position, bv, player, TakeDelay);
        }
        else {
            return false;
        }
        return true;
    }
    // EO OnBlockActivated

    // ####################################################################
    // Main entry method when TileEntity wants us to update
    // E.g. called when wiring on the TileEntity changes
    // So in fact this sets if an item is powered or not
    // ####################################################################

    public override bool ActivateBlock(
        WorldBase world,
        Vector3i position, BlockValue bv,
        bool isActive, bool isPowered)
    {
        base.ActivateBlock(world, position, bv, isActive, isPowered);
        if (!(world.GetTileEntity(position) is TileEntityButtonPush tile) ||
            !(tile.PowerItem is PowerPushButton button))
        {
            Log.Warning("Cannot update push button at {0}: power item is unavailable.", position);
            return false;
        }
        byte previousMeta = bv.meta;
        bv.meta = (byte)(bv.meta & ~(0b11));
        if (isPowered) bv.meta |= 0b1;
        if (button.IsActive) bv.meta |= 0b10;
        if (bv.meta != previousMeta) world.SetBlockRPC(position, bv);
        return true;
    }
    // EO ActivateBlock

    // ####################################################################
    // ####################################################################

    private Transform GetBlockEntityTransform(WorldBase world, Vector3i position)
    {
        // Check if cluster and chunk is actually loaded at the moment
        if (!(world.ChunkCache is ChunkCluster cluster)) return null;
        if (!(cluster.GetChunkFromWorldPos(position) is Chunk chunk)) return null;
        // Try to fetch the BlockEntityData's transform
        return chunk.GetBlockEntity(position)?.transform;
    }
    // EO GetBlockEntityTransform


    // ####################################################################
    // Update local visual state according to `BlockValue`
    // ####################################################################

    private void UpdateVisualState(
        WorldBase world,
        Vector3i position, BlockValue bv)
    {
        if (GameManager.IsDedicatedServer) return;
        // Extract two flags from meta data
        bool powered = (bv.meta & 0b1) == 0b1;
        bool toggled = (bv.meta & 0b10) == 0b10;
        // Get the associated TileEntity with block
        var te = world.GetTileEntity(position);
        // Either use cached transform from TileEntityPowered ...
        Transform transform = (te as TileEntityPowered)?.BlockTransform ??
            // ... or fetch the data directly from the cluster
            GetBlockEntityTransform(world, position);

        // Ensure model is available
        if (transform != null)
        {
            // Set button color according to powered and toggle state
            Color color = powered ? toggled ? Color.green : Color.red : Color.yellow;
            // Process cached decorated renderers to apply new visual settings
            foreach (var child in GetDecoratorRenderers(transform))
            {
                // Check and operation copied from `BlockSwitch`
                if (child.material != child.sharedMaterial)
                    child.material = new Material(child.sharedMaterial);
                // Update material properties for colors
                child.material.SetColor("_Emission", color);
                // Enable shader keywords to switched compiled variant
                if (powered) child.material.EnableKeyword("EMISSION_ON");
                else child.material.DisableKeyword("EMISSION_ON");
                // Copy back (as seen in vanilla code)
                child.sharedMaterial = child.material;
            }
        }
    }
    // EO UpdateVisualState

    // ####################################################################
    // Method is extecuted to determine available options to user
    // This is only called on the client side (where world is rendered)
    // Note that this will be executed for all child blocks for multi-dims
    // See `OnBlockActivated` where any action will be redirected to master
    // ####################################################################

    public override BlockActivationCommand[] GetBlockActivationCommands(
        WorldBase world, BlockValue bv,
        Vector3i position,
        EntityAlive watcher)
    {
        // Seems to be OK to assume that watcher is the local player
        var player = world.GetGameManager().GetPersistentLocalPlayer();
        // Allow toggle and options commands if player is allowed to place a block here
        cmds[0].enabled = cmds[1].enabled = world.CanPlaceBlockAt(position, player);
        // Allow to pick up the block if block is within our land claim
        cmds[2].enabled = world.IsMyLandProtectedBlock(position, player);
        // Return command options
        return cmds;
    }
    // EO GetBlockActivationCommands

    // ####################################################################
    // ####################################################################

}