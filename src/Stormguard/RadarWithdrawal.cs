using System;
using System.Collections.Generic;
using HarmonyLib;

namespace LocalStormguard;

// Optional. Call on a live source's server-side transition out of the HQ list.
// No polling, patches, forced assignments or synthetic destruction events.
internal static class RadarWithdrawal
{
    static readonly Action<FireControl,Unit> Reacquire =
        AccessTools.MethodDelegate<Action<FireControl,Unit>>(
            AccessTools.Method(typeof(FireControl),"FireControl_OnRadarDisabled"));
    static readonly Action<Turret,TargetDetector> Unsubscribe =
        AccessTools.MethodDelegate<Action<Turret,TargetDetector>>(
            AccessTools.Method(typeof(Turret),"DeregisterTargetDetector"));

    internal static void Release(FactionHQ former,Radar previous)
    {
        if (!former || !previous) return;
        var source=previous.GetAttachedUnit();
        if (!source || !source.IsServer || source.disabled) return; // actual unit loss has its own callbacks

        // The normal loss path expects a destroyed radar to compare equal to
        // null. A retracted, still-live sensor needs its aliases removed first.
        foreach (var control in (List<FireControl>)NativeAccess.Get(former,"fireControls"))
        {
            if (!control || !control.TryGetRadar(out var current) || current!=previous) continue;
            var platform=(Unit)NativeAccess.Get(control,"attachedUnit");
            if (!platform || platform.disabled || platform.NetworkHQ!=former ||
                NativeAccess.Get(control,"targetAcquisitionMode").ToString()!="searchForRadar") continue;
            NativeAccess.Set(control,"radar",null);
            foreach(var turret in (List<Turret>)NativeAccess.Get(control,"turrets"))
            {
                if (!turret) continue;
                var shooter=turret.GetAttachedUnit();
                if (shooter && shooter.radar==previous) shooter.radar=null;
            }
            Reacquire(control,source);
        }

        // Actual detector loss is already publishing this event. For withdrawal
        // alone, release only the direct stock turrets subscribed to this radar.
        if (!previous.IsOperational()) return;
        var subscribers=(Action<TargetDetector>)NativeAccess.Get(previous,"onDisabled",typeof(TargetDetector));
        if (subscribers==null) return;
        foreach (var method in subscribers.GetInvocationList())
        {
            if (!(method.Target is Turret turret) || !turret ||
                method.Method.Name!="Turret_OnTargetDetectorDisabled") continue;
            var shooter=turret.GetAttachedUnit();
            if (!shooter || shooter.disabled || shooter.NetworkHQ!=former || shooter.radar!=previous ||
                NativeAccess.Get(turret,"targetAcquisitionMode").ToString()!="searchForRadar" ||
                !((List<TargetDetector>)NativeAccess.Get(turret,"targetDetectors")).Contains(previous)) continue;
            Unsubscribe(turret,previous);
            shooter.radar=null;
            ((Action<TargetDetector>)method)(previous);
        }
    }
}
