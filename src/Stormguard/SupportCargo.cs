using System;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace LocalStormguard;

// Both supports fit the C-75 at centreline. Its forward tandem station cuts
// through either roof. Keep their actual dimensions, payload mass and pose.
[HarmonyPatch]
internal static class SupportCargo
{
    private static readonly Vector3 Bay = new Vector3(7f, 4.5f, 20.5f);
    private static readonly AccessTools.FieldRef<GroundVehicle,GameObject> Frame =
        AccessTools.FieldRefAccess<GroundVehicle,GameObject>("parachuteSystem");
    private static readonly AccessTools.FieldRef<Parachute,float> Canopy =
        AccessTools.FieldRefAccess<Parachute,float>("canopyMass");
    private static readonly AccessTools.FieldRef<Parachute,float> Spring =
        AccessTools.FieldRefAccess<Parachute,float>("lineSpring");

    // Native nearest-controller and nearest-radar searches do not inspect
    // vehicle.enabled. Temporarily withdraw just the newly spawned instance.
    internal sealed class Transit
    {
        private readonly SupportVehicle rig;
        private readonly FireControl controller;
        private FactionHQ removedFrom;

        internal Transit(SupportVehicle rig)
        {
            this.rig=rig;
            if (!rig.Scanner) controller=rig.GetComponentInChildren<FireControl>(true);
            Pause();
        }

        internal void Pause()
        {
            if (removedFrom || !rig.Vehicle.IsServer) return;
            var hq=rig.Vehicle.NetworkHQ;
            if (!hq) return;
            if (rig.Scanner && ((List<Radar>)NativeAccess.Get(hq,"radars")).Contains(rig.Scanner))
                hq.DeregisterRadar(rig.Scanner);
            else if (controller && ((List<FireControl>)NativeAccess.Get(hq,"fireControls")).Contains(controller))
                hq.DeregisterFireControl(controller);
            else return;
            removedFrom=hq;
        }

        internal void Resume()
        {
            if (!removedFrom || removedFrom!=rig.Vehicle.NetworkHQ || rig.Vehicle.disabled) return;
            if (rig.Scanner && !rig.Lookout && !((List<Radar>)NativeAccess.Get(removedFrom,"radars")).Contains(rig.Scanner))
                removedFrom.RegisterRadar(rig.Scanner);
            if (controller && !((List<FireControl>)NativeAccess.Get(removedFrom,"fireControls")).Contains(controller))
                removedFrom.RegisterFireControl(controller);
        }
    }

    // Stock disable notifies the turrets, but leaves the controller holding
    // the same subscribers. Its next scan can overwrite a new controller's
    // assignments. Wait until the stock foreach has finished before removal.
    [HarmonyPostfix,HarmonyPatch(typeof(FireControl),"FireControl_OnUnitDisabled")]
    private static void RetireRelay(FireControl __instance,Unit __0,List<Turret> ___turrets)
    {
        if (!__0 || __0.definition!=Stormguard.Relay || ___turrets==null) return;
        for (int i=___turrets.Count-1;i>=0;--i)
        {
            var t=___turrets[i];
            if(t && t.GetAttachedUnit()) __instance.DeregisterTurret(t);
            else ___turrets.RemoveAt(i);
        }
    }

    // SearchForRadar retries while unlinked. Avoid keeping a radar found in
    // transit after the command post lands outside that radar's service area.
    [HarmonyPrefix,HarmonyPatch(typeof(FireControl),"RegisterRadar")]
    private static bool Link(Unit ___attachedUnit) =>
        !___attachedUnit || ___attachedUnit.definition!=Stormguard.Relay ||
        !___attachedUnit.TryGetComponent<SupportVehicle>(out var rig) || !rig.InTransit;

    internal static bool Matches(UnitDefinition definition) =>
        definition && (definition == Stormguard.Watch || definition == Stormguard.Relay ||
                       definition == Stormguard.Lookout || definition == Stormguard.Static);

    internal static void Configure(VehicleDefinition definition)
    {
        RestoreMass(definition);
        if (definition.IsAirdroppable) return;
        if (!Encyclopedia.Lookup.TryGetValue("6x6_1_APC",out var donor) || !donor || !donor.unitPrefab ||
            !donor.unitPrefab.TryGetComponent<GroundVehicle>(out var ground) || !Frame(ground) ||
            !Frame(ground).GetComponent<CargoDeploymentSystem>()) return;
        Frame(definition.unitPrefab.GetComponent<GroundVehicle>()) = Frame(ground);
        Plugin.Log.LogInfo($"{definition.code} cargo {definition.mass} kg with {Frame(ground).name}.");
    }

    [HarmonyPostfix,HarmonyPatch(typeof(UnitDefinition),nameof(UnitDefinition.CacheMass))]
    private static void RestoreMass(UnitDefinition __instance)
    {
        if (Stormguard.Watch && __instance == Stormguard.Watch) __instance.mass = 46000f;
        if (Stormguard.Relay && __instance == Stormguard.Relay) __instance.mass = 42000f;
        if (Stormguard.Lookout && __instance == Stormguard.Lookout) __instance.mass = 46000f;
        if (Stormguard.Static && __instance == Stormguard.Static) __instance.mass = 42000f;
    }

    // Follow family eligibility for built-in transport missions only. Respect
    // explicit zero stock, custom or saved missions, native depots and reserves.
    [HarmonyPostfix,HarmonyPatch(typeof(FactionHQ),"OnMissionLoad")]
    private static void Stock(FactionHQ __instance, Mission __0)
    {
        if (!__instance.IsServer || GameManager.gameState == GameState.Editor ||
            __instance.ignoreCargoSupply || __instance.reserveVehicles <= 0 ||
            __0 == null || !__0.LoadKey.HasValue ||
            !ReferenceEquals(__0.LoadKey.Value.Group,MissionGroup.BuiltIn)) return;
        __0.GetFactionFromHq(__instance,out var faction);
        bool transport=false, watch=false, relay=false, lookout=false, jammer=false;
        foreach (var supply in faction.supplies)
        {
            if (supply.UnitType=="CargoJet1" && supply.Count>0) transport=true;
            if (supply.UnitType==Stormguard.WatchKey) watch=true;
            if (supply.UnitType==Stormguard.RelayKey) relay=true;
            if (supply.UnitType==Stormguard.LookoutKey) lookout=true;
            if (supply.UnitType==Stormguard.StaticKey) jammer=true;
        }
        if (!transport) return;
        void Seed(VehicleDefinition def)
        {
            if (def && def.IsAirdroppable && !__instance.VehicleSupply.ContainsKey(def))
                __instance.ModifyUnitSupply(def,Math.Min(2,__instance.reserveVehicles));
        }
        if (!watch) Seed(Stormguard.Watch);
        if (!relay) Seed(Stormguard.Relay);
        if (!lookout) Seed(Stormguard.Lookout);
        if (!jammer) Seed(Stormguard.Static);
    }

    private static bool Fits(CargoLimits limits,float mass,UnitDefinition unit) =>
        limits.dimensions == Bay && mass == 0f && unit.IsAirdroppable;

    // AllowedAndFits is also the native server's first check in VetCargo.
    [HarmonyPostfix,HarmonyPatch(typeof(CargoManagerUI),nameof(CargoManagerUI.AllowedAndFits))]
    private static void Available(CargoLimits __0,float __1,UnitDefinition __2,ref bool __result)
    {
        if (__result && Matches(__2)) __result = Fits(__0,__1,__2);
    }

    [HarmonyPostfix,HarmonyPatch(typeof(CargoManagerUI),"GetUnitsThatFit")]
    private static void Occupied(Dictionary<VehicleDefinition,int> __3,List<UnitDefinition> __4)
    {
        if (__3 == null) return;
        if ((Stormguard.Watch && __3.ContainsKey(Stormguard.Watch)) ||
            (Stormguard.Relay && __3.ContainsKey(Stormguard.Relay)) ||
            (Stormguard.Lookout && __3.ContainsKey(Stormguard.Lookout)) ||
            (Stormguard.Static && __3.ContainsKey(Stormguard.Static))) __4.Clear();
    }

    // Reserve this hold after native validation and billing only. Both packers
    // repopulate their free space in Reset, leaving every other load untouched.
    [HarmonyPostfix,HarmonyPatch(typeof(WeaponChecker),nameof(WeaponChecker.VetCargo))]
    private static void Reserve(RectPacker __1,string __4,bool __result)
    {
        if (__result && (__4 == Stormguard.WatchKey || __4 == Stormguard.RelayKey ||
                         __4 == Stormguard.LookoutKey || __4 == Stormguard.StaticKey) &&
            Encyclopedia.Lookup.TryGetValue(__4,out var def) && Matches(def))
            __1.FreeRectangles.Clear();
    }

    // SpawnFromLoadout goes straight to TryAddUnit, including after a reload.
    [HarmonyPrefix,HarmonyPatch(typeof(UnitCargo),nameof(UnitCargo.TryAddUnit))]
    private static bool Load(UnitCargo __instance,UnitDefinition __0,ref bool __result)
    {
        if (!Matches(__0) || Fits(__instance.CargoLimits,__instance.currentMass,__0)) return true;
        __result=false;
        return false;
    }

    [HarmonyPostfix,HarmonyPatch(typeof(UnitCargo),nameof(UnitCargo.TryAddUnit))]
    private static void ReserveLoaded(UnitDefinition __0, RectPacker ___rectPacker,bool __result)
    {
        if (__result && Matches(__0)) ___rectPacker.FreeRectangles.Clear();
    }

    [HarmonyPostfix,HarmonyPatch(typeof(CarriedUnit),nameof(CarriedUnit.Initialize))]
    private static void Pack(CarriedUnit __instance,UnitDefinition __0,UnitCargo __2)
    {
        if (!Matches(__0) || __2.CargoLimits.dimensions != Bay) return;
        var root=__0.unitPrefab.transform;
        var equipment=root.GetComponent<SupportVehicle>().Art.transform;
        var mount=__instance.transform;
        var inv=Quaternion.Inverse(root.rotation);
        foreach (var source in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var node=source.transform;
            var group=node.parent;
            if (!node.IsChildOf(equipment) && (!group || group.parent!=root ||
                (group.name!="Hull" && group.name!="Tracks" && !group.name.StartsWith("Wheel_",StringComparison.Ordinal)))) continue;
            if (!source.sharedMesh || !source.TryGetComponent<MeshRenderer>(out var renderer) ||
                !renderer.enabled || renderer.forceRenderingOff || !renderer.sharedMaterial) continue;
            var clone=mount.Find(node.name);
            if (!clone)
            {
                var go=new GameObject(node.name){layer=mount.gameObject.layer};
                clone=go.transform;
                clone.SetParent(mount,false);
                go.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
            }
            // Preserve the variant's own suspension, packed art and cutout.
            // The inherited track hull extends 168.4 mm farther aft than centre.
            var pos=root.InverseTransformPoint(node.position)+Vector3.forward*.1684f;
            clone.SetLocalPositionAndRotation(pos,inv*node.rotation);
            clone.localScale=node.lossyScale;
        }
    }

    [HarmonyPostfix,HarmonyPatch(typeof(GroundVehicle),nameof(GroundVehicle.DeployFromRamp))]
    private static void Ramp(GroundVehicle __instance)
    {
        if (Matches(__instance.definition) && __instance.TryGetComponent<SupportVehicle>(out var rig))
            rig.BeginTransport();
    }

    [HarmonyPostfix,HarmonyPatch(typeof(CargoDeploymentSystem),nameof(CargoDeploymentSystem.Initialize))]
    private static void Drop(CargoDeploymentSystem __instance, Unit attachedUnit,
        List<Parachute> ___listParachutes,ref float ___radialStiffness)
    {
        if (!(attachedUnit is GroundVehicle unit) || !Matches(unit.definition) ||
            __instance.transform.parent != unit.transform ||
            !unit.TryGetComponent<SupportVehicle>(out var rig)) return;
        rig.BeginTransport();
        // Native Initialize has assigned mass-dependent drag on a child clone.
        // Scale this frame once, before the delayed opening. Leave the APC intact.
        if (___listParachutes==null || ___listParachutes.Count!=6 || ___radialStiffness!=70000f) return;
        foreach (var chute in ___listParachutes)
            if (!chute || !chute.transform.IsChildOf(__instance.transform) ||
                Canopy(chute)!=40f || Spring(chute)!=2000f) return;
        float ratio=unit.definition.mass/19500f;
        foreach (var chute in ___listParachutes)
        {
            Canopy(chute)*=ratio;
            Spring(chute)*=ratio;
        }
        ___radialStiffness*=ratio;
    }
}
