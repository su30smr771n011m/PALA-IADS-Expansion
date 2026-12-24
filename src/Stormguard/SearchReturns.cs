using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

// 0.35.3 calls CanSeeRadarReturn after the native terrain and cone tests.
// RadarParams is a struct. Only the return being evaluated sees this scale.
[HarmonyPatch(typeof(Radar), nameof(Radar.CanSeeRadarReturn))]
internal static class SearchReturns
{
    // In 0.35.3 an aircraft's RadarJammer changes its return strength.
    // A failed scan under ECM need not send a JamEvent to the missile.
    // Observe the native result without substituting a detection threshold.
    static void Postfix(Radar __instance,IRadarReturn radarReturn,bool __result)
    {
        if(__result || !(radarReturn is Aircraft target) || !target ||
           (target.GetECMIntensity()<=.00001f && !__instance.IsJammed()))return;
        var owner=__instance.GetAttachedUnit();
        if(owner is GroundVehicle && owner && owner.IsServer &&
           owner.TryGetComponent<RamIlluminator>(out var panel) && panel.Sensor==__instance)
            panel.MissedUnderEcm(target);
    }

    static bool Prefix(Radar __instance, IRadarReturn radarReturn, float dist, float clutterFactor, ref bool __result)
    {
        var owner = __instance.GetAttachedUnit();
        if (!owner || !owner.definition || !(radarReturn is Unit contact) || !contact) return true;
        var p = __instance.RadarParameters;
        switch (owner.definition.jsonKey) {
            case Stormguard.Key:
                p.maxRange = BalanceRules.StormScale(contact.RCS);
                break;
            case Stormguard.WatchKey:
                if (dist > BalanceRules.WatchLimit) { __result = false; return false; }
                p.maxRange = BalanceRules.WatchScale(contact.RCS);
                break;
            default: return true;
        }
        var origin = __instance.GetScanPoint();
        __result = origin && radarReturn.GetRadarReturn(origin.position, __instance, owner,
            dist, clutterFactor, p, true) >= p.minSignal && !__instance.IsJammed();
        return false;
    }
}

// The faction database collapses observations from different sources. Preserve
// provenance for one observation window without editing the shared track or the
// contact. A newer, more accurate update always wins, including same-tick scans.
[HarmonyPatch(typeof(TargetDetector), "DetectTarget")]
internal static class CueQuality
{
    sealed class Source
    {
        internal float Watch = float.NegativeInfinity, Other = float.NegativeInfinity;
    }
    static readonly ConditionalWeakTable<TrackingInfo,Source> observations = new();

    static void Postfix(TargetDetector __instance, Unit target)
    {
        var observer = __instance.GetAttachedUnit();
        if (!observer || !observer.IsServer || !target || !observer.NetworkHQ ||
            !observer.NetworkHQ.trackingDatabase.TryGetValue(target.persistentID, out var track) || track == null) return;
        var source = observations.GetOrCreateValue(track);
        if (observer.definition && observer.definition.jsonKey == Stormguard.WatchKey)
            source.Watch = track.lastSpottedTime;
        else source.Other = track.lastSpottedTime;
    }

    internal static bool WarningOnly(TrackingInfo track) =>
        observations.TryGetValue(track, out var source) && track.lastSpottedTime <= source.Watch &&
        track.lastSpottedTime - source.Other >= BalanceRules.ScanSeconds;
}

// A range-proportional minimum in CombatAI is insufficient on close contacts.
// Reject below-floor candidates before the turret commits, then check at the tube.
[HarmonyPatch(typeof(Turret), "AssessTargetPriority")]
internal static class StormAltitude
{
    static bool Prefix(Unit ___attachedUnit, Unit targetCandidate) =>
        !___attachedUnit || !___attachedUnit.definition || ___attachedUnit.definition.jsonKey != Stormguard.Key ||
        (targetCandidate && WardErPolicy.AboveFloor(targetCandidate.radarAlt));
}

public static class RoundDrag
{
    // Thunderclap is in a separate assembly. The factory passes its own clone.
    public static AnimationCurve Ram57(AnimationCurve curve) => Scale(curve, BalanceRules.Drag57);

    internal static AnimationCurve Scale(AnimationCurve source, float gain)
    {
        var keys = source.keys;
        for (int i = 0; i < keys.Length; i++) {
            keys[i].value *= gain;
            keys[i].inTangent *= gain;
            keys[i].outTangent *= gain;
        }
        return new AnimationCurve(keys) { preWrapMode = source.preWrapMode, postWrapMode = source.postWrapMode };
    }
}
