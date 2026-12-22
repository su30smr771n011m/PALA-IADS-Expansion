using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;

namespace LocalT9K45;

internal static class ThermalSight
{
    internal const float VisualLimit = 8000f;
    internal const float SpeedLimit = 2000f;
    private static readonly AccessTools.FieldRef<Unit,List<IRSource>> Sources =
        AccessTools.FieldRefAccess<Unit,List<IRSource>>("IRSources");
    private static readonly AccessTools.FieldRef<JetNozzle,IRSource> JetHeat =
        AccessTools.FieldRefAccess<JetNozzle,IRSource>("irSource");
    private static readonly AccessTools.FieldRef<JetNozzle,float> DryMax =
        AccessTools.FieldRefAccess<JetNozzle,float>("IRMax");
    private static readonly AccessTools.FieldRef<Turbojet,JetNozzle[]> JetNozzles =
        AccessTools.FieldRefAccess<Turbojet,JetNozzle[]>("nozzles");
    private static readonly AccessTools.FieldRef<Turbofan,JetNozzle[]> FanNozzles =
        AccessTools.FieldRefAccess<Turbofan,JetNozzle[]>("nozzles");

    private static float DryLimit(Aircraft aircraft, IRSource source)
    {
        // Complex physics removes attached AeroParts from the root transform.
        // The engine registry and each engine's nozzle references survive that.
        foreach (var engine in aircraft.engineStates)
        {
            var jets = engine is Turbojet jet && jet ? JetNozzles(jet) :
                       engine is Turbofan fan && fan ? FanNozzles(fan) : null;
            if (jets == null) continue;
            foreach (var nozzle in jets)
                if (nozzle && JetHeat(nozzle) == source) return DryMax(nozzle);
        }
        return source.intensity;
    }

    private static float Reach(Aircraft aircraft)
    {
        // GetIRSource picks a random entry, including decoys. Inspect the
        // registered sources directly, retaining the brightest attached engine.
        // Use Unit.GetIRSource's offset bound without changing its source list.
        var sources = Sources(aircraft);
        if (sources == null || sources.Count == 0) return 0f;
        float best = 0f;
        foreach (var source in sources)
        {
            if (source == null || source.flare || !(source.intensity > 0f) ||
                !source.transform || FastMath.OutOfRange(source.transform.position,
                                                         aircraft.transform.position,100f)) continue;
            var part = source.transform.GetComponentInParent<UnitPart>(true);
            if (part && (part.parentUnit != aircraft || part.IsDetached())) continue;
            best = Mathf.Max(best, ThermalResponse.Reach(source.intensity, DryLimit(aircraft,source)));
        }
        return best;
    }

    internal static float AircraftRange(Vector3 origin, Aircraft aircraft)
    {
        var level = NetworkSceneSingleton<LevelInfo>.i;
        var target = aircraft.transform;
        float aspect = Vector3.Dot(target.forward, (target.position - origin).normalized);
        return ThermalResponse.Range(Reach(aircraft), aircraft.GetVisibility(), aspect,
            level ? level.conditions : 0f, level ? level.cloudHeight : 0f,
            origin.y - Datum.LocalSeaY, target.position.y - Datum.LocalSeaY);
    }

    internal static bool InRange(TargetDetector optic, Unit target)
    {
        if (!optic || !optic.activated || !optic.IsOperational() || !optic.GetScanPoint() ||
            !target || target.disabled || target.speed > SpeedLimit) return false;
        var origin = optic.GetScanPoint().position;
        if (target is Aircraft aircraft)
            return FastMath.InRange(origin, aircraft.transform.position, AircraftRange(origin, aircraft));
        return FastMath.InRange(origin, target.transform.position, VisualLimit) && optic.InVisualRange(target);
    }

    // VisualCheck has both a grid radius and a visibility gate. Change both
    // only on this model's EO head. Keep the server's normal search cadence,
    // asynchronous terrain rays, completed detection events and HQ reporting.
    [HarmonyPatch(typeof(TargetDetector), "VisualCheck")]
    private static class Scan
    {
        private static bool Prefix(TargetDetector __instance, List<Unit> ___unitsInRange)
        {
            var owner = __instance.GetAttachedUnit();
            if (!owner || !Vehicle.Definition || owner.definition != Vehicle.Definition) return true;
            var rig = owner.GetComponent<T45Rig>();
            if (!rig || rig.Optical != __instance) return true;
            if (!rig.Ready || !__instance.IsOperational() || !__instance.activated) return false;
            var requests = DetectorManager.GetLoSRequests();
            BattlefieldGrid.GetUnitsInRangeNonAlloc(__instance.GetScanPoint().GlobalPosition(),
                                                    ThermalResponse.SearchRadius, ___unitsInRange);
            foreach (var target in ___unitsInRange)
                if (target && !(target is Scenery) && target.NetworkHQ != owner.NetworkHQ &&
                    !__instance.detectedTargets.Contains(target) && InRange(__instance, target))
                    requests.Add(new DetectionRequest(__instance, target, null, 0f, 0f));
            return false;
        }
    }
}
