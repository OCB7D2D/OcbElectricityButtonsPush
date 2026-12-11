public class PowerPushButton : PowerTrigger
{

    // ####################################################################
    // ####################################################################

    public override PowerItemTypes PowerItemType => BlockButtonPush.PowerItemType;

    // ####################################################################
    // ####################################################################

    public PowerPushButton GetCircuitRoot()
    {
        var root = this;
        while (root.Parent is PowerPushButton parent)
            root = parent;
        return root;
    }

    private bool IsInstantToggle()
    {
        var root = GetCircuitRoot();
        return root.triggerPowerDelay == TriggerPowerDelayTypes.Instant &&
            (root.triggerPowerDuration == TriggerPowerDurationTypes.Always ||
            root.triggerPowerDuration == TriggerPowerDurationTypes.Triggered);
    }

    // ####################################################################
    // ####################################################################

    public override bool IsActive
    {
        get
        {
            if (parentTriggered) return true;
            var root = GetCircuitRoot();
            return root.parentTriggered || (root.IsInstantToggle() ?
                root.isTriggered : root.isActive);
        }
        // EO IsActive getter
    }
    // EO IsActive property

    // ####################################################################
    // ####################################################################

    /*
    public override void HandlePowerUpdate(bool parentIsOn)
    {
        Log.Out("============= Handle Power Update");
        Log.Out("============= Handle Power Update");
        Log.Out("============= Handle Power Update");
        if (TileEntity != null)
        {
            // Only difference to vanilla is that we pass `IsActive` instead of `isTriggered`
            ((TileEntityPoweredTrigger)TileEntity).Activate(isPowered & parentIsOn, IsActive);

            TileEntity.SetModified();
        }
        for (int index = 0; index < Children.Count; ++index)
        {
            if (Children[index] is PowerTrigger)
            {
                if (Children[index] is PowerTrigger trigger)
                    HandleParentTriggering(trigger);
                Children[index].HandlePowerUpdate(isPowered & parentIsOn);
            }
            else if (IsActive) Children[index].HandlePowerUpdate(isPowered & parentIsOn);
        }
        hasChangesLocal = true;
        HandleSingleUseDisable();
    }
    // EO HandlePowerUpdate
    */

    // ####################################################################
    // ####################################################################

    public void Press()
    {
        var root = GetCircuitRoot();
        root.IsTriggered = root.IsInstantToggle() ? !root.IsTriggered : true;
    }

    public void ResetPushButton()
    {
        var root = GetCircuitRoot();
        root.restoredTimerPending = false;
        root.delayStartTime = -1f;
        root.powerTime = -1f;
        root.isTriggered = root.lastTriggered = root.isActive = false;
        root.UpdateVisualState(root.IsActive);
        root.HandleDisconnectChildren();
        root.SendHasLocalChangesToRoot();
    }

    public void UpdateVisualState(bool enable)
    {
        var world = GameManager.Instance.World;
        BlockValue bv = world.GetBlock(Position);
        if (bv.Block is BlockButtonPush)
        {
            byte previousMeta = bv.meta;
            if (enable) bv.meta |= 0b10;
            else bv.meta &= unchecked((byte)~0b10);
            if (bv.meta != previousMeta) world.SetBlockRPC(Position, bv);
        }
        else if (world.GetChunkFromWorldPos(Position) != null)
        {
            Log.Warning("Cannot update push button indicator at {0}: block is unavailable.", Position);
        }
        foreach (var child in Children)
            if (child is PowerPushButton trigger)
                trigger.UpdateVisualState(enable);
    }

    // ####################################################################
    // ####################################################################

    public override bool IsTriggered
    {
        set
        {
            ResumeRestoredTimer();
            var root = GetCircuitRoot();
            if (IsInstantToggle())
            {
                lastTriggered = isTriggered;
                isTriggered = value;
                if (isTriggered && !lastTriggered)
                {
                    root.UpdateVisualState(root.IsActive);
                    isActive = true;
                }
                SendHasLocalChangesToRoot();
                if (!isTriggered && lastTriggered)
                {
                    root.UpdateVisualState(root.IsActive);
                    HandleDisconnectChildren();
                    isActive = false;
                }
            }
            else
            {
                bool wasActive = root.IsActive;
                if (isTriggered != value)
                {
                    Log.Out("Changed trigger to {0}", value);
                }
                base.IsTriggered = value;
                if (wasActive != root.IsActive) root.UpdateVisualState(root.IsActive);
            }
        }
        // EO IsTriggered setter
    }
    // EO IsTriggered property

    // ####################################################################
    // ####################################################################

    // Persist the state in unused motion-target bits so nested records have a fixed size.
    private const int SavedStateMarker = 0x60000000;
    private const int SavedTriggeredFlag = 0x10000000;
    private const int SavedStateMask = SavedStateMarker | SavedTriggeredFlag;
    private bool restoredTimerPending;

    private void ResumeRestoredTimer()
    {
        if (!restoredTimerPending) return;
        lastPowerTime = UnityEngine.Time.time;
        restoredTimerPending = false;
    }

    public override void read(PooledBinaryReader _br, byte _version)
    {
        base.read(_br, _version);
        int target = (int)TargetType;
        if (TriggerType == TriggerTypes.Motion && (target & SavedStateMarker) == SavedStateMarker)
        {
            isTriggered = (target & SavedTriggeredFlag) != 0;
            TargetType = (TargetTypes)(target & ~SavedStateMask);
        }
        else if (IsInstantToggle())
        {
            isTriggered = _br.ReadBoolean();
        }
        restoredTimerPending = delayStartTime >= 0f || powerTime > 0f;
        if (powerTime == 0f && isActive && !isTriggered) lastTriggered = true;
    }
    // EO read

    public override void write(PooledBinaryWriter _bw)
    {
        if (TriggerType != TriggerTypes.Motion || ((int)TargetType & SavedStateMask) != 0)
            throw new System.InvalidOperationException("Cannot save push button with unsupported trigger settings.");
        var target = TargetType;
        float savedDelay = delayStartTime, savedPowerTime = powerTime;
        try
        {
            float elapsed = restoredTimerPending ? 0f : System.Math.Max(0f, UnityEngine.Time.time - lastPowerTime);
            if (delayStartTime >= 0f) delayStartTime = System.Math.Max(0f, delayStartTime - elapsed);
            else if (powerTime > 0f) powerTime = System.Math.Max(0.001f, powerTime - elapsed);
            TargetType = (TargetTypes)((int)target | SavedStateMarker |
                (isTriggered ? SavedTriggeredFlag : 0));
            base.write(_bw);
        }
        finally
        {
            TargetType = target;
            delayStartTime = savedDelay;
            powerTime = savedPowerTime;
        }
    }
    // EO write

    // ####################################################################
    // ####################################################################

    public override void HandleSingleUseDisable()
    {
        if (IsInstantToggle()) return;
        base.HandleSingleUseDisable();
    }
    // EO HandleSingleUseDisable

    public override void HandleDisconnect()
    {
        restoredTimerPending = false;
        if (!IsInstantToggle())
        {
            delayStartTime = powerTime = -1f;
            isTriggered = lastTriggered = false;
        }
        base.HandleDisconnect();
    }

    public override void CachedUpdateCall()
    {
        if (IsInstantToggle()) return;
        ResumeRestoredTimer();
        if (!IsPowered && delayStartTime >= 0f)
        {
            delayStartTime = powerTime = -1f;
            isTriggered = lastTriggered = false;
        }
        var root = GetCircuitRoot();
        bool wasActive = root.IsActive;
        base.CachedUpdateCall();
        if (wasActive != root.IsActive) root.UpdateVisualState(root.IsActive);
    }
    // EO CachedUpdateCall

    // ####################################################################
    // ####################################################################

    public override void CheckForActiveChange()
    {
        if (powerTime != 0.0) return;
        if (!lastTriggered) return;
        if (isTriggered) return;
        isActive = false;
        var root = GetCircuitRoot();
        root.UpdateVisualState(root.IsActive);
        HandleDisconnectChildren();
        SendHasLocalChangesToRoot();
        powerTime = -1f;
    }
    // EO CheckForActiveChange

    // ####################################################################
    // ####################################################################

}
