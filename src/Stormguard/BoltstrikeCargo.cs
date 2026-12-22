using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace LocalStormguard;

[HarmonyPatch]
internal static class BoltstrikeCargo
{
    private const float PayloadMass=40000f;
    private const float PackedHeight=3.87f;
    private static readonly Vector3 Bay=new Vector3(7f,4.5f,20.5f);
    // Keep the hull facing forward for native deployment. Center the folded
    // turret and tracks in an 8.90 m rectangle, including the front overhang.
    private static readonly Vector3 Offset=new Vector3(0f,.001f,.05872021f);
    private static readonly AccessTools.FieldRef<GroundVehicle,GameObject> Frame=
        AccessTools.FieldRefAccess<GroundVehicle,GameObject>("parachuteSystem");
    private static readonly AccessTools.FieldRef<Parachute,float> Canopy=
        AccessTools.FieldRefAccess<Parachute,float>("canopyMass");
    private static readonly AccessTools.FieldRef<Parachute,float> Spring=
        AccessTools.FieldRefAccess<Parachute,float>("lineSpring");

    internal static void Configure(VehicleDefinition def)
    {
        // An inactive template can have no active parts when CacheMass runs.
        def.mass=PayloadMass;
        if(def.IsAirdroppable)return;
        if(Encyclopedia.Lookup.TryGetValue("6x6_1_APC",out var donor) && donor && donor.unitPrefab &&
            donor.unitPrefab.TryGetComponent<GroundVehicle>(out var apc) && Frame(apc) &&
            Frame(apc).GetComponent<CargoDeploymentSystem>())
            Frame(def.unitPrefab.GetComponent<GroundVehicle>())=Frame(apc);
    }

    [HarmonyPostfix,HarmonyPatch(typeof(UnitDefinition),nameof(UnitDefinition.CacheMass))]
    private static void Mass(UnitDefinition __instance)
    {
        if(Stormguard.Modern && __instance==Stormguard.Modern)__instance.mass=PayloadMass;
    }

    // Built-in C-75 scenarios use the same initial reserve as Thunderclap.
    // Keep explicit stock, depot checks and custom mission rules intact.
    [HarmonyPostfix,HarmonyPatch(typeof(FactionHQ),"OnMissionLoad")]
    private static void Stock(FactionHQ __instance,Mission __0)
    {
        var def=Stormguard.Modern;
        if(!def || !__instance.IsServer || GameManager.gameState==GameState.Editor ||
           __instance.ignoreCargoSupply || __instance.reserveVehicles<=0 ||
           __0==null || !__0.LoadKey.HasValue ||
           !ReferenceEquals(__0.LoadKey.Value.Group,MissionGroup.BuiltIn) ||
           __instance.VehicleSupply.ContainsKey(def))return;
        __0.GetFactionFromHq(__instance,out var faction);
        bool transport=false;
        foreach(var supply in faction.supplies)
        {
            if(supply.UnitType==Stormguard.ModernKey)return;
            if(supply.UnitType=="CargoJet1" && supply.Count>0)transport=true;
        }
        if(transport)__instance.ModifyUnitSupply(def,Math.Min(2,__instance.reserveVehicles));
    }

    private static float MenuHeight(float height,UnitDefinition def,CargoLimits limits) =>
        Stormguard.Modern && def==Stormguard.Modern && limits.dimensions==Bay ? PackedHeight : height;
    private static float BayHeight(float height,UnitDefinition def,UnitCargo bay) =>
        MenuHeight(height,def,bay.CargoLimits);

    // Leave the height read in place. The separate C75.Cargo plugin replaces
    // just that instruction for Stormguard. Our M-only filter runs on its result
    // and never mutates the shared definition, bay limits or cargo inventory.
    [HarmonyPatch]
    private static class FoldedHeight
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CargoManagerUI),"CanFit");
            yield return AccessTools.Method(typeof(UnitCargo),nameof(UnitCargo.TryAddUnit));
        }

        [HarmonyTranspiler,HarmonyBefore("local.c75.stormguard.cargo")]
        private static IEnumerable<CodeInstruction> Height(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            var field=AccessTools.Field(typeof(UnitDefinition),"height");
            bool menu=__originalMethod.DeclaringType==typeof(CargoManagerUI);
            var filter=AccessTools.Method(typeof(BoltstrikeCargo),menu?nameof(MenuHeight):nameof(BayHeight));
            foreach(var op in instructions)
            {
                yield return op;
                if(op.opcode!=OpCodes.Ldfld || !Equals(op.operand,field))continue;
                // CanFit(limits, mass, def) is static, TryAddUnit(def) is not.
                yield return new CodeInstruction(menu?OpCodes.Ldarg_2:OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call,filter);
            }
        }
    }

    // CarriedUnit.Initialize makes a flat set of renderer copies. The inactive
    // provider root hides most of the children from its active-only traversal.
    [HarmonyPostfix,HarmonyPatch(typeof(CarriedUnit),nameof(CarriedUnit.Initialize))]
    private static void Pack(CarriedUnit __instance,UnitDefinition __0,UnitCargo __2)
    {
        if(!Stormguard.Modern || __0!=Stormguard.Modern || __2.CargoLimits.dimensions!=Bay)return;
        var root=__0.unitPrefab.transform;
        var rig=root.GetComponentInChildren<ModernArray>(true);
        var mount=__instance.transform;
        var inverse=Quaternion.Inverse(root.rotation);
        var turret=rig.transform;
        var reverse=turret.parent.rotation*Quaternion.Euler(0f,180f,0f)*Quaternion.Inverse(turret.rotation);
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var node=filter.transform;
            if(node!=root && node.name!="tracks" && !node.IsChildOf(rig.transform))continue;
            if(!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) ||
               !renderer.enabled || renderer.forceRenderingOff || !renderer.sharedMaterial)continue;
            var piece=mount.Find(node.name);
            if(!piece)
            {
                var copy=new GameObject(node.name){layer=mount.gameObject.layer};
                piece=copy.transform;
                piece.SetParent(mount,false);
                copy.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                copy.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
            }
            var p=node.position;
            var q=node.rotation;
            // Project both the hinge and its nested scanner into vehicle space.
            // The forward sight is already in its neutral 26-degree transit pose.
            if(node.IsChildOf(rig.Fold))
            {
                var hinge=rig.Fold;
                var rotate=hinge.parent.rotation*Quaternion.Euler(-90f,0f,0f)*Quaternion.Inverse(hinge.rotation);
                p=hinge.position+rotate*(p-hinge.position);
                q=rotate*q;
            }
            else if(node==rig.DoorL || node==rig.DoorR)
                q=node.parent.rotation*Quaternion.Euler(0f,0f,node==rig.DoorL?-90f:90f);
            if(node.IsChildOf(turret))
            {
                p=turret.position+reverse*(p-turret.position);
                q=reverse*q;
            }
            piece.SetLocalPositionAndRotation(root.InverseTransformPoint(p)+Offset,inverse*q);
            piece.localScale=node.lossyScale;
        }
    }

    // The stock coroutine continually points the turret forward while stowed.
    // A vehicle leaving the C-75 is already facing aft on the fixed bearing.
    // Keep ordinary ground stow and all other vehicles on the native coroutine.
    [HarmonyPrefix,HarmonyPatch(typeof(Turret),"StowForward")]
    private static bool KeepTransportPose(Turret __instance)
    {
        if(!Stormguard.Modern)return true;
        var owner=__instance.GetAttachedUnit();
        return !owner || owner.enabled || owner.definition!=Stormguard.Modern;
    }

    [HarmonyPostfix,HarmonyPatch(typeof(GroundVehicle),nameof(GroundVehicle.DeployFromRamp))]
    private static void Ramp(GroundVehicle __instance)
    {
        if(!Stormguard.Modern || __instance.definition!=Stormguard.Modern)return;
        var rig=__instance.GetComponentInChildren<ModernArray>(true);
        __instance.StowTurrets(true);
        rig.SnapForTransport();
        rig.StartCoroutine(ClearRamp(__instance));
    }

    private static IEnumerator ClearRamp(GroundVehicle vehicle)
    {
        while(vehicle && !vehicle.disabled && !vehicle.enabled)yield return null;
        if(vehicle && !vehicle.disabled && !vehicle.IsSlung())vehicle.StowTurrets(false);
    }

    [HarmonyPostfix,HarmonyPatch(typeof(CargoDeploymentSystem),nameof(CargoDeploymentSystem.Initialize))]
    private static void Drop(CargoDeploymentSystem __instance,Unit attachedUnit,
        List<Parachute> ___listParachutes,ref float ___radialStiffness)
    {
        if(!Stormguard.Modern || !(attachedUnit is GroundVehicle vehicle) ||
           vehicle.definition!=Stormguard.Modern || __instance.transform.parent!=vehicle.transform)return;
        // RpcAirdrop stows the turret before this callback. The native frame
        // releases it on landing. Match the 45's six-chute load on this clone only.
        vehicle.GetComponentInChildren<ModernArray>(true).SnapForTransport();
        if(___listParachutes==null || ___listParachutes.Count!=6 || ___radialStiffness!=70000f)return;
        foreach(var chute in ___listParachutes)
            if(!chute || !chute.transform.IsChildOf(__instance.transform) ||
                Canopy(chute)!=40f || Spring(chute)!=2000f)return;
        const float ratio=PayloadMass/19500f;
        foreach(var chute in ___listParachutes)
        {
            Canopy(chute)*=ratio;
            Spring(chute)*=ratio;
        }
        ___radialStiffness*=ratio;
    }
}
