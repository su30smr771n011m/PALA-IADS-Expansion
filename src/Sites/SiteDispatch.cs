using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Pala.Sites;

// Make a land-supply choice available on a normal faction AI deployment.
// Do not register a new aircraft, change the player's hardpoints, edit any
// shared preset or assign a destination. The game's pilot chooses the job.
internal static class SiteDispatch
{
    sealed class Wait { internal float until; }
    static readonly ConditionalWeakTable<FactionHQ,Wait> waiting=new();
    static readonly AccessTools.FieldRef<FactionHQ,List<Aircraft>> flights;
    static bool warned;
    [ThreadStatic] static FactionHQ selecting;
    [ThreadStatic] static Loadout offered;
    [ThreadStatic] static Autopilot approaching;
    static SiteDispatch(){
        try{flights=AccessTools.FieldRefAccess<FactionHQ,List<Aircraft>>("activeAIAircraft");}
        catch(Exception e){Warn(e);}
    }
    static void Warn(Exception e){
        if(warned)return;
        warned=true;
        SitesPlugin.Log?.LogWarning("Keeping normal AI transport selection. "+e.Message);
    }

    static bool EnRoute(FactionHQ hq){
        var active=flights?.Invoke(hq);
        if(active==null)return true;
        foreach(var a in active){
            if(!a || a.disabled || a.GetPlayer() || a.NetworkHQ!=hq || !a.definition ||
               (a.definition.jsonKey!="QuadVTOL1" && a.definition.jsonKey!="UtilityHelo1") ||
               a.weaponStations==null)continue;
            foreach(var w in a.weaponStations){
                if(w==null || !w.Cargo || w.Ammo<=0 || w.Weapons==null)continue;
                foreach(var c in w.Weapons){
                    if(c is UnitCargo bay && bay && bay.GetAmmoTotal()>0 && bay.shownDefinition &&
                       bay.shownDefinition.unitPrefab && bay.shownDefinition.unitPrefab.TryGetComponent<Rearmer>(out var r) &&
                       !r.Naval)return true;
                }
            }
        }
        return false;
    }
    static bool DrySite(Unit u,FactionHQ hq){
        if(!(u is GroundVehicle) || !u || u.disabled || !u.definition || u.NetworkHQ!=hq ||
           u.speed>1f || u.radarAlt>1f ||
           !u.HasRequestedRearm || u.weaponStations==null)return false;
        var svc=hq.RearmMissionController;
        var id=u.definition.jsonKey;
        if(id!="local_t9k41m" && id!="local_t9k45" && id!="local_t9k47" && id!="vks_t9k42_stormguard")return false;
        if(!Surfaces.Read(u.UniqueName,id,out _,out _,out _))return false;
        foreach(var w in u.weaponStations){
            if(w==null || !w.WeaponInfo || w.Cargo || w.WeaponInfo.massPerRound<=0 ||
               w.Weapons==null || w.GetAmmoTotal()!=0)continue;
            foreach(var item in w.Weapons){
                if(!item || !item.Rearmable || item.GetFullAmmo()<=0 ||
                   (!(item is MissileLauncher) && !(item is Gun)))continue;
                if(!svc.TryGetRearmer(u,out var provider) || !provider || !provider.attachedUnit ||
                   provider.attachedUnit.disabled || provider.Capacity<w.WeaponInfo.massPerRound)return true;
            }
        }
        return false;
    }

    static bool NeedsLift(FactionHQ hq){
        var svc=hq.RearmMissionController;
        if(svc==null || svc.UnitsNeedingRearm==null)return false;
        // Catalog queries may clean the HQ queue. Avoid a query unless
        // there's a stationary, genuinely dry site requesting a delivery.
        for(int i=0;i<svc.UnitsNeedingRearm.Count;i++)
            if(DrySite(svc.UnitsNeedingRearm[i],hq))
                return svc.TryGetUnitNeedingRearm(false,true,out var winner) && DrySite(winner,hq);
        return false;
    }

    // TransportLandSupply stores a copy of the actual request position.
    // Limit the adjustment to that order, in that pilot's own FixedUpdate.
    // The native hover call normally commands ground level from 500 m out.
    [HarmonyPatch(typeof(AIHeloTransportState),"TransportLandSupply")]
    static class Delivery{
        static readonly AccessTools.FieldRef<PilotBaseState,Aircraft> owner=
            AccessTools.FieldRefAccess<PilotBaseState,Aircraft>("aircraft");
        static void Postfix(AIHeloTransportState __instance,bool __0,bool __1,
            bool ___committedToLanding, GlobalPosition ___transportPosition){
            if(__0 || __1 || !___committedToLanding)return;
            try{
                var craft=owner(__instance);
                if(!craft || !craft.IsServer || !craft.LocalSim || !craft.NetworkHQ || craft.disabled ||
                   !craft.definition || !craft.autopilot || !craft.IsAutoHoverEnabled() || craft.GetPlayer() ||
                   (craft.definition.jsonKey!="QuadVTOL1" && craft.definition.jsonKey!="UtilityHelo1"))return;
                var queue=craft.NetworkHQ.RearmMissionController?.UnitsNeedingRearm;
                if(queue==null)return;
                var aim=___transportPosition.ToLocalPosition();
                for(int i=0;i<queue.Count;i++){
                    var u=queue[i];
                    if(!u || u.disabled || !u.definition || u.NetworkHQ!=craft.NetworkHQ ||
                        (u.transform.position-aim).sqrMagnitude>4f || u.speed>1f || u.radarAlt>1f)continue;
                    if(Surfaces.Read(u.UniqueName,u.definition.jsonKey,out _,out _,out _))
                        approaching=craft.autopilot;
                    break;
                }
            }catch(Exception e){Warn(e);}
        }
    }
    [HarmonyPatch(typeof(AIHeloTransportState),"FixedUpdateState")]
    static class Flight{
        static void Prefix(){approaching=null;}
        static void Finalizer(){approaching=null;}
    }
    [HarmonyPatch(typeof(Autopilot),nameof(Autopilot.Hover))]
    static class Clearance{
        static void Prefix(Autopilot __instance, GlobalPosition __0,ref float __1){
            if(!ReferenceEquals(approaching,__instance) || __1!=-100f)return;
            try{
                var a=__instance.aircraft;
                if(!a || a.disabled || a.radarAlt<0f)return;
                var delta=__0.ToLocalPosition()-a.transform.position;
                delta.y=0;
                // Preserve destination, steering, pitch, brakes, gear and
                // native unloading. Ease off as the pilot finishes slowing.
                float far=Mathf.InverseLerp(19f,100f,delta.magnitude);
                float fast=Mathf.InverseLerp(7f,19f,a.speed);
                float height=14f*Mathf.SmoothStep(0f,1f,Mathf.Max(far,fast));
                if(height>0f)__1=height;
            }catch(Exception e){Warn(e);}
        }
    }

    internal static StandardLoadout Offer(AircraftDefinition type,FactionHQ hq,StandardLoadout existing)
    {
        try{
            if(!type || !hq || !hq.IsServer || !type.unitPrefab ||
               (type.jsonKey!="QuadVTOL1" && type.jsonKey!="UtilityHelo1"))return existing;
            if(waiting.TryGetValue(hq,out var wait) && Time.time<wait.until)return existing;
            if(!NeedsLift(hq) || EnRoute(hq))return existing;
            var key=type.jsonKey=="QuadVTOL1"?"MunitionsContainer1":"MunitionsPallet1";
            if(!Encyclopedia.Lookup.TryGetValue(key,out var stores) || !stores || !stores.unitPrefab ||
               !stores.unitPrefab.TryGetComponent<Rearmer>(out var provider) || provider.Naval ||
               !type.unitPrefab.TryGetComponent<Aircraft>(out var plane) || !plane.weaponManager)return existing;
            if(stores is VehicleDefinition vehicle && !hq.ignoreCargoSupply && !hq.CanWithdrawVehicles(vehicle,1))return existing;
            // Take a legal cargo hardpoint from the selected or another
            // enabled fit, never the disabled built-in "Vehicle Rearming" fit.
            var bay=Build(existing,plane,hq,key);
            if(bay!=null)return bay;
            foreach(var stock in type.aircraftParameters.StandardLoadouts){
                if(stock==existing)continue;
                bay=Build(stock,plane,hq,key);
                if(bay!=null)return bay;
            }
        }catch(Exception e){Warn(e);}
        return existing;
    }
    static StandardLoadout Build(StandardLoadout stock,Aircraft plane,FactionHQ hq,string key){
        if(stock==null || stock.disabled || stock.loadout==null || stock.loadout.mounts==null)return null;
        var mounts=new List<Loadout.Mount>(stock.loadout.mounts);
        bool assigned=false;
        for(int i=0;i<mounts.Count;i++){
            var mount=mounts[i].WeaponMount;
            if(!mount || !mount.Cargo || !mount.prefab || !mount.prefab.GetComponentInChildren<UnitCargo>(true))continue;
            if(assigned)return null;
            mounts[i]=new Loadout.Mount(mount,new CargoLoad(new List<string>{key}));
            assigned=true;
        }
        if(!assigned)return null;
        var result=new StandardLoadout{Name="PALA land resupply",loadout=new Loadout(mounts),FuelRatio=stock.FuelRatio};
        return result.AllowedByHQ(plane.weaponManager,hq)?result:null;
    }
    [HarmonyPatch(typeof(FactionHQ),"DeployAIAircraft")]
    static class Selection{
        static void Prefix(FactionHQ __instance){selecting=__instance;offered=null;}
        static void Finalizer(){selecting=null;offered=null;}
    }
    [HarmonyPatch(typeof(AircraftParameters),nameof(AircraftParameters.GetRandomStandardLoadout))]
    static class Load{
        static void Postfix(AircraftDefinition __0,FactionHQ __1,ref StandardLoadout __result){
            if(!selecting || selecting!=__1)return;
            var next=Offer(__0,__1,__result);
            if(next!=null && !ReferenceEquals(next,__result)){offered=next.loadout;__result=next;}
        }
    }
    [HarmonyPatch(typeof(Airbase),nameof(Airbase.TrySpawnAircraft))]
    static class Accepted{
        static void Postfix(Loadout __3,Airbase.TrySpawnResult __result){
            if(!selecting || offered==null || !ReferenceEquals(offered,__3) || !__result.Allowed)return;
            waiting.GetValue(selecting,_=>new Wait()).until=Time.time+90f;
            offered=null;
        }
    }
}
