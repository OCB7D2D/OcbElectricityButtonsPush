using HarmonyLib;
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
        static bool Prefix(NetPackageTileEntity __instance, World _world,
            Vector3i ___teWorldPos, int ___teBlockId, byte ___handle)
        {
            if (_world == null || !ConnectionManager.Instance.IsServer ||
                !(_world.GetTileEntity(___teWorldPos) is TileEntityButtonPush tile) ||
                _world.GetBlock(___teWorldPos).type != ___teBlockId)
                return true;

            var sender = __instance.Sender;
            if (sender != null && sender.bAttachedToEntity && tile.CanEditFromClient(sender.entityId))
                return true;

            Log.Warning("Rejected push button tile update at {0} without an authorized options lock.", ___teWorldPos);
            if (sender != null && sender.bAttachedToEntity)
                ConnectionManager.Instance.SendPackage(NetPackageManager.GetPackage<NetPackageTileEntity>()
                    .Setup(tile, StreamModeWrite.ToClient, ___handle), true, _attachedToEntityId: sender.entityId);
            return false;
        }
    }

    private static readonly FieldInfo ParentPosition = AccessTools.Field(typeof(TileEntityPowered), "parentPosition");

    private static void SyncButtonParent(TileEntityPowered powered)
    {
        if (!ConnectionManager.Instance.IsServer || !(powered is TileEntityButtonPush tile) ||
            !(tile.GetPowerItem() is PowerPushButton button)) return;
        Vector3i parent = button.Parent != null ? button.Parent.Position : new Vector3i(-9999, -9999, -9999);
        if (tile.GetParent() == parent) return;
        ParentPosition.SetValue(tile, parent);
        tile.SetModified();
    }

    [HarmonyPatch(typeof(NetPackageWireActions), "ProcessPackage")]
    public class WireUpdate
    {
        static void Postfix(World _world, Vector3i ___tileEntityPosition,
            NetPackageWireActions.WireActions ___currentOperation)
        {
            if (_world != null && (___currentOperation == NetPackageWireActions.WireActions.SetParent ||
                ___currentOperation == NetPackageWireActions.WireActions.RemoveParent))
                SyncButtonParent(_world.GetTileEntity(___tileEntityPosition) as TileEntityPowered);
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

    [HarmonyPatch(typeof(XUiC_PowerTriggerOptions), "OnClose")]
    public class OptionsClose
    {
        static void Prefix(XUiC_PowerTriggerOptions __instance)
        {
            if (ConnectionManager.Instance.IsClient && !XUiC_CameraWindow.hackyIsOpeningMaximizedWindow &&
                __instance.TileEntity is TileEntityButtonPush tile)
                tile.SendClosingOptions();
        }

        static void Finalizer(XUiC_PowerTriggerOptions __instance)
        {
            if (__instance.TileEntity is TileEntityButtonPush tile) tile.FinishClosingOptions();
        }
    }
}
