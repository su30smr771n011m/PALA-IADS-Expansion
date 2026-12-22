using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

// The stock handoff replaces a compact cargo proxy with an ordinary vehicle
// under the C-75's tail. Retain the same packed pose on this instance alone.
// No change to the root, wheels' physics, frame, release speed or collision layers.
[HarmonyPatch]
internal sealed class StormguardExit : MonoBehaviour
{
    private GroundVehicle vehicle;
    private Transform plane, turret, sight;
    private Vector3 original, optic;
    private readonly List<Transform> lower = new List<Transform>();
    private readonly List<Vector3> lowerPositions = new List<Vector3>();
    private bool restoring;
    private float elapsed, extra;

    [HarmonyPostfix,HarmonyPatch(typeof(GroundVehicle),nameof(GroundVehicle.UserCode_RpcAirdrop_512856946))]
    private static void Air(GroundVehicle __instance, Unit __0) => Begin(__instance,__0);

    [HarmonyPostfix,HarmonyPatch(typeof(GroundVehicle),nameof(GroundVehicle.DeployFromRamp))]
    private static void Ground(GroundVehicle __instance, Unit __0)
    {
        Begin(__instance,__0);
        if (!__instance || __instance.enabled || __instance.disabled || !Inside(__instance,__0) || !__instance.definition ||
            !SupportCargo.Matches(__instance.definition) ||
            !__instance.TryGetComponent<SupportVehicle>(out var rig)) return;
        // In full physics the C-75 owns its tail through partLookup. Its
        // transform is no longer a child of the fuselage, unlike the prefab.
        var tail=__0.transform.Find("tail");
        if (!tail && __0.GetAllParts() is List<UnitPart> parts)
            foreach (var part in parts)
                if (part && part.parentUnit==__0 && part.name=="tail" && !part.IsDetached())
                {
                    tail=part.transform;
                    break;
                }
        var top=rig.Panel ? rig.Panel : rig.Cabin;
        // The convex tail collider intrudes under the visible ceiling. Preserve
        // floor, wheels, ramp, hull and any existing pair exemptions. Ground only.
        if(!tail || !top || !tail.TryGetComponent<MeshCollider>(out var skin) ||
           !skin.enabled || !top.enabled || Physics.GetIgnoreCollision(top,skin)) return;
        var guard=__instance.gameObject.AddComponent<SupportRamp>();
        guard.StartExit(__instance,__0.transform,top,skin);
    }

    private static bool Inside(GroundVehicle vehicle,Unit carrier)
    {
        if (!vehicle || !carrier || !(carrier is Aircraft) || !carrier.definition ||
            carrier.definition.jsonKey!="CargoJet1" || Encyclopedia.Lookup==null ||
            !Encyclopedia.Lookup.TryGetValue("CargoJet1",out var stock) || carrier.definition!=stock) return false;
        return carrier.transform.InverseTransformPoint(vehicle.transform.position).z > -27f;
    }

    private static void Begin(GroundVehicle unit,Unit owner)
    {
        if (!Stormguard.Definition || !unit || unit.enabled || unit.disabled || unit.definition!=Stormguard.Definition ||
            !Inside(unit,owner) ||
            !unit.TryGetComponent<StormguardRig>(out var rig) || !rig.Turret || unit.GetComponent<StormguardExit>()) return;
        var pivot=rig.Turret.transform;
        var eye=pivot.Find("EOIR");
        if (!eye || pivot.parent!=unit.transform) return;
        var stage=unit.gameObject.AddComponent<StormguardExit>();
        stage.vehicle=unit;
        stage.plane=owner.transform;
        stage.turret=pivot;
        stage.original=pivot.localPosition;
        stage.sight=eye;
        stage.optic=eye.localPosition;
        foreach (Transform child in unit.transform)
        {
            if (child.name!="Hull" && child.name!="Tracks" && !child.name.StartsWith("Wheel_",StringComparison.Ordinal)) continue;
            stage.lower.Add(child);
            stage.lowerPositions.Add(child.localPosition);
        }
        stage.Step(0f);
    }

    private void FixedUpdate() => Step(Time.fixedDeltaTime);
    private void Step(float dt)
    {
        if (!vehicle || vehicle.disabled || vehicle.enabled || !turret || !sight)
        {
            Finish();
            return;
        }
        if (!restoring && plane)
        {
            Vector3 local=plane.InverseTransformPoint(vehicle.transform.position);
            if (local.z > -27f)
            {
                // All coordinates are in the carrier's frame so a world rebase
                // cannot end the hold. As the vehicle falls it needs less tuck.
                float depth=1.11511f-local.z;
                float fall=Mathf.Max(0f,-.94585f-local.y);
                extra=Mathf.Max(0f,.40f*Mathf.Clamp01((depth-15.25f)/2f)-fall);
                Pose(1f);
                return;
            }
        }
        restoring=true;
        elapsed+=dt;
        if (elapsed>=.65f) Finish();
        else Pose(1f-Mathf.SmoothStep(0f,1f,elapsed/.65f));
    }

    private void Pose(float stowed)
    {
        // The two turret boxes and rack box follow their parent transforms.
        // Keep the optic at its own packed height when the rack goes lower.
        if (turret) turret.localPosition=original+new Vector3(0,-1.08f-extra,.1684f)*stowed;
        if (sight) sight.localPosition=optic+new Vector3(0,-1.655f+extra,2.335f)*stowed;
        for(int i=0;i<lower.Count;i++)
            if(lower[i]) lower[i].localPosition=lowerPositions[i]+new Vector3(0,lower[i].name=="Hull"?-.24f:0,.1684f)*stowed;
    }

    private void Finish()
    {
        enabled=false;
        Destroy(this);
    }
    private void OnDisable() => Pose(0f);
}

internal sealed class SupportRamp : MonoBehaviour
{
    private GroundVehicle unit;
    private Transform carrier;
    private Collider roof, tail;
    internal void StartExit(GroundVehicle vehicle,Transform plane,Collider top,Collider skin)
    {
        unit=vehicle;
        carrier=plane;
        roof=top;
        tail=skin;
        Physics.IgnoreCollision(roof,tail,true);
    }
    private void FixedUpdate()
    {
        if(unit && !unit.disabled && !unit.enabled && carrier && tail && roof &&
            carrier.InverseTransformPoint(unit.transform.position).z > -27f) return;
        enabled=false;
        Destroy(this);
    }
    private void OnDisable()
    {
        if (roof && tail) Physics.IgnoreCollision(roof,tail,false);
    }
}
