using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LocalT9K45;

// Preserve the native detector callbacks, CombatAI scoring, turret solution, firing,
// ammunition and short-range gun preference. RAM-57 commands live on its launcher.
internal static class Stations
{
    private static readonly AccessTools.FieldRef<MissileLauncher,int> Next =
        AccessTools.FieldRefAccess<MissileLauncher,int>("currentCell");

    private static T45Rig Rig(Unit owner)
        => owner && owner.definition && owner.definition == Vehicle.Definition ? owner.GetComponent<T45Rig>() : null;

    private static bool Available(WeaponStation w) =>
        w != null && w.WeaponInfo && w.Ammo > 0 && !w.Reloading;

    private static bool Sees(TargetDetector sensor,Unit candidate)
    {
        var point = sensor ? sensor.GetScanPoint() : null;
        return point && Clearance.Visible(point.position,candidate);
    }

    private static bool Eligible(T45Rig rig, Unit owner, Unit target) =>
        rig.Unit && rig.Ready && target && target.definition && !target.disabled && target.NetworkHQ &&
        (!(target is Missile flight) || flight.GetWeaponInfo()) &&
        owner.NetworkHQ && target.NetworkHQ != owner.NetworkHQ &&
        (Sees(rig.Optical,target) || Sees(rig.Search,target));

    [HarmonyPatch(typeof(Turret), "AssessTargetPriority")]
    private static class SelectStation
    {
        private static bool Prefix(Turret __instance, Unit targetCandidate, ref float priorityThreshold, bool ___manual,
            ref Unit ___target, ref WeaponStation ___currentWeaponStation)
        {
            var owner = __instance.GetAttachedUnit();
            var rig = Rig(owner);
            if (!rig) return true;
            if (!Eligible(rig,owner,targetCandidate)) return false;
            var track = owner.NetworkHQ.GetTrackingData(targetCandidate.persistentID);
            if (track == null || !track.TryGetUnit(out var tracked) || tracked != targetCandidate) return false;
            var stations = __instance.GetWeaponStations();
            if (stations == null || stations.Length < 2) return false;
            var d = (targetCandidate.transform.position - __instance.transform.position).magnitude;
            var gun = stations[0];
            var missile = stations[1];
            if (d>Round.Range) return false;
            bool ground = Engagement.Surface(targetCandidate);
            // The tracking panel turns with the guns. Don't turn it away from
            // an active RAM-57 assignment for an opportunistic ground shot.
            if (ground && (targetCandidate is Ship || rig.Commands?.HasAssignments == true)) return false;
            float Score(WeaponStation w)
            {
                var result = CombatAI.AnalyzeTarget(w,owner,track,out _,0f,d,1.2f);
                return result.opportunity * (1f + result.threat);
            }
            float gunScore = Available(gun) && Engagement.InGunRange(d,gun.WeaponInfo.targetRequirements.maxRange,gun.Ammo) ? Score(gun) : 0;
            bool close = gunScore > 0 && d < gun.WeaponInfo.targetRequirements.maxRange * .875f;
            bool settling = !ground && rig.Settling(targetCandidate) && targetCandidate is Missile incoming &&
                track.Observed() && incoming.targetID.TryGetUnit(out var ally) && ally && !ally.disabled &&
                ally.NetworkHQ == owner.NetworkHQ && !(ally is Missile);
            float missileScore = 0f;
            if (!ground && (!close || settling) && Available(missile) &&
                (___manual || (!LocalStormguard.StrikeReport.Pending(owner,targetCandidate) &&
                    !LocalStormguard.RelayCoordination.Full(owner,targetCandidate))) &&
                d >= missile.WeaponInfo.targetRequirements.minRange && rig.Commands != null && rig.Commands.CanAssign(targetCandidate,false,out var assigned))
            {
                settling &= assigned == 0;
                var value = Score(missile) / (1+3*assigned);
                if (value > 0 && LaunchChoice.Allow(owner,targetCandidate)) missileScore = value;
            }
            float score = Engagement.Rank(gunScore,missileScore,close,settling,out bool useMissile);
            if (Engagement.Prefer(score,ground,priorityThreshold,___target && Engagement.Surface(___target)))
            {
                ___target = targetCandidate;
                ___currentWeaponStation = useMissile ? missile : gun;
                priorityThreshold = score;
                rig.LastContact = Time.time;
            }
            return false;
        }
    }

    // Radar and visual searches finish independently. An empty optical pass
    // between valid radar scans must not drop an otherwise current target.
    [HarmonyPatch(typeof(Turret),"Turret_OnCompleteScan")]
    private static class Scan
    {
        private static bool Prefix(Turret __instance, List<Unit> ___potentialTargets)
        {
            if (___potentialTargets.Count!=0 || !__instance.GetTarget()) return true;
            var owner = __instance.GetAttachedUnit();
            var rig = Rig(owner);
            if (!rig || Time.time-rig.LastContact>1.05f || !Available(__instance.GetWeaponStation())) return true;
            var target = __instance.GetTarget();
            return !Eligible(rig,owner,target) || owner.NetworkHQ.GetTrackingData(target.persistentID)?.Observed() != true;
        }
    }

    // A native radar job can complete after the player has silenced the emitter.
    [HarmonyPatch(typeof(Radar), nameof(Radar.CanSeeRadarReturn))]
    private static class Silent
    {
        private static bool Prefix(Radar __instance,IRadarReturn radarReturn,float dist,float clutterFactor,ref bool __result)
        {
            var rig=Rig(__instance.GetAttachedUnit());
            if (!rig || __instance!=rig.Search)return true;
            __result=rig.Radiating && rig.Commands!=null &&
                rig.Commands.Measure(radarReturn,dist,clutterFactor);
            return false;
        }
    }

    // Stock multi-weapon vehicles check the current turret station only. Include
    // all locally supported panel tracks in the game's vehicle radar indication.
    [HarmonyPatch(typeof(Unit), nameof(Unit.CheckIsTarget))]
    private static class TrackWarning
    {
        private static void Postfix(Unit __instance, Unit candidate, ref bool __result)
        {
            var rig=Rig(__instance);
            if (!rig || !__instance.LocalSim) return;
            __result=rig.Radiating && !rig.Search.IsJammed() &&
                (rig.Search.CheckIsTarget(candidate) || (__result && rig.Commands!=null && rig.Commands.PanelSeen(candidate) && rig.Search.detectedTargets.Contains(candidate)));
        }
    }

    [HarmonyPatch(typeof(MissileLauncher), nameof(MissileLauncher.Fire))]
    private static class Launch
    {
        private static bool Prefix(MissileLauncher __instance, Unit owner, Unit target, Transform[] ___launchTransforms)
        {
            if (__instance.missile != Round.Definition || !Round.Definition || !owner || !owner.LocalSim) return true;
            var rig = Rig(owner);
            if (!rig || !rig.CanLaunch(target) || rig.Commands == null || !rig.Commands.CanAssign(target,true,out _)) return false;
            float d = (target.transform.position-owner.transform.position).magnitude;
            if (d > Round.Range || d < Round.Info.targetRequirements.minRange) return false;
            // Native partial resupply does not rewind the launch index.
            int cell=Mathf.Clamp(12-__instance.ammo,0,11);
            if(!LaunchChoice.Allow(owner,target))return false;
            if(!Clearance.Rail(owner,___launchTransforms[cell],target)){
                return false;
            }
            Next(__instance) = cell;
            return true;
        }
        private static void Postfix(MissileLauncher __instance, Unit owner)
        {
            if (Round.Definition && __instance.missile == Round.Definition) Rig(owner)?.UpdateCaps();
        }
    }
}
