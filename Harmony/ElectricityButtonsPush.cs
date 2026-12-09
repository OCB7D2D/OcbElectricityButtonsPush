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

    public static void TriggerPushButton(Vector3i position)
    {
        var te = GameManager.Instance.World.GetTileEntity(position);
        // var item = PowerManager.Instance.GetPowerItemByWorldPos(position);
        if (te is TileEntityPoweredTrigger trigger)
        {
            if (trigger.PowerItem is PowerPushButton btn)
            {
                var root = btn.GetCurcuitRoot();
                root.IsTriggered = !root.IsTriggered;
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
            if (value && __instance.TriggerType != PowerTrigger.TriggerTypes.Switch &&
                __instance.delayStartTime == -1f)
            {
                __instance.isActive = true;
                __instance.SetupDurationTime();
            }
        }

        // ####################################################################
        // ####################################################################

    }
}