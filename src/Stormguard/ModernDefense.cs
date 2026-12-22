using System.Collections.Generic;
using HarmonyLib;

namespace LocalStormguard;

// The two sensors finish independently and share a list which ChooseTarget
// consumes. A blank optical scan can otherwise drop a radar contact mid-lift.
[HarmonyPatch(typeof(Turret), "Turret_OnCompleteScan")]
internal static class ModernDefense
{
    private static void Prefix(Turret __instance, Unit ___attachedUnit, bool ___manual, List<Unit> ___potentialTargets)
    {
        if (___manual || ___potentialTargets==null || ___potentialTargets.Count != 0 || !___attachedUnit || !Stormguard.Modern ||
            ___attachedUnit.definition != Stormguard.Modern || !___attachedUnit.LocalSim ||
            !(__instance.GetTarget() is Missile incoming) || !incoming || incoming.disabled ||
            !__instance.TryGetComponent<ModernArray>(out var rig) || !rig.Ready) return;
        if (StillDetected(___attachedUnit, rig.Search, incoming))
            ___potentialTargets.Add(incoming);
        // Run the ordinary selection, threat scoring and fire gates again.
        // No timer or cached candidate can survive the next radar list clear.
    }

    internal static bool StillDetected(Unit owner, Radar radar, Missile incoming)
    {
        if (!owner || !incoming || incoming.disabled || !radar || !radar.activated || !radar.IsOperational() || radar.IsJammed() ||
            radar.detectedTargets==null || !radar.detectedTargets.Contains(incoming) || !owner.NetworkHQ || !incoming.NetworkHQ ||
            incoming.NetworkHQ == owner.NetworkHQ || !incoming.targetID.IsValid) return false;
        if (!UnitRegistry.TryGetUnit(incoming.targetID, out Unit defended) || !defended || defended.disabled ||
            defended is Missile || defended.NetworkHQ != owner.NetworkHQ) return false;
        var track = owner.NetworkHQ.GetTrackingData(incoming.persistentID);
        return track != null && track.Observed() && track.TryGetUnit(out var current) && current==incoming;
    }
}
