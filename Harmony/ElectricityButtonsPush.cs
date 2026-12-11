using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;

public class ElectricityPushButon : IModApi
{

    // ####################################################################
    // ####################################################################

    public void InitMod(Mod mod)
    {
        Log.Out("OCB Harmony Patch: " + GetType().ToString());
        Harmony harmony = new Harmony(GetType().ToString());
        harmony.PatchAll(Assembly.GetExecutingAssembly());
    }

    // ####################################################################
    // ####################################################################

    public static void TriggerPushButton(WorldBase world, Vector3i position)
    {
        var te = world.GetTileEntity(position);
        if (te is TileEntityPoweredTrigger trigger)
        {
            if (trigger.PowerItem is PowerPushButton btn)
            {
                btn.Press();
            }
        }
    }

    // ####################################################################
    // Patch save-file loading to instantiate our new `TileEntity`
    // ####################################################################

    [HarmonyPatch(typeof(TileEntity), "InstantiateFromRead")]
    public class TileEntity_Instantiate
    {
        static bool Prefix(ref TileEntity __result, TileEntityType _type, Chunk _chunk,
            PooledBinaryReader _br, StreamModeRead _eStreamMode)
        {
            if (_type == BlockButtonPush.TileEntityType)
            {
                __result = new TileEntityButtonPush(_chunk);
                __result.read(_br, _eStreamMode);
                return false;
            }
            return true;
        }
    }

    // ####################################################################
    // ####################################################################

    [HarmonyPatch(typeof(PowerItem), "CreateItem")]
    public class PowerItem_CreateItem
    {
        public static bool Prefix(PowerItem.PowerItemTypes itemType, ref PowerItem __result)
        {
            if (itemType == BlockButtonPush.PowerItemType)
            {
                __result = new PowerPushButton();
                return false;
            }
            return true;
        }
    }

    // ####################################################################
    // ####################################################################

    [HarmonyPatch(typeof(PowerTrigger), "ResetTrigger")]
    public class PowerTrigger_ResetTrigger
    {
        static bool Prefix(PowerTrigger __instance)
        {
            if (!(__instance is PowerPushButton button)) return true;
            button.ResetPushButton();
            return false;
        }
    }

    // ####################################################################
    // ####################################################################

    // Resets duration when triggered again
    [HarmonyPatch(typeof(PowerTrigger))]
    [HarmonyPatch("set_IsTriggered")]
    public class PowerTrigger_SetIsTriggered
    {
        static void Postfix(PowerTrigger __instance, bool value)
        {
            if (value && __instance.IsPowered && __instance.TriggerType != PowerTrigger.TriggerTypes.Switch &&
                __instance.delayStartTime == -1f)
            {
                __instance.isActive = true;
                __instance.SetupDurationTime();
            }
        }

        // ####################################################################
        // ####################################################################

    }

    [HarmonyPatch(typeof(NetPackageTileEntity), "ProcessPackage")]
    public class TileEntityUpdate
    {
        static bool Prefix(NetPackageTileEntity __instance, World _world)
        {
            if (_world == null || !ConnectionManager.Instance.IsServer)
                return true;
            var tile = _world.GetTileEntity(__instance.teWorldPos) as TileEntityButtonPush;
            var block = _world.GetBlock(__instance.teWorldPos);
            if (tile == null || block.type != __instance.teBlockId)
                return true;

            var sender = __instance.Sender;
            if (sender != null && sender.bAttachedToEntity && tile.CanEditFromClient(sender.entityId))
                return true;

            Log.Warning("Rejected push button tile update at {0} without an authorized options lock.", __instance.teWorldPos);
            if (sender != null && sender.bAttachedToEntity)
                ConnectionManager.Instance.SendPackage(NetPackageManager.GetPackage<NetPackageTileEntity>()
                    .Setup(tile, StreamModeWrite.ToClient, __instance.handle), true, _attachedToEntityId: sender.entityId);
            return false;
        }
    }

    private static void SyncButtonParent(TileEntityPowered powered)
    {
        if (!ConnectionManager.Instance.IsServer || !(powered is TileEntityButtonPush tile) ||
            !(tile.GetPowerItem() is PowerPushButton button)) return;
        Vector3i parent = button.Parent != null ? button.Parent.Position : new Vector3i(-9999, -9999, -9999);
        if (tile.GetParent() == parent) return;
        tile.parentPosition = parent;
        tile.SetModified();
    }

    private static bool IsButtonPosition(World world, Vector3i position)
    {
        return world.GetBlock(position).Block is BlockButtonPush ||
            world.GetTileEntity(position) is TileEntityButtonPush;
    }

    private static bool CanResolvePoweredTile(World world, Vector3i position)
    {
        return world.GetTileEntity(position) is TileEntityPowered ||
            (world.GetChunkFromWorldPos(position) != null && world.GetBlock(position).Block is BlockPowered);
    }

    [HarmonyPatch(typeof(NetPackageWireActions), "ProcessPackage")]
    public class WireUpdate
    {
        static bool Prefix(NetPackageWireActions __instance, World _world)
        {
            if (_world == null || !ConnectionManager.Instance.IsServer ||
                (__instance.currentOperation != NetPackageWireActions.WireActions.SetParent &&
                __instance.currentOperation != NetPackageWireActions.WireActions.RemoveParent)) return true;

            var child = _world.GetTileEntity(__instance.tileEntityPosition) as TileEntityPowered;
            if (child == null && CanResolvePoweredTile(_world, __instance.tileEntityPosition))
                child = __instance.GetPoweredTileEntity(_world, __instance.tileEntityPosition);
            var oldParent = child?.GetPowerItem()?.Parent;
            bool hasNewParent = __instance.currentOperation == NetPackageWireActions.WireActions.SetParent &&
                __instance.wireChildren != null && __instance.wireChildren.Count > 0;
            bool involvesButton = IsButtonPosition(_world, __instance.tileEntityPosition) || oldParent is PowerPushButton ||
                (hasNewParent && IsButtonPosition(_world, __instance.wireChildren[0]));
            if (!involvesButton) return true;

            var sender = __instance.Sender;
            var player = sender != null && sender.bAttachedToEntity ? _world.GetEntity(sender.entityId) as EntityPlayer : null;
            var data = player != null ? GameManager.Instance.persistentPlayers.GetPlayerDataFromEntityID(sender.entityId) : null;
            float reach = Constants.cDigAndBuildDistance + 3f;
            bool allowed = player != null && !player.IsDead() && data != null &&
                CanResolvePoweredTile(_world, __instance.tileEntityPosition) &&
                (player.position - __instance.tileEntityPosition.ToVector3Center()).sqrMagnitude <= reach * reach &&
                TileEntityButtonPush.CanAccessPosition(_world, data, __instance.tileEntityPosition) &&
                (!(oldParent is PowerPushButton) || TileEntityButtonPush.CanAccessPosition(_world, data, oldParent.Position));
            if (allowed && __instance.currentOperation == NetPackageWireActions.WireActions.SetParent)
            {
                var item = player.inventory.holdingItem;
                var action = item != null && item.Actions.Length > 1 ? item.Actions[1] as ItemActionConnectPower : null;
                allowed = hasNewParent && __instance.wireChildren.Count == 1 && action != null && action.maxWireLength > 0 &&
                    CanResolvePoweredTile(_world, __instance.wireChildren[0]) &&
                    TileEntityButtonPush.CanAccessPosition(_world, data, __instance.wireChildren[0]);
                if (allowed)
                {
                    float length = action.maxWireLength + 1f;
                    float playerReach = action.maxWireLength + 3f;
                    allowed = (__instance.wireChildren[0].ToVector3Center() - __instance.tileEntityPosition.ToVector3Center()).sqrMagnitude <= length * length &&
                        (player.position - __instance.wireChildren[0].ToVector3Center()).sqrMagnitude <= playerReach * playerReach;
                    if (allowed)
                    {
                        var parent = __instance.GetPoweredTileEntity(_world, __instance.wireChildren[0]);
                        allowed = child.CanHaveParent(parent) && parent.ChildCount <= 8;
                    }
                }
            }
            if (!allowed) Log.Warning("Rejected unauthorized push button wire update at {0}.", __instance.tileEntityPosition);
            return allowed;
        }

        static void Postfix(NetPackageWireActions __instance, World _world)
        {
            if (_world != null && (__instance.currentOperation == NetPackageWireActions.WireActions.SetParent ||
                __instance.currentOperation == NetPackageWireActions.WireActions.RemoveParent))
                SyncButtonParent(_world.GetTileEntity(__instance.tileEntityPosition) as TileEntityPowered);
        }
    }

    [HarmonyPatch(typeof(TileEntityPowered), "read")]
    public class WireParentRead
    {
        static void Prefix(TileEntityPowered __instance, StreamModeRead _eStreamMode,
            out List<Vector3i> __state)
        {
            __state = null;
            if (!ConnectionManager.Instance.IsServer || _eStreamMode != StreamModeRead.FromClient) return;
            __state = __instance.wireDataList;
            __instance.wireDataList = new List<Vector3i>();
        }

        static void Postfix(TileEntityPowered __instance, List<Vector3i> __state)
        {
            if (__state == null) return;
            bool changed = __instance.wireDataList.Count != __state.Count;
            for (int i = 0; !changed && i < __state.Count; ++i)
                changed = __instance.wireDataList[i] != __state[i];
            if (changed)
                Log.Warning("Ignored client wire-child changes at {0}; wiring is server-authoritative.", __instance.ToWorldPos());
            __instance.wireDataList = __state;
            var world = GameManager.Instance.World;
            var parent = __instance.GetPowerItem()?.Parent;
            if (parent is PowerPushButton || (__instance.parentPosition.y != -9999 && IsButtonPosition(world, __instance.parentPosition)))
                __instance.parentPosition = parent != null ? parent.Position : new Vector3i(-9999, -9999, -9999);
        }

        static void Finalizer(TileEntityPowered __instance, List<Vector3i> __state)
        {
            if (__state != null) __instance.wireDataList = __state;
        }
    }

    [HarmonyPatch(typeof(TileEntityPowered), "SetParentWithWireTool")]
    public class WireSetParent
    {
        static void Postfix(TileEntityPowered __instance) => SyncButtonParent(__instance);
    }

    [HarmonyPatch(typeof(TileEntityPowered), "RemoveParentWithWiringTool")]
    public class WireRemoveParent
    {
        static void Postfix(TileEntityPowered __instance) => SyncButtonParent(__instance);
    }

    [HarmonyPatch(typeof(LockManager), "Init")]
    public class LockManagerInit
    {
        static void Postfix() => TileEntityButtonPush.ClearCircuitEditors();
    }

    private static PowerPushButton GetHostEditingRoot(TileEntityPoweredTrigger tile)
    {
        return ConnectionManager.Instance.IsServer && tile is TileEntityButtonPush button && button.IsLocalCircuitEditor
            ? button.EditingRoot : null;
    }

    private static bool CanHostEdit(TileEntityPoweredTrigger tile)
    {
        if (((TileEntityButtonPush)tile).IsCircuitEditValid) return true;
        Log.Warning("Rejected stale push button options edit at {0}.", tile.ToWorldPos());
        return false;
    }

    [HarmonyPatch(typeof(TileEntityPoweredTrigger), "ResetTrigger")]
    public class HostResetButton
    {
        static bool Prefix(TileEntityPoweredTrigger __instance)
        {
            return GetHostEditingRoot(__instance) == null || CanHostEdit(__instance);
        }
    }

    [HarmonyPatch(typeof(TileEntityPoweredTrigger), "get_Property1")]
    public class HostGetDelay
    {
        static bool Prefix(TileEntityPoweredTrigger __instance, ref byte __result)
        {
            var root = GetHostEditingRoot(__instance);
            if (root == null) return true;
            __result = (byte)root.TriggerPowerDelay;
            return false;
        }
    }

    [HarmonyPatch(typeof(TileEntityPoweredTrigger), "set_Property1")]
    public class HostSetDelay
    {
        static bool Prefix(TileEntityPoweredTrigger __instance, byte value)
        {
            var root = GetHostEditingRoot(__instance);
            if (root == null) return true;
            if (CanHostEdit(__instance)) root.TriggerPowerDelay = (PowerTrigger.TriggerPowerDelayTypes)value;
            return false;
        }
    }

    [HarmonyPatch(typeof(TileEntityPoweredTrigger), "get_Property2")]
    public class HostGetDuration
    {
        static bool Prefix(TileEntityPoweredTrigger __instance, ref byte __result)
        {
            var root = GetHostEditingRoot(__instance);
            if (root == null) return true;
            __result = (byte)root.TriggerPowerDuration;
            return false;
        }
    }

    [HarmonyPatch(typeof(TileEntityPoweredTrigger), "set_Property2")]
    public class HostSetDuration
    {
        static bool Prefix(TileEntityPoweredTrigger __instance, byte value)
        {
            var root = GetHostEditingRoot(__instance);
            if (root == null) return true;
            if (CanHostEdit(__instance)) root.TriggerPowerDuration = (PowerTrigger.TriggerPowerDurationTypes)value;
            return false;
        }
    }

    [HarmonyPatch(typeof(TileEntityPoweredTrigger), "get_TargetType")]
    public class HostGetTargets
    {
        static bool Prefix(TileEntityPoweredTrigger __instance, ref int __result)
        {
            var root = GetHostEditingRoot(__instance);
            if (root == null) return true;
            __result = (int)root.TargetType;
            return false;
        }
    }

    [HarmonyPatch(typeof(TileEntityPoweredTrigger), "set_TargetType")]
    public class HostSetTargets
    {
        static bool Prefix(TileEntityPoweredTrigger __instance, int value)
        {
            var root = GetHostEditingRoot(__instance);
            if (root == null) return true;
            if (CanHostEdit(__instance)) root.TargetType = (PowerTrigger.TargetTypes)value;
            return false;
        }
    }

    [HarmonyPatch(typeof(XUiC_PowerTriggerOptions), "OnClose")]
    public class OptionsClose
    {
        static void Prefix(XUiC_PowerTriggerOptions __instance)
        {
            if (XUiC_CameraWindow.hackyIsOpeningMaximizedWindow ||
                !(__instance.TileEntity is TileEntityButtonPush tile)) return;
            if (ConnectionManager.Instance.IsClient) tile.SendClosingOptions();
            else if (tile.IsLocalCircuitEditor && tile.IsCircuitEditValid &&
                tile.EditingRoot.TileEntity != null && tile.EditingRoot.TileEntity != tile)
                tile.EditingRoot.TileEntity.SetModified();
        }

        static void Finalizer(XUiC_PowerTriggerOptions __instance)
        {
            if (__instance.TileEntity is TileEntityButtonPush tile) tile.FinishClosingOptions();
        }
    }
}
